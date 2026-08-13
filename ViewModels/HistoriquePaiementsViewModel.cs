using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gestion_GSB_LES_SESAMES.Data;
using Gestion_GSB_LES_SESAMES.Services;
using Microsoft.EntityFrameworkCore;

namespace Gestion_GSB_LES_SESAMES.ViewModels;

public record LignePaiement(
    int PaiementId,
    string NumeroRecu,
    string Date,
    string Tranche,
    string Montant,
    string ModePaiement,
    string PartieVersante,
    string EnregistrePar);

public partial class HistoriquePaiementsViewModel : ViewModelBase
{
    private readonly AppDbContext _context;
    private readonly PaiementService _paiementService;
    private readonly RecuService _recuService;
    private readonly int _inscriptionId;

    [ObservableProperty] private string _montantAttendu = string.Empty;
    [ObservableProperty] private string _montantPaye = string.Empty;
    [ObservableProperty] private string _libelleSolde = string.Empty;
    [ObservableProperty] private string _montantSolde = string.Empty;
    [ObservableProperty] private int _nombrePaiements;
    [ObservableProperty] private bool _aUnResume;
    [ObservableProperty] private bool _aDesPaiements;
    [ObservableProperty] private string _message = string.Empty;

    public HistoriquePaiementsViewModel(
        AppDbContext context,
        PaiementService paiementService,
        RecuService recuService,
        int inscriptionId,
        string nomComplet,
        string matricule)
    {
        _context = context;
        _paiementService = paiementService;
        _recuService = recuService;
        _inscriptionId = inscriptionId;

        NomComplet = nomComplet;
        Matricule = matricule;
    }

    public string NomComplet { get; }
    public string Matricule { get; }
    public ObservableCollection<LignePaiement> Paiements { get; } = new();

    public Action? SurRetour { get; set; }

    public async Task ChargerAsync()
    {
        var inscriptionExiste = await _context.Inscriptions.AnyAsync(i => i.Id == _inscriptionId);
        if (!inscriptionExiste)
        {
            Message = "L'inscription liée à cet élève est introuvable.";
            return;
        }

        var paiements = await _context.Paiements
            .Include(p => p.Bareme)
            .Where(p => p.InscriptionId == _inscriptionId)
            .OrderByDescending(p => p.DatePaiement)
            .ThenByDescending(p => p.Id)
            .ToListAsync();

        foreach (var paiement in paiements)
        {
            Paiements.Add(new LignePaiement(
                paiement.Id,
                paiement.NumeroRecu,
                paiement.DatePaiement.ToLocalTime().ToString("dd/MM/yyyy à HH:mm"),
                $"{paiement.Bareme.Regime} · Tranche {paiement.Bareme.NumeroTranche}",
                Formater(paiement.MontantVerse),
                paiement.ModePaiement,
                paiement.PartieVersante,
                paiement.EnregistrePar));
        }

        NombrePaiements = Paiements.Count;
        ADesPaiements = Paiements.Count > 0;

        try
        {
            var situation = await _paiementService.ObtenirSituationFinanciereAsync(_inscriptionId);

            MontantAttendu = Formater(situation.MontantAttendu);
            MontantPaye = Formater(situation.MontantPaye);
            LibelleSolde = situation.Solde < 0 ? "Avance" : "Reste à payer";
            MontantSolde = Formater(Math.Abs(situation.Solde));
            AUnResume = true;
        }
        catch (InvalidOperationException ex)
        {
            Message = ex.Message;
        }
    }

    [RelayCommand]
    private async Task ReimprimerAsync(LignePaiement ligne)
    {
        Message = string.Empty;

        try
        {
            var chemin = Path.Combine(
                Path.GetTempPath(), "gsb-sesames-recus", $"{ligne.NumeroRecu}.pdf");

            await _recuService.GenererRecuPdfAsync(ligne.PaiementId, chemin);

            Process.Start(new ProcessStartInfo
            {
                FileName = chemin,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Historique] Réimpression impossible du paiement {ligne.PaiementId} : {ex}");
            Message = $"Le reçu N° {ligne.NumeroRecu} n'a pas pu être réédité ou ouvert.";
        }
    }

    [RelayCommand]
    private void Retour() => SurRetour?.Invoke();

    private static string Formater(decimal montant) => $"{montant:N0} FCFA";
}
