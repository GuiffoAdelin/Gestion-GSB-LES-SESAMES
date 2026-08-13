using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Gestion_GSB_LES_SESAMES.Data;
using Gestion_GSB_LES_SESAMES.Models;
using Microsoft.EntityFrameworkCore;

namespace Gestion_GSB_LES_SESAMES.Services;

public record EleveRechercheResultat(
    int Id,
    string Matricule,
    string Nom,
    string Prenom,
    string? Niveau,
    string? Classe)
{
    public string NomComplet => $"{Nom} {Prenom}";

    public string Scolarite => Niveau is null || Classe is null
        ? $"{Matricule}   ·   non inscrit cette année"
        : $"{Matricule}   ·   {Niveau}   ·   {Classe}";
}

public class EleveService
{
    private const string CodeEcole = "S";

    private readonly AppDbContext _context;

    public EleveService(AppDbContext context)
    {
        _context = context;
    }

    public Task<Eleve?> RechercherParMatriculeAsync(string matricule)
    {
        return _context.Eleves.FirstOrDefaultAsync(e => e.Matricule == matricule);
    }

    public Task<List<EleveRechercheResultat>> RechercherParNomAsync(string terme)
    {
        var motif = $"%{terme}%";

        return _context.Eleves
            .Where(e => EF.Functions.ILike(e.Nom, motif) || EF.Functions.ILike(e.Prenom, motif))
            .OrderBy(e => e.Nom)
            .ThenBy(e => e.Prenom)
            .Select(e => new EleveRechercheResultat(
                e.Id,
                e.Matricule,
                e.Nom,
                e.Prenom,
                e.Inscriptions.Where(i => i.AnneeScolaire.EstActive).Select(i => i.Niveau).FirstOrDefault(),
                e.Inscriptions.Where(i => i.AnneeScolaire.EstActive).Select(i => i.Classe).FirstOrDefault()))
            .ToListAsync();
    }

    public async Task<string> GenererMatriculeAsync(int anneeScolaireId, string niveau)
    {
        if (!Niveaux.Codes.TryGetValue(niveau, out var codeNiveau))
        {
            throw new ArgumentException(
                $"Niveau « {niveau} » inconnu. Valeurs admises : {string.Join(", ", Niveaux.Tous)}.", nameof(niveau));
        }

        var libelle = await _context.AnneesScolaires
            .Where(a => a.Id == anneeScolaireId)
            .Select(a => a.Libelle)
            .FirstOrDefaultAsync()
            ?? throw new InvalidOperationException($"Aucune année scolaire trouvée pour l'identifiant {anneeScolaireId}.");

        var anneeDebut = Regex.Match(libelle, @"\d{4}");
        if (!anneeDebut.Success)
        {
            throw new InvalidOperationException(
                $"Le libellé « {libelle} » ne contient pas d'année sur 4 chiffres, le matricule ne peut pas être construit.");
        }

        var prefixe = anneeDebut.Value[2..] + codeNiveau;

        var dernier = await _context.Eleves
            .Where(e => e.Matricule.StartsWith(prefixe))
            .OrderByDescending(e => e.Matricule)
            .Select(e => e.Matricule)
            .FirstOrDefaultAsync();

        var sequence = 1;
        if (dernier is not null && dernier.Length >= prefixe.Length + 4
            && int.TryParse(dernier.Substring(prefixe.Length, 4), out var derniereSequence))
        {
            sequence = derniereSequence + 1;
        }

        return $"{prefixe}{sequence:D4}{CodeEcole}";
    }

    public async Task<Eleve> CreerEleveAsync(Eleve eleve)
    {
        var existe = await _context.Eleves.AnyAsync(e => e.Matricule == eleve.Matricule);
        if (existe)
        {
            throw new InvalidOperationException($"Le matricule « {eleve.Matricule} » est déjà attribué à un autre élève.");
        }

        _context.Eleves.Add(eleve);
        await _context.SaveChangesAsync();

        return eleve;
    }
}
