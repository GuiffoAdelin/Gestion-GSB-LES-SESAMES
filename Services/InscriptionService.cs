using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Gestion_GSB_LES_SESAMES.Data;
using Gestion_GSB_LES_SESAMES.Models;
using Microsoft.EntityFrameworkCore;

namespace Gestion_GSB_LES_SESAMES.Services;

public class InscriptionService
{
    private readonly AppDbContext _context;

    public InscriptionService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<Inscription> InscrireEleveAsync(int eleveId, int anneeScolaireId, string niveau, string classe, string statut)
    {
        if (!Niveaux.Tous.Contains(niveau))
        {
            throw new ArgumentException(
                $"Niveau « {niveau} » inconnu. Valeurs admises : {string.Join(", ", Niveaux.Tous)}.", nameof(niveau));
        }

        var dejaInscrit = await _context.Inscriptions
            .AnyAsync(i => i.EleveId == eleveId && i.AnneeScolaireId == anneeScolaireId);

        if (dejaInscrit)
        {
            throw new InvalidOperationException(
                $"L'élève {eleveId} possède déjà une inscription pour l'année scolaire {anneeScolaireId}.");
        }

        var inscription = new Inscription
        {
            EleveId = eleveId,
            AnneeScolaireId = anneeScolaireId,
            Niveau = niveau,
            Classe = classe,
            Statut = statut
        };

        _context.Inscriptions.Add(inscription);
        await _context.SaveChangesAsync();

        return inscription;
    }

    public Task<List<InscriptionResume>> ListerInscriptionsActivesAsync(string? niveau = null)
    {
        var requete = _context.Inscriptions
            .Where(i => i.AnneeScolaire.EstActive);

        if (!string.IsNullOrWhiteSpace(niveau))
        {
            requete = requete.Where(i => i.Niveau == niveau);
        }

        return requete
            .OrderBy(i => i.Eleve.Nom)
            .ThenBy(i => i.Eleve.Prenom)
            .Select(i => new InscriptionResume(
                i.EleveId,
                i.Id,
                i.Eleve.Nom,
                i.Eleve.Prenom,
                i.Eleve.Matricule,
                i.Niveau,
                i.Classe,
                i.Statut))
            .ToListAsync();
    }

    public Task<Inscription?> ObtenirInscriptionAsync(int eleveId, int anneeScolaireId)
    {
        return _context.Inscriptions
            .FirstOrDefaultAsync(i => i.EleveId == eleveId && i.AnneeScolaireId == anneeScolaireId);
    }
}
