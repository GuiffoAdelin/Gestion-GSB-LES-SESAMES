using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Gestion_GSB_LES_SESAMES.Data;
using Gestion_GSB_LES_SESAMES.Models;
using Microsoft.EntityFrameworkCore;

namespace Gestion_GSB_LES_SESAMES.Services;

public enum ResultatConnexion
{
    Reussie,
    IdentifiantsInvalides,
    CompteDesactive,
    Erreur
}

public record RetourConnexion(ResultatConnexion Resultat, Utilisateur? Utilisateur);

/// <summary>
/// Authentification locale. Les mots de passe ne sont jamais stockés ni journalisés
/// en clair : seule une empreinte PBKDF2 salée est conservée.
/// </summary>
public class AuthentificationService
{
    public const string RoleAdministrateur = "Administrateur";

    // Format stocké dans Utilisateur.MotDePasseHash :
    // pbkdf2-sha256$<iterations>$<sel base64>$<empreinte base64>
    private const string Algorithme = "pbkdf2-sha256";
    private const int Iterations = 210_000;
    private const int TailleSel = 16;
    private const int TailleEmpreinte = 32;

    private readonly AppDbContext _context;
    private readonly JournalAuditService _journal;

    public AuthentificationService(AppDbContext context)
    {
        _context = context;
        _journal = new JournalAuditService(context);
    }

    /// <summary>Vrai tant qu'aucun compte administrateur actif n'existe.</summary>
    public Task<bool> PremierDemarrageAsync()
    {
        return _context.Utilisateurs
            .AllAsync(u => !u.EstActif || u.Role != RoleAdministrateur);
    }

    public async Task<RetourConnexion> ConnecterAsync(string identifiant, string motDePasse)
    {
        var saisie = identifiant.Trim();

        if (string.IsNullOrEmpty(saisie) || string.IsNullOrEmpty(motDePasse))
        {
            return new RetourConnexion(ResultatConnexion.IdentifiantsInvalides, null);
        }

        Utilisateur? utilisateur;
        try
        {
            utilisateur = await _context.Utilisateurs
                .FirstOrDefaultAsync(u => u.Identifiant == saisie);
        }
        catch (Exception ex)
        {
            // Aucune donnée sensible dans la trace : ni mot de passe, ni empreinte.
            Console.Error.WriteLine($"[Authentification] Lecture du compte impossible : {ex.GetType().Name}");
            return new RetourConnexion(ResultatConnexion.Erreur, null);
        }

        if (utilisateur is null)
        {
            // Vérification à vide : le temps de réponse ne révèle pas l'existence du compte.
            VerifierMotDePasse(motDePasse, EmpreinteFactice);
            return new RetourConnexion(ResultatConnexion.IdentifiantsInvalides, null);
        }

        if (!VerifierMotDePasse(motDePasse, utilisateur.MotDePasseHash))
        {
            return new RetourConnexion(ResultatConnexion.IdentifiantsInvalides, null);
        }

        if (!utilisateur.EstActif)
        {
            return new RetourConnexion(ResultatConnexion.CompteDesactive, null);
        }

        utilisateur.DerniereConnexion = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        await _journal.ConsignerAsync(
            utilisateur.Id, JournalAuditService.Connexion, $"Utilisateur {utilisateur.Identifiant}");

        return new RetourConnexion(ResultatConnexion.Reussie, utilisateur);
    }

    /// <summary>
    /// Crée le premier administrateur. Refuse d'agir si un administrateur actif existe déjà,
    /// pour qu'aucun compte privilégié ne puisse être ajouté par ce chemin après l'installation.
    /// </summary>
    public async Task<Utilisateur> CreerPremierAdministrateurAsync(
        string identifiant, string motDePasse, string nom, string prenom)
    {
        if (!await PremierDemarrageAsync())
        {
            throw new InvalidOperationException(
                "Un administrateur existe déjà. La création du premier compte n'est plus possible.");
        }

        var saisie = identifiant.Trim();

        if (saisie.Length < 3)
        {
            throw new ArgumentException("L'identifiant doit comporter au moins 3 caractères.");
        }

        if (motDePasse.Length < 8)
        {
            throw new ArgumentException("Le mot de passe doit comporter au moins 8 caractères.");
        }

        var utilisateur = new Utilisateur
        {
            Identifiant = saisie,
            MotDePasseHash = HacherMotDePasse(motDePasse),
            Nom = nom.Trim(),
            Prenom = prenom.Trim(),
            Role = RoleAdministrateur,
            EstActif = true,
            DateCreation = DateTime.UtcNow
        };

        _context.Utilisateurs.Add(utilisateur);
        await _context.SaveChangesAsync();

        await _journal.ConsignerAsync(
            utilisateur.Id,
            JournalAuditService.CreationUtilisateur,
            $"Utilisateur {utilisateur.Identifiant}",
            "Premier administrateur de l'établissement");

        return utilisateur;
    }

