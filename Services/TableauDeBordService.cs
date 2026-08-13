using System.Linq;
using System.Threading.Tasks;
using Gestion_GSB_LES_SESAMES.Data;
using Microsoft.EntityFrameworkCore;

namespace Gestion_GSB_LES_SESAMES.Services;

/// <summary>
/// Chiffres du tableau de bord. Toutes les valeurs proviennent de PostgreSQL ;
/// aucune n'est estimée ni codée en dur.
/// </summary>
public record StatistiquesTableauDeBord(
    bool AUneAnneeActive,
    string AnneeScolaire,
    int TotalEleves,
    int ElevesInscritsAnneeActive,
    int InscriptionsAnneeActive,
    int PaiementsAnneeActive,
    decimal MontantEncaisseAnneeActive,
    decimal MontantAttenduAnneeActive,
    int RecusGeneres);

public class TableauDeBordService
{
    private readonly AppDbContext _context;

    public TableauDeBordService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<StatistiquesTableauDeBord> ObtenirStatistiquesAsync()
    {
        var totalEleves = await _context.Eleves.CountAsync();
        var recusGeneres = await _context.Paiements.CountAsync(p => p.NumeroRecu != "");

        var annee = await _context.AnneesScolaires.FirstOrDefaultAsync(a => a.EstActive);

        if (annee is null)
        {
            return new StatistiquesTableauDeBord(
                false, string.Empty, totalEleves, 0, 0, 0, 0m, 0m, recusGeneres);
        }

        var inscriptions = _context.Inscriptions.Where(i => i.AnneeScolaireId == annee.Id);

        var nombreInscriptions = await inscriptions.CountAsync();
        var elevesInscrits = await inscriptions.Select(i => i.EleveId).Distinct().CountAsync();

        var paiements = _context.Paiements.Where(p => p.Inscription.AnneeScolaireId == annee.Id);

        var nombrePaiements = await paiements.CountAsync();
        var encaisse = await paiements.SumAsync(p => (decimal?)p.MontantVerse) ?? 0m;

        // Attendu = somme des barèmes du niveau de chaque inscription de l'année.
        var attendu = await inscriptions
            .SelectMany(i => _context.Baremes.Where(b =>
                b.AnneeScolaireId == i.AnneeScolaireId && b.Niveau == i.Niveau && b.EstActif))
            .SumAsync(b => (decimal?)b.MontantAttendu) ?? 0m;

        return new StatistiquesTableauDeBord(
            true,
            annee.Libelle,
            totalEleves,
            elevesInscrits,
            nombreInscriptions,
            nombrePaiements,
            encaisse,
            attendu,
            recusGeneres);
    }
}
