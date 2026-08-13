using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Gestion_GSB_LES_SESAMES.Data;
using Gestion_GSB_LES_SESAMES.Models;
using Microsoft.EntityFrameworkCore;

namespace Gestion_GSB_LES_SESAMES.Services;

public class AnneeScolaireService
{
    private readonly AppDbContext _context;
    private readonly SessionUtilisateur _session;

    public AnneeScolaireService(AppDbContext context, SessionUtilisateur session)
    {
        _context = context;
        _session = session;
    }

    public async Task<AnneeScolaire> CreerAnneeScolaireAsync(string libelle, bool estActive)
    {
        _session.ExigerAdministrateur("créer une année scolaire");

        var annee = new AnneeScolaire
        {
            Libelle = libelle,
            EstActive = estActive
        };

        await using var transaction = await _context.Database.BeginTransactionAsync();

        _context.AnneesScolaires.Add(annee);
        await _context.SaveChangesAsync();

        if (estActive)
        {
            await DesactiverLesAutresAsync(annee.Id);
        }

        await transaction.CommitAsync();

        return annee;
    }

    public async Task<AnneeScolaire> ActiverAnneeScolaireAsync(int anneeScolaireId)
    {
        _session.ExigerAdministrateur("activer une année scolaire");

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var annee = await _context.AnneesScolaires.FirstOrDefaultAsync(a => a.Id == anneeScolaireId)
            ?? throw new InvalidOperationException($"Aucune année scolaire trouvée pour l'identifiant {anneeScolaireId}.");

        annee.EstActive = true;
        await DesactiverLesAutresAsync(annee.Id);

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return annee;
    }

    public Task<List<AnneeScolaire>> ListerAsync()
    {
        return _context.AnneesScolaires
            .OrderByDescending(a => a.Libelle)
            .ToListAsync();
    }

    public Task<AnneeScolaire?> ObtenirAnneeActiveAsync()
    {
        return _context.AnneesScolaires.FirstOrDefaultAsync(a => a.EstActive);
    }

    private async Task DesactiverLesAutresAsync(int anneeScolaireIdConservee)
    {
        var autres = await _context.AnneesScolaires
            .Where(a => a.Id != anneeScolaireIdConservee && a.EstActive)
            .ToListAsync();

        foreach (var autre in autres)
        {
            autre.EstActive = false;
        }

        await _context.SaveChangesAsync();
    }
}
