using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gestion_GSB_LES_SESAMES.Models;
using Gestion_GSB_LES_SESAMES.Services;

namespace Gestion_GSB_LES_SESAMES.ViewModels;

public partial class RecherchesRecusViewModel : ViewModelBase
{
    private const int NombreAffiche = 10;

    private readonly PaiementService _paiementService;
    private readonly RecuService _recuService;

    [ObservableProperty] private string _recherche = string.Empty;
    [ObservableProperty] private string _message = string.Empty;
    [ObservableProperty] private string _soustitre = string.Empty;
    [ObservableProperty] private bool _aDesResultats;

    public RecherchesRecusViewModel(PaiementService paiementService, RecuService recuService)
    {
        _paiementService = paiementService;
        _recuService = recuService;
    }

    public ObservableCollection<PaiementResume> Resultats { get; } = new();

    public Task ChargerAsync() => RafraichirAsync();

    private async Task RafraichirAsync()
    {
        Message = string.Empty;
        Resultats.Clear();

        var terme = Recherche.Trim();

        try
        {
            foreach (var recu in await _paiementService.RechercherRecusAsync(terme, NombreAffiche))
            {
                Resultats.Add(recu);
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Recus] Recherche impossible : {ex}");
            ADesResultats = false;
            Message = "La liste des reçus n'a pas pu être chargée.";
            return;
        }

        ADesResultats = Resultats.Count > 0;

        Soustitre = string.IsNullOrEmpty(terme)
            ? $"Les {NombreAffiche} reçus les plus récents, toutes années confondues."
            : $"Reçus correspondant à « {terme} », du plus récent au plus ancien.";

        if (!ADesResultats)
        {
            Message = "Aucun reçu trouvé.";
        }
    }

    partial void OnRechercheChanged(string value) => _ = RafraichirAsync();

    [RelayCommand]
    private async Task OuvrirRecuAsync(PaiementResume recu)
    {
        Message = string.Empty;

        try
        {
            var chemin = Path.Combine(
                Path.GetTempPath(), "gsb-sesames-recus", $"{recu.NumeroRecu}.pdf");

            await _recuService.GenererRecuPdfAsync(recu.PaiementId, chemin);

            Process.Start(new ProcessStartInfo { FileName = chemin, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Recus] Ouverture impossible du reçu {recu.NumeroRecu} : {ex}");
            Message = $"Le reçu N° {recu.NumeroRecu} n'a pas pu être généré ou ouvert.";
        }
    }
}
