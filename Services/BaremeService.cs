using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Gestion_GSB_LES_SESAMES.Data;
using Gestion_GSB_LES_SESAMES.Models;
using Microsoft.EntityFrameworkCore;

namespace Gestion_GSB_LES_SESAMES.Services;

public class BaremeService
{
    private readonly AppDbContext _context;
    private readonly SessionUtilisateur _session;

    public BaremeService(AppDbContext context, SessionUtilisateur session)
    {
        _context = context;
        _session = session;
    }

    /// <summary>
    /// Nombre de paiements référençant chaque barème de l'année. Un barème déjà
    /// référencé ne doit jamais voir son montant modifié : les reçus émis et les
    /// situations financières s'appuient dessus.
    /// </summary>
    /// <summary>Crée une nouvelle ligne de tarif active. Réservé à l'administrateur.</summary>
    public async Task<Bareme> CreerBaremeAsync(
        int anneeScolaireId, string niveau, string regime, int numeroTranche, decimal montantAttendu)
    {
        _session.ExigerAdministrateur("créer une grille tarifaire");
        Valider(niveau, regime, numeroTranche, montantAttendu);

        var doublon = await _context.Baremes.AnyAsync(b =>
            b.AnneeScolaireId == anneeScolaireId && b.Niveau == niveau
            && b.Regime == regime && b.NumeroTranche == numeroTranche && b.EstActif);

        if (doublon)
        {
            throw new InvalidOperationException(
                $"Une tranche {numeroTranche} active existe déjà pour {niveau} en {regime}. " +
                "Créez une nouvelle version de cette ligne plutôt qu'un doublon.");
        }

        var bareme = new Bareme
        {
            AnneeScolaireId = anneeScolaireId,
            Niveau = niveau,
            Regime = regime,
            NumeroTranche = numeroTranche,
            MontantAttendu = montantAttendu,
            EstActif = true,
            DateCreation = DateTime.UtcNow
        };

        _context.Baremes.Add(bareme);
        await _context.SaveChangesAsync();

        await Journaliser(JournalAuditService.CreationBareme, bareme,
            $"{montantAttendu:N0} FCFA");

        return bareme;
    }

    /// <summary>
    /// Modifie le montant d'une ligne. Refusé dès qu'un paiement la référence :
    /// l'historique financier ne doit jamais être réécrit.
    /// </summary>
    public async Task<Bareme> ModifierMontantAsync(int baremeId, decimal montantAttendu)
    {
        _session.ExigerAdministrateur("modifier une grille tarifaire");

        var bareme = await _context.Baremes.FirstOrDefaultAsync(b => b.Id == baremeId)
            ?? throw new InvalidOperationException($"Aucun barème trouvé pour l'identifiant {baremeId}.");

        Valider(bareme.Niveau, bareme.Regime, bareme.NumeroTranche, montantAttendu);

        var utilisations = await _context.Paiements.CountAsync(p => p.BaremeId == baremeId);
        if (utilisations > 0)
        {
            throw new InvalidOperationException(
                "Cette grille tarifaire est déjà utilisée par des paiements. " +
                "Pour préserver l'historique financier, créez une nouvelle version du barème.");
        }

        var ancien = bareme.MontantAttendu;
        bareme.MontantAttendu = montantAttendu;
        await _context.SaveChangesAsync();

        await Journaliser(JournalAuditService.ModificationBareme, bareme,
            $"{ancien:N0} FCFA vers {montantAttendu:N0} FCFA");

        return bareme;
    }

    /// <summary>
    /// Remplace un tarif : l'ancienne ligne est désactivée, une nouvelle est créée.
    /// Les paiements déjà encaissés continuent de pointer vers l'ancienne ligne.
    /// </summary>
    public async Task<Bareme> VersionnerAsync(int baremeId, decimal nouveauMontant)
    {
        _session.ExigerAdministrateur("créer une nouvelle version de grille tarifaire");

        var ancien = await _context.Baremes.FirstOrDefaultAsync(b => b.Id == baremeId)
            ?? throw new InvalidOperationException($"Aucun barème trouvé pour l'identifiant {baremeId}.");

        Valider(ancien.Niveau, ancien.Regime, ancien.NumeroTranche, nouveauMontant);

        await using var transaction = await _context.Database.BeginTransactionAsync();

        ancien.EstActif = false;

        var nouveau = new Bareme
        {
            AnneeScolaireId = ancien.AnneeScolaireId,
            Niveau = ancien.Niveau,
            Regime = ancien.Regime,
            NumeroTranche = ancien.NumeroTranche,
            MontantAttendu = nouveauMontant,
            EstActif = true,
            DateCreation = DateTime.UtcNow
        };

        _context.Baremes.Add(nouveau);
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        await Journaliser(JournalAuditService.VersionnageBareme, nouveau,
            $"Remplace le barème {ancien.Id} ({ancien.MontantAttendu:N0} FCFA) par {nouveauMontant:N0} FCFA");

        return nouveau;
    }

    private static void Valider(string niveau, string regime, int numeroTranche, decimal montant)
    {
        if (!Niveaux.Tous.Contains(niveau))
        {
            throw new ArgumentException($"Niveau inconnu : « {niveau} ».");
        }

        if (!Regimes.Tous.Contains(regime))
        {
            throw new ArgumentException($"Régime inconnu : « {regime} ».");
        }

        if (numeroTranche < 1)
        {
            throw new ArgumentException("Le numéro de tranche doit être supérieur ou égal à 1.");
        }

        if (montant <= 0)
        {
            throw new ArgumentException("Le montant attendu doit être strictement positif.");
        }
    }

    private Task Journaliser(string action, Bareme bareme, string motif)
    {
        return new JournalAuditService(_context).ConsignerAsync(
            _session.UtilisateurId!.Value,
            action,
            $"Barème {bareme.Id} : {bareme.Niveau} / {bareme.Regime} / tranche {bareme.NumeroTranche}",
            motif);
    }

    public async Task<Dictionary<int, int>> CompterPaiementsParBaremeAsync(int anneeScolaireId)
    {
        var comptes = await _context.Paiements
            .Where(p => p.Bareme.AnneeScolaireId == anneeScolaireId)
            .GroupBy(p => p.BaremeId)
            .Select(g => new { BaremeId = g.Key, Nombre = g.Count() })
            .ToListAsync();

        return comptes.ToDictionary(c => c.BaremeId, c => c.Nombre);
    }

    public Task<List<Bareme>> ListerBaremesAsync(int anneeScolaireId)
    {
        return _context.Baremes
            .Where(b => b.AnneeScolaireId == anneeScolaireId)
            .OrderBy(b => b.Niveau)
            .ThenBy(b => b.Regime)
            .ThenBy(b => b.NumeroTranche)
            .ToListAsync();
    }

    /// <summary>
    /// Tranches proposées pour un nouvel encaissement. Seules les versions actives
    /// sont retournées : une ancienne version ne doit jamais être facturée à nouveau.
    /// </summary>
    public Task<List<Bareme>> ObtenirBaremeApplicableAsync(int anneeScolaireId, string niveau)
    {
        return _context.Baremes
            .Where(b => b.AnneeScolaireId == anneeScolaireId && b.Niveau == niveau && b.EstActif)
            .OrderBy(b => b.Regime)
            .ThenBy(b => b.NumeroTranche)
            .ToListAsync();
    }
}
