using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gestion_GSB_LES_SESAMES.Models;
using Gestion_GSB_LES_SESAMES.Services;

namespace Gestion_GSB_LES_SESAMES.ViewModels;

public record LigneTarif(int Id, string Niveau, string Regime, int Tranche, decimal Montant, int Paiements)
{
    public string Libelle => $"{Niveau} · {Regime} · Tranche {Tranche}";
    public string MontantFormate => $"{Montant:N0} FCFA";
    public bool EstUtilise => Paiements > 0;
    public string Usage => Paiements switch
    {
        0 => "Aucun paiement rattaché",
        1 => "1 paiement rattaché",
        _ => $"{Paiements} paiements rattachés"
    };
}

public partial class BaremesViewModel : ViewModelBase
{
    private readonly BaremeService _baremeService;
    private readonly AnneeScolaireService _anneeScolaireService;

    private int _anneeId;
    private Func<Task>? _actionConfirmee;

    [ObservableProperty] private string _anneeScolaire = string.Empty;
    [ObservableProperty] private string _message = string.Empty;
    [ObservableProperty] private bool _estEnCours;
    [ObservableProperty] private bool _formulaireOuvert;
    [ObservableProperty] private string _demandeConfirmation = string.Empty;

    [ObservableProperty] private string _niveau = Niveaux.Primaire;
    [ObservableProperty] private string _regime = Regimes.Scolarite;
    [ObservableProperty] private int _tranche = 1;
    [ObservableProperty] private decimal _montant;
    [ObservableProperty] private LigneTarif? _tarifSelectionne;
    [ObservableProperty] private decimal _nouveauMontant;

    public BaremesViewModel(BaremeService baremeService, AnneeScolaireService anneeScolaireService)
    {
        _baremeService = baremeService;
        _anneeScolaireService = anneeScolaireService;
    }

    public IReadOnlyList<string> NiveauxDisponibles => Niveaux.Tous;
    public IReadOnlyList<string> RegimesDisponibles => Regimes.Tous;
    public ObservableCollection<LigneTarif> Tarifs { get; } = new();
    public bool AUneConfirmation => !string.IsNullOrEmpty(DemandeConfirmation);
    public bool ADesTarifs => Tarifs.Count > 0;

    public async Task ChargerAsync()
    {
        Tarifs.Clear();

        var annee = await _anneeScolaireService.ObtenirAnneeActiveAsync();
        if (annee is null)
        {
            Message = "Aucune année scolaire active. Activez une année pour configurer les tarifs.";
            return;
        }

        _anneeId = annee.Id;
        AnneeScolaire = annee.Libelle;

        var lignes = await _baremeService.ListerBaremesAsync(_anneeId);
        var usages = await _baremeService.CompterPaiementsParBaremeAsync(_anneeId);

        foreach (var b in lignes.Where(b => b.EstActif))
        {
            Tarifs.Add(new LigneTarif(b.Id, b.Niveau, b.Regime, b.NumeroTranche, b.MontantAttendu,
                usages.TryGetValue(b.Id, out var n) ? n : 0));
        }

        OnPropertyChanged(nameof(ADesTarifs));
        Message = Tarifs.Count == 0 ? $"Aucun tarif actif pour {AnneeScolaire}." : string.Empty;
    }

    [RelayCommand] private void OuvrirFormulaire() { FormulaireOuvert = true; Message = string.Empty; }
    [RelayCommand] private void FermerFormulaire() { FormulaireOuvert = false; Montant = 0; Tranche = 1; }

    [RelayCommand]
    private void DemanderCreation()
    {
        DemandeConfirmation = $"Créer le tarif {Niveau} · {Regime} · tranche {Tranche} à {Montant:N0} FCFA ?";
        _actionConfirmee = async () =>
        {
            await _baremeService.CreerBaremeAsync(_anneeId, Niveau, Regime, Tranche, Montant);
            Message = "Tarif créé.";
            FermerFormulaire();
        };
        OnPropertyChanged(nameof(AUneConfirmation));
    }

    [RelayCommand]
    private void DemanderModification(LigneTarif tarif)
    {
        if (tarif.EstUtilise)
        {
            Message = "Cette grille tarifaire est déjà utilisée par des paiements. "
                    + "Pour préserver l'historique financier, créez une nouvelle version du barème.";
            return;
        }

        if (NouveauMontant <= 0)
        {
            Message = "Saisissez le nouveau montant avant de modifier.";
            return;
        }

        var montant = NouveauMontant;
        DemandeConfirmation = $"Remplacer le montant de {tarif.Libelle} par {montant:N0} FCFA ?";
        _actionConfirmee = async () =>
        {
            await _baremeService.ModifierMontantAsync(tarif.Id, montant);
            NouveauMontant = 0;
            Message = "Montant modifié.";
        };
        OnPropertyChanged(nameof(AUneConfirmation));
    }

    [RelayCommand]
    private void DemanderVersionnage(LigneTarif tarif)
    {
        if (NouveauMontant <= 0)
        {
            Message = "Saisissez le nouveau montant avant de créer une version.";
            return;
        }

        var montant = NouveauMontant;
        DemandeConfirmation = $"Créer une nouvelle version de {tarif.Libelle} à {montant:N0} FCFA ? "
                            + "L'ancien tarif devient inactif et reste rattaché aux paiements déjà encaissés.";
        _actionConfirmee = async () =>
        {
            await _baremeService.VersionnerAsync(tarif.Id, montant);
            NouveauMontant = 0;
            Message = "Nouvelle version créée. Les anciens paiements conservent leur tarif d'origine.";
        };
        OnPropertyChanged(nameof(AUneConfirmation));
    }

    [RelayCommand]
    private async Task ConfirmerAsync()
    {
        if (_actionConfirmee is null || EstEnCours) return;

        EstEnCours = true;
        var action = _actionConfirmee;
        AnnulerConfirmation();

        try { await action(); await ChargerAsync(); }
        catch (AutorisationRefuseeException ex) { Message = ex.Message; }
        catch (ArgumentException ex) { Message = ex.Message; }
        catch (InvalidOperationException ex) { Message = ex.Message; }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Baremes] Opération impossible : {ex.GetType().Name}");
            Message = "L'opération n'a pas pu aboutir.";
        }

        EstEnCours = false;
    }

    [RelayCommand]
    private void AnnulerConfirmation()
    {
        DemandeConfirmation = string.Empty;
        _actionConfirmee = null;
        OnPropertyChanged(nameof(AUneConfirmation));
    }
}