    /// <summary>Comptes existants, du plus récent au plus ancien. Réservé à l'administrateur.</summary>
    public Task<List<Utilisateur>> ListerUtilisateursAsync(SessionUtilisateur session)
    {
        session.ExigerAdministrateur("consulter les comptes utilisateurs");

        return _context.Utilisateurs
            .OrderByDescending(u => u.EstActif)
            .ThenBy(u => u.Nom)
            .ThenBy(u => u.Prenom)
            .ToListAsync();
    }

    /// <summary>Crée un compte. Réservé à l'administrateur, quel que soit le rôle demandé.</summary>
    public async Task<Utilisateur> CreerUtilisateurAsync(
        SessionUtilisateur session, string identifiant, string motDePasse,
        string nom, string prenom, string role)
    {
        session.ExigerAdministrateur("créer un compte utilisateur");

        var saisie = identifiant.Trim();
        ValiderIdentifiant(saisie);
        ValiderMotDePasse(motDePasse);

        if (!Roles.EstConnu(role))
        {
            throw new ArgumentException($"Rôle inconnu : « {role} ».");
        }

        if (await _context.Utilisateurs.AnyAsync(u => u.Identifiant == saisie))
        {
            throw new ArgumentException($"L'identifiant « {saisie} » est déjà utilisé.");
        }

        var utilisateur = new Utilisateur
        {
            Identifiant = saisie,
            MotDePasseHash = HacherMotDePasse(motDePasse),
            Nom = nom.Trim(),
            Prenom = prenom.Trim(),
            Role = role,
            EstActif = true,
            DateCreation = DateTime.UtcNow
        };

        _context.Utilisateurs.Add(utilisateur);
        await _context.SaveChangesAsync();

        await _journal.ConsignerAsync(
            session.UtilisateurId!.Value, JournalAuditService.CreationUtilisateur,
            $"Utilisateur {utilisateur.Identifiant}", $"Rôle {role}");

        return utilisateur;
    }

    /// <summary>Change le rôle d'un compte, sans jamais retirer le dernier administrateur actif.</summary>
    public async Task<Utilisateur> DefinirRoleAsync(SessionUtilisateur session, int utilisateurId, string role)
    {
        session.ExigerAdministrateur("modifier le rôle d'un compte");

        if (!Roles.EstConnu(role))
        {
            throw new ArgumentException($"Rôle inconnu : « {role} ».");
        }

        var utilisateur = await _context.Utilisateurs.FirstOrDefaultAsync(u => u.Id == utilisateurId)
            ?? throw new InvalidOperationException($"Aucun compte trouvé pour l'identifiant {utilisateurId}.");

        if (utilisateur.Role == role)
        {
            return utilisateur;
        }

        if (utilisateur.Role == RoleAdministrateur && utilisateur.EstActif
            && await CompterAdministrateursActifsAsync() <= 1)
        {
            throw new InvalidOperationException(
                "Impossible de retirer le rôle du dernier administrateur actif : " +
                "l'établissement resterait sans compte d'administration.");
        }

        var ancien = utilisateur.Role;
        utilisateur.Role = role;
        await _context.SaveChangesAsync();

        await _journal.ConsignerAsync(
            session.UtilisateurId!.Value, JournalAuditService.ChangementRole,
            $"Utilisateur {utilisateur.Identifiant}", $"{ancien} vers {role}");

        return utilisateur;
    }

