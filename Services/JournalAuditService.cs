using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Gestion_GSB_LES_SESAMES.Data;
using Gestion_GSB_LES_SESAMES.Models;
using Microsoft.EntityFrameworkCore;

namespace Gestion_GSB_LES_SESAMES.Services;

/// <summary>
/// Traçabilité des opérations sensibles. Aucun mot de passe ni empreinte
/// n'est jamais consigné : seuls l'auteur, l'action et l'entité concernée le sont.
/// </summary>
public class JournalAuditService
{
    public const string Connexion = "Connexion";
    public const string Deconnexion = "Deconnexion";
    public const string CreationUtilisateur = "Creation utilisateur";
    public const string ChangementRole = "Changement de role";
    public const string ChangementEtatCompte = "Changement etat compte";
    public const string ReinitialisationMotDePasse = "Reinitialisation mot de passe";
    public const string CreationAnneeScolaire = "Creation annee scolaire";
    public const string ActivationAnneeScolaire = "Activation annee scolaire";
    public const string CreationBareme = "Creation bareme";
    public const string ModificationBareme = "Modification bareme";
    public const string ReimpressionRecu = "Reimpression recu";
    public const string ModificationParametres = "Modification parametres";
    public const string VersionnageBareme = "Nouvelle version de bareme";
    public const string EnregistrementPaiement = "Enregistrement paiement";
    public const string GenerationRecu = "Generation recu";
    public const string ExportExcel = "EXPORT_EXCEL";

    private readonly AppDbContext _context;

    public JournalAuditService(AppDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Consigne une opération. Un échec d'écriture du journal ne doit jamais
    /// faire échouer l'opération métier qui vient de réussir.
    /// </summary>
    public async Task ConsignerAsync(int utilisateurId, string action, string entiteConcernee, string motif = "")
    {
        try
        {
            _context.JournauxAudit.Add(new JournalAudit
            {
                UtilisateurId = utilisateurId,
                Action = action,
                DateAction = DateTime.UtcNow,
                EntiteConcernee = entiteConcernee,
                Motif = motif
            });

            await _context.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Audit] Consignation impossible ({action}) : {ex.GetType().Name}");
        }
    }

    public Task<List<JournalAudit>> ListerDerniersAsync(int limite = 50)
    {
        return _context.JournauxAudit
            .Include(j => j.Utilisateur)
            .OrderByDescending(j => j.DateAction)
            .ThenByDescending(j => j.Id)
            .Take(limite)
            .ToListAsync();
    }
}
