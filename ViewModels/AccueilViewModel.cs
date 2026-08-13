using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gestion_GSB_LES_SESAMES.Services;

namespace Gestion_GSB_LES_SESAMES.ViewModels;

public record RaccourciAccueil(string Titre, string Description);

public record StatistiqueAccueil(string Libelle, string Valeur, string Precision);

public partial class AccueilViewModel : ViewModelBase
{
    private readonly TableauDeBordService _tableauDeBordService;

    [ObservableProperty] private string _anneeScolaire = string.Empty;
    [ObservableProperty] private bool _aUneAnneeActive;
    [ObservableProperty] private string _message = string.Empty;

    public AccueilViewModel(TableauDeBordService tableauDeBordService)
    {
        _tableauDeBordService = tableauDeBordService;

        Raccourcis = new List<RaccourciAccueil>
        {
            new(MainWindowViewModel.DestinationEleves,
                "Rechercher un élève, ouvrir sa fiche ou en enregistrer un nouveau."),
            new(MainWindowViewModel.DestinationInscriptions,
                "Consulter les élèves inscrits pour l'année active et filtrer par niveau."),
            new(MainWindowViewModel.DestinationPaiements,
                "Suivre les encaissements de l'année et rééditer un reçu."),
            new(MainWindowViewModel.DestinationRecus,
                "Retrouver un reçu par numéro, nom ou matricule.")
        };
    }

    public IReadOnlyList<RaccourciAccueil> Raccourcis { get; }

    public List<StatistiqueAccueil> Statistiques { get; private set; } = new();

    public Action<string>? SurNavigation { get; set; }

    public async Task ChargerAsync()
    {
        var stats = await _tableauDeBordService.ObtenirStatistiquesAsync();

        AUneAnneeActive = stats.AUneAnneeActive;
        AnneeScolaire = stats.AnneeScolaire;

        if (!stats.AUneAnneeActive)
        {
            Message = "Aucune année scolaire active. Activez une année dans Paramètres pour voir les chiffres de l'année.";
        }

        var reste = stats.MontantAttenduAnneeActive - stats.MontantEncaisseAnneeActive;

        Statistiques = new List<StatistiqueAccueil>
        {
            new("Élèves enregistrés", stats.TotalEleves.ToString("N0"), "toutes années confondues"),
            new("Élèves inscrits", stats.ElevesInscritsAnneeActive.ToString("N0"), "sur l'année active"),
            new("Inscriptions", stats.InscriptionsAnneeActive.ToString("N0"), "sur l'année active"),
            new("Paiements", stats.PaiementsAnneeActive.ToString("N0"), "sur l'année active"),
            new("Total encaissé", Montant(stats.MontantEncaisseAnneeActive), "sur l'année active"),
            new("Total attendu", Montant(stats.MontantAttenduAnneeActive), "selon les barèmes de l'année"),
            new(reste >= 0 ? "Reste à encaisser" : "Avance encaissée", Montant(Math.Abs(reste)), "écart entre attendu et encaissé"),
            new("Reçus générés", stats.RecusGeneres.ToString("N0"), "toutes années confondues")
        };

        OnPropertyChanged(nameof(Statistiques));
    }

    [RelayCommand]
    private void Ouvrir(RaccourciAccueil raccourci) => SurNavigation?.Invoke(raccourci.Titre);

    private static string Montant(decimal valeur) => $"{valeur:N0} FCFA";
}