    /// <summary>Réinitialise le mot de passe. Le nouveau est haché, jamais journalisé.</summary>
    public async Task ReinitialiserMotDePasseAsync(
        SessionUtilisateur session, int utilisateurId, string nouveauMotDePasse)
    {
        session.ExigerAdministrateur("réinitialiser un mot de passe");
        ValiderMotDePasse(nouveauMotDePasse);

        var utilisateur = await _context.Utilisateurs.FirstOrDefaultAsync(u => u.Id == utilisateurId)
            ?? throw new InvalidOperationException($"Aucun compte trouvé pour l'identifiant {utilisateurId}.");

        utilisateur.MotDePasseHash = HacherMotDePasse(nouveauMotDePasse);
        await _context.SaveChangesAsync();

        await _journal.ConsignerAsync(
            session.UtilisateurId!.Value, JournalAuditService.ReinitialisationMotDePasse,
            $"Utilisateur {utilisateur.Identifiant}");
    }

    public Task<int> CompterAdministrateursActifsAsync()
        => _context.Utilisateurs.CountAsync(u => u.EstActif && u.Role == RoleAdministrateur);

    public Task<int> CompterUtilisateursActifsAsync()
        => _context.Utilisateurs.CountAsync(u => u.EstActif);

    private static void ValiderIdentifiant(string identifiant)
    {
        if (identifiant.Length < 3)
        {
            throw new ArgumentException("L'identifiant doit comporter au moins 3 caractères.");
        }
    }

    private static void ValiderMotDePasse(string motDePasse)
    {
        if (motDePasse.Length < 8)
        {
            throw new ArgumentException("Le mot de passe doit comporter au moins 8 caractères.");
        }
    }

    /// <summary>
    /// Active ou désactive un compte. Seule opération d'administration sur un compte :
    /// la suppression physique n'existe pas, afin de préserver la traçabilité des paiements.
    /// Refuse de désactiver le dernier administrateur actif.
    /// </summary>
    public async Task<Utilisateur> DefinirEtatCompteAsync(
        SessionUtilisateur session, int utilisateurId, bool actif, string motif = "")
    {
        session.ExigerAdministrateur(actif ? "activer un compte" : "désactiver un compte");

        var utilisateur = await _context.Utilisateurs.FirstOrDefaultAsync(u => u.Id == utilisateurId)
            ?? throw new InvalidOperationException($"Aucun compte trouvé pour l'identifiant {utilisateurId}.");

        if (utilisateur.EstActif == actif)
        {
            return utilisateur;
        }

        if (!actif && utilisateur.Role == RoleAdministrateur)
        {
            if (await CompterAdministrateursActifsAsync() <= 1)
            {
                throw new InvalidOperationException(
                    "Impossible de désactiver le dernier administrateur actif : " +
                    "l'établissement resterait sans compte d'administration.");
            }
        }

        utilisateur.EstActif = actif;
        await _context.SaveChangesAsync();

        await _journal.ConsignerAsync(
            session.UtilisateurId!.Value,
            JournalAuditService.ChangementEtatCompte,
            $"Utilisateur {utilisateur.Identifiant}",
            string.IsNullOrWhiteSpace(motif) ? (actif ? "Compte activé" : "Compte désactivé") : motif);

        return utilisateur;
    }

    public static string HacherMotDePasse(string motDePasse)
    {
        var sel = RandomNumberGenerator.GetBytes(TailleSel);

        var empreinte = Rfc2898DeriveBytes.Pbkdf2(
            motDePasse, sel, Iterations, HashAlgorithmName.SHA256, TailleEmpreinte);

        return string.Join('$',
            Algorithme,
            Iterations.ToString(),
            Convert.ToBase64String(sel),
            Convert.ToBase64String(empreinte));
    }

    private static bool VerifierMotDePasse(string motDePasse, string stocke)
    {
        var parties = stocke.Split('$');

        if (parties.Length != 4 || parties[0] != Algorithme
            || !int.TryParse(parties[1], out var iterations))
        {
            return false;
        }

        byte[] sel;
        byte[] attendu;
        try
        {
            sel = Convert.FromBase64String(parties[2]);
            attendu = Convert.FromBase64String(parties[3]);
        }
        catch (FormatException)
        {
            return false;
        }

        var calcule = Rfc2898DeriveBytes.Pbkdf2(
            motDePasse, sel, iterations, HashAlgorithmName.SHA256, attendu.Length);

        return CryptographicOperations.FixedTimeEquals(calcule, attendu);
    }

    /// <summary>Empreinte jetable servant à égaliser le temps de réponse d'un compte inconnu.</summary>
    private static readonly string EmpreinteFactice = HacherMotDePasse(Guid.NewGuid().ToString());
}
