using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gestion_GSB_LES_SESAMES.Models;
using Gestion_GSB_LES_SESAMES.Services;

namespace Gestion_GSB_LES_SESAMES.ViewModels;

public partial class InscriptionsListeViewModel : ViewModelBase
{
    public const string TousLesNiveaux = "Tous les niveaux";

    private readonly InscriptionService _inscriptionService;
    private readonly AnneeScolaireService _anneeScolaireService;

    [ObservableProperty] private string _anneeScolaire = string.Empty;
    [ObservableProperty] private string _message = string.Empty;
    [ObservableProperty] private int _nombreAffiche;
    [ObservableProperty] private bool _aDesResultats;

    [ObservableProperty] private string _niveauFiltre = TousLesNiveaux;

    public InscriptionsListeViewModel(
        InscriptionService inscriptionService,
        AnneeScolaireService anneeScolaireService)
    {
        _inscriptionService = inscriptionService;
        _anneeScolaireService = anneeScolaireService;

        OptionsNiveau = new List<string> { TousLesNiveaux };
        OptionsNiveau.AddRange(Niveaux.Tous);
    }

    public List<string> OptionsNiveau { get; }
    public ObservableCollection<InscriptionResume> Resultats { get; } = new();

    public Action<int>? SurOuvertureFiche { get; set; }

    public async Task ChargerAsync()
    {
        var annee = await _anneeScolaireService.ObtenirAnneeActiveAsync();

        if (annee is null)
        {
            Message = "Aucune année scolaire active. Activez une année pour consulter les inscriptions.";
            return;
        }

        AnneeScolaire = annee.Libelle;
        await RafraichirAsync();
    }

    private async Task RafraichirAsync()
    {
        Resultats.Clear();

        var niveau = NiveauFiltre == TousLesNiveaux ? null : NiveauFiltre;
        var inscriptions = await _inscriptionService.ListerInscriptionsActivesAsync(niveau);

        foreach (var inscription in inscriptions)
        {
            Resultats.Add(inscription);
        }

        NombreAffiche = Resultats.Count;
        ADesResultats = Resultats.Count > 0;

        Message = ADesResultats
            ? string.Empty
            : niveau is null
                ? "Aucune inscription sur l'année scolaire active."
                : $"Aucune inscription en {niveau} sur l'année scolaire active.";
    }

    partial void OnNiveauFiltreChanged(string value)
    {
        if (!string.IsNullOrEmpty(AnneeScolaire))
        {
            _ = RafraichirAsync();
        }
    }

    [RelayCommand]
    private void OuvrirFiche(InscriptionResume resume) => SurOuvertureFiche?.Invoke(resume.EleveId);
}
