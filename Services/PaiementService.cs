using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Gestion_GSB_LES_SESAMES.Data;
using Gestion_GSB_LES_SESAMES.Models;
using Microsoft.EntityFrameworkCore;

namespace Gestion_GSB_LES_SESAMES.Services;

public record SituationFinanciere(decimal MontantAttendu, decimal MontantPaye, decimal Solde);

public class PaiementService
{
    private readonly AppDbContext _context;
    private readonly SessionUtilisateur _session;

    public PaiementService(AppDbContext context, SessionUtilisateur session)
    {
        _context = context;
        _session = session;
    }

    public Task<List<PaiementResume>> ListerPaiementsAsync(int anneeScolaireId)
    {
        return _context.Paiements
            .Include(p => p.Bareme)
            .Include(p => p.Inscription).ThenInclude(i => i.Eleve)
            .Where(p => p.Inscription.AnneeScolaireId == anneeScolaireId)
            .OrderByDescending(p => p.DatePaiement)
            .ThenByDescending(p => p.Id)
            .Select(p => new PaiementResume(
                p.Id,
                p.DatePaiement,
                p.NumeroRecu,
                p.Inscription.Eleve.Nom + " " + p.Inscription.Eleve.Prenom,
                p.Inscription.Eleve.Matricule,
                p.Bareme.Regime,
                p.Bareme.NumeroTranche,
                p.MontantVerse,
                p.ModePaiement))
            .ToListAsync();
    }

    /// <summary>
    /// Reçus les plus récents, toutes années confondues pour rester accessibles
    /// après un changement d'année active. Filtre optionnel sur le numéro de reçu,
    /// le nom, le prénom ou le matricule.
    /// </summary>
    public Task<List<PaiementResume>> RechercherRecusAsync(string terme, int limite = 10)
    {
        var requete = _context.Paiements
            .Include(p => p.Bareme)
            .Include(p => p.Inscription).ThenInclude(i => i.Eleve)
            .AsQueryable();

        var recherche = terme.Trim();
        if (!string.IsNullOrEmpty(recherche))
        {
            var motif = $"%{recherche}%";
            requete = requete.Where(p =>
                EF.Functions.ILike(p.NumeroRecu, motif) ||
                EF.Functions.ILike(p.Inscription.Eleve.Nom, motif) ||
                EF.Functions.ILike(p.Inscription.Eleve.Prenom, motif) ||
                EF.Functions.ILike(p.Inscription.Eleve.Matricule, motif));
        }

        return requete
            .OrderByDescending(p => p.DatePaiement)
            .ThenByDescending(p => p.Id)
            .Take(limite)
            .Select(p => new PaiementResume(
                p.Id,
                p.DatePaiement,
                p.NumeroRecu,
                p.Inscription.Eleve.Nom + " " + p.Inscription.Eleve.Prenom,
                p.Inscription.Eleve.Matricule,
                p.Bareme.Regime,
                p.Bareme.NumeroTranche,
                p.MontantVerse,
                p.ModePaiement))
            .ToListAsync();
    }

    public Task<PaiementResume?> RechercherParNumeroRecuAsync(string numero)
    {
        var recherche = numero.Trim();

        return _context.Paiements
            .Include(p => p.Bareme)
            .Include(p => p.Inscription).ThenInclude(i => i.Eleve)
            .Where(p => p.NumeroRecu == recherche)
            .Select(p => new PaiementResume(
                p.Id,
                p.DatePaiement,
                p.NumeroRecu,
                p.Inscription.Eleve.Nom + " " + p.Inscription.Eleve.Prenom,
                p.Inscription.Eleve.Matricule,
                p.Bareme.Regime,
                p.Bareme.NumeroTranche,
                p.MontantVerse,
                p.ModePaiement))
            .FirstOrDefaultAsync();
    }

