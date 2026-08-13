using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gestion_GSB_LES_SESAMES.Models;
using Gestion_GSB_LES_SESAMES.Services;

namespace Gestion_GSB_LES_SESAMES.ViewModels;

public partial class PaiementsListeViewModel : ViewModelBase
{
    private readonly PaiementService _paiementService;
    private readonly AnneeScolaireService _anneeScolaireService;
    private readonly RecuService _recuService;

    private List<PaiementResume> _tous = new();

    [ObservableProperty] private string _anneeScolaire = string.Empty;
    [ObservableProperty] private string _totalEncaisse = string.Empty;
    [ObservableProperty] private int _nombreAffiche;
    [ObservableProperty] private bool _aDesResultats;
    [ObservableProperty] private string _message = string.Empty;
    [ObservableProperty] private string _recherche = string.Empty;

    public PaiementsListeViewModel(
        PaiementService paiementService,
        AnneeScolaireService anneeScolaireService,
        RecuService recuService)
    {
        _paiementService = paiementService;
        _anneeScolaireService = anneeScolaireService;
        _recuService = recuService;
    }

    public ObservableCollection<PaiementResume> Paiements { get; } = new();

    public async Task ChargerAsync()
    {
        var annee = await _anneeScolaireService.ObtenirAnneeActiveAsync();

        if (annee is null)
        {
            Message = "Aucune année scolaire active.";
            return;
        }

        AnneeScolaire = annee.Libelle;
        _tous = await _paiementService.ListerPaiementsAsync(annee.Id);

        // Le total porte sur l'année entière, pas sur le filtre de recherche.
        TotalEncaisse = $"{_tous.Sum(p => p.Montant):N0} FCFA";

        Appliquer();
    }

    private void Appliquer()
    {
        Paiements.Clear();

        var terme = Recherche.Trim();
        var filtres = string.IsNullOrEmpty(terme)
            ? _tous
            : _tous.Where(p =>
                p.NomEleve.Contains(terme, StringComparison.OrdinalIgnoreCase) ||
                p.NumeroRecu.Contains(terme, StringComparison.OrdinalIgnoreCase)).ToList();

        foreach (var paiement in filtres)
        {
            Paiements.Add(paiement);
        }

        NombreAffiche = Paiements.Count;
        ADesResultats = Paiements.Count > 0;

        Message = ADesResultats
            ? string.Empty
            : _tous.Count == 0
                ? "Aucun paiement enregistré sur cette année scolaire."
                : $"Aucun paiement ne correspond à « {terme} ».";
    }

    partial void OnRechercheChanged(string value)
    {
        if (_tous.Count > 0 || !string.IsNullOrEmpty(AnneeScolaire))
        {
            Appliquer();
        }
    }

    [RelayCommand]
    private async Task ReimprimerAsync(PaiementResume paiement)
    {
        Message = string.Empty;

        try
        {
            var chemin = Path.Combine(
                Path.GetTempPath(), "gsb-sesames-recus", $"{paiement.NumeroRecu}.pdf");

            await _recuService.GenererRecuPdfAsync(paiement.PaiementId, chemin);

            Process.Start(new ProcessStartInfo { FileName = chemin, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Paiements] Réimpression impossible du paiement {paiement.PaiementId} : {ex}");
            Message = $"Le reçu N° {paiement.NumeroRecu} n'a pas pu être réédité ou ouvert.";
        }
    }
}
