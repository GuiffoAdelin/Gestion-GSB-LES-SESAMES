using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gestion_GSB_LES_SESAMES.Services;

namespace Gestion_GSB_LES_SESAMES.ViewModels;

public partial class RechercheEleveViewModel : ViewModelBase
{
    private readonly EleveService _eleveService;

    [ObservableProperty]
    private string _termeRecherche = string.Empty;

    [ObservableProperty]
    private string _message = string.Empty;

    public ObservableCollection<EleveRechercheResultat> Resultats { get; } = new();

    public Action<int>? SurOuvertureFiche { get; set; }
    public Action? SurAjoutEleve { get; set; }

    [RelayCommand]
    private void AjouterEleve() => SurAjoutEleve?.Invoke();

    [RelayCommand]
    private void OuvrirFiche(EleveRechercheResultat resultat) => SurOuvertureFiche?.Invoke(resultat.Id);

    public RechercheEleveViewModel(EleveService eleveService)
    {
        _eleveService = eleveService;
    }

    [RelayCommand]
    private async Task RechercherAsync()
    {
        Resultats.Clear();

        if (string.IsNullOrWhiteSpace(TermeRecherche))
        {
            Message = "Saisissez un nom ou un prénom.";
            return;
        }

        var eleves = await _eleveService.RechercherParNomAsync(TermeRecherche.Trim());

        foreach (var resultat in eleves)
        {
            Resultats.Add(resultat);
        }

        Message = Resultats.Count switch
        {
            0 => "Aucun élève trouvé.",
            1 => "1 élève trouvé.",
            _ => $"{Resultats.Count} élèves trouvés."
        };
    }
}