    public async Task<SituationFinanciere> ObtenirSituationFinanciereAsync(int inscriptionId)
    {
        var inscription = await _context.Inscriptions.FirstOrDefaultAsync(i => i.Id == inscriptionId)
            ?? throw new InvalidOperationException($"Aucune inscription trouvée pour l'identifiant {inscriptionId}.");

        // Seules les versions actives entrent dans le montant attendu : sans ce filtre,
        // une tranche remplacée serait comptée deux fois, l'ancienne et la nouvelle.
        var baremes = await _context.Baremes
            .Where(b => b.AnneeScolaireId == inscription.AnneeScolaireId
                        && b.Niveau == inscription.Niveau
                        && b.EstActif)
            .ToListAsync();

        if (baremes.Count == 0)
        {
            throw new InvalidOperationException(
                $"Aucun barème n'est défini pour le niveau « {inscription.Niveau} » sur l'année scolaire {inscription.AnneeScolaireId}. " +
                "La situation financière ne peut pas être établie tant que les tranches ne sont pas paramétrées.");
        }

        var montantAttendu = baremes.Sum(b => b.MontantAttendu);

        var montantPaye = await _context.Paiements
            .Where(p => p.InscriptionId == inscriptionId)
            .SumAsync(p => p.MontantVerse);

        return new SituationFinanciere(montantAttendu, montantPaye, montantAttendu - montantPaye);
    }

    public async Task<Paiement> EnregistrerPaiementAsync(
        int inscriptionId,
        int baremeId,
        decimal montant,
        string modePaiement,
        string partieVersante)
    {
        // L'auteur vient exclusivement de la session : il n'est jamais saisi ni paramétré.
        var utilisateur = _session.UtilisateurCourant
            ?? throw new InvalidOperationException(
                "Aucun utilisateur connecté : l'encaissement est impossible.");

        _session.ExigerEncaissement();

        if (montant <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(montant), "Le montant versé doit être strictement positif.");
        }

        var inscription = await _context.Inscriptions.FirstOrDefaultAsync(i => i.Id == inscriptionId)
            ?? throw new InvalidOperationException($"Aucune inscription trouvée pour l'identifiant {inscriptionId}.");

        var bareme = await _context.Baremes.FirstOrDefaultAsync(b => b.Id == baremeId)
            ?? throw new InvalidOperationException($"Aucun barème trouvé pour l'identifiant {baremeId}.");

        if (bareme.AnneeScolaireId != inscription.AnneeScolaireId || bareme.Niveau != inscription.Niveau)
        {
            throw new InvalidOperationException(
                $"Le barème {baremeId} (année {bareme.AnneeScolaireId}, niveau « {bareme.Niveau} ») ne correspond pas à " +
                $"l'inscription {inscriptionId} (année {inscription.AnneeScolaireId}, niveau « {inscription.Niveau} »).");
        }

        var montantPayeAvant = await _context.Paiements
            .Where(p => p.InscriptionId == inscriptionId)
            .SumAsync(p => p.MontantVerse);

        var paiement = new Paiement
        {
            InscriptionId = inscriptionId,
            BaremeId = baremeId,
            NumeroRecu = await GenererNumeroRecuAsync(),
            MontantVerse = montant,
            MontantPayeAvant = montantPayeAvant,
            MontantPayeApres = montantPayeAvant + montant,
            DatePaiement = DateTime.UtcNow,
            ModePaiement = modePaiement,
            PartieVersante = partieVersante,
            EnregistrePar = utilisateur.Libelle,
            EnregistreParUtilisateurId = utilisateur.Id
        };

        _context.Paiements.Add(paiement);
        await _context.SaveChangesAsync();

        await new JournalAuditService(_context).ConsignerAsync(
            utilisateur.Id,
            JournalAuditService.EnregistrementPaiement,
            $"Paiement {paiement.NumeroRecu}",
            $"{montant:N0} FCFA, {modePaiement}, inscription {inscriptionId}");

        return paiement;
    }

    private async Task<string> GenererNumeroRecuAsync()
    {
        var prefixe = $"GSBS-{DateTime.UtcNow.Year}-";

        var dernier = await _context.Paiements
            .Where(p => p.NumeroRecu.StartsWith(prefixe))
            .OrderByDescending(p => p.NumeroRecu)
            .Select(p => p.NumeroRecu)
            .FirstOrDefaultAsync();

        var suivant = 1;
        if (dernier is not null && int.TryParse(dernier[prefixe.Length..], out var dernierNumero))
        {
            suivant = dernierNumero + 1;
        }

        return prefixe + suivant.ToString("D6");
    }
}
