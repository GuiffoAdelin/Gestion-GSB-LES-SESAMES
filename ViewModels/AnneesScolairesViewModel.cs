using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gestion_GSB_LES_SESAMES.Data;
using Gestion_GSB_LES_SESAMES.Services;
using Microsoft.EntityFrameworkCore;

namespace Gestion_GSB_LES_SESAMES.ViewModels;

public record LigneAnneeScolaire(
    int Id, string Libelle, bool EstActive, int Inscriptions, int Paiements)
{
    public string Etat => EstActive ? "Année active" : "Clôturée";

    public string Volumes => $"{Inscriptions} inscription(s), {Paiements} paiement(s)";

    /// <summary>Une année portant des données ne peut jamais être supprimée.</summary>
    public bool ADesDonnees => Inscriptions > 0 || Paiements > 0;
}

public partial class AnneesScolairesViewModel : ViewModelBase
{
    private readonly AnneeScolaireService _anneeScolaireService;
    private readonly AppDbContext _context;

    [ObservableProperty] private string _message = string.Empty;
    [ObservableProperty] private bool _estEnCours;
    [ObservableProperty] private string _nouveauLibelle = string.Empty;
    [ObservableProperty] private string _demandeConfirmation = string.Empty;

    private Func<Task>? _actionConfirmee;

    public AnneesScolairesViewModel(AnneeScolaireService anneeScolaireService, AppDbContext context)
    {
        _anneeScolaireService = anneeScolaireService;
        _context = context;
    }

    public ObservableCollection<LigneAnneeScolaire> Annees { get; } = new();

    public bool AUneConfirmation => !string.IsNullOrEmpty(DemandeConfirmation);

    public async Task ChargerAsync()
    {
        Annees.Clear();

        var lignes = await _context.AnneesScolaires
            .OrderByDescending(a => a.EstActive)
            .ThenByDescending(a => a.Libelle)
            .Select(a => new LigneAnneeScolaire(
                a.Id,
                a.Libelle,
                a.EstActive,
                _context.Inscriptions.Count(i => i.AnneeScolaireId == a.Id),
                _context.Paiements.Count(p => p.Inscription.AnneeScolaireId == a.Id)))
            .ToListAsync();

        foreach (var ligne in lignes)
        {
            Annees.Add(ligne);
        }
    }

    [RelayCommand]
    private void DemanderCreation()
    {
        var libelle = NouveauLibelle.Trim();

        if (!System.Text.RegularExpressions.Regex.IsMatch(libelle, @"^\d{4}-\d{4}$"))
        {
            Message = "Le libellé doit avoir la forme 2027-2028.";
            return;
        }

        var debut = int.Parse(libelle[..4]);
        var fin = int.Parse(libelle[5..]);

        if (fin != debut + 1)
        {
            Message = "La seconde année doit suivre immédiatement la première, par exemple 2027-2028.";
            return;
        }

        if (Annees.Any(a => a.Libelle == libelle))
        {
            Message = $"L'année « {libelle} » existe déjà.";
            return;
        }

        DemandeConfirmation = $"Créer l'année scolaire « {libelle} » ? Elle sera créée inactive : "
                            + "vous pourrez l'activer ensuite, ce qui clôturera l'année en cours.";

        _actionConfirmee = async () =>
        {
            await _anneeScolaireService.CreerAnneeScolaireAsync(libelle, false);
            NouveauLibelle = string.Empty;
            Message = $"Année « {libelle} » créée. Elle est inactive.";
        };

        OnPropertyChanged(nameof(AUneConfirmation));
    }

    [RelayCommand]
    private void DemanderActivation(LigneAnneeScolaire annee)
    {
        var active = Annees.FirstOrDefault(a => a.EstActive);

        DemandeConfirmation = active is null
            ? $"Activer l'année « {annee.Libelle} » ?"
            : $"Activer l'année « {annee.Libelle} » ? L'année « {active.Libelle} » sera clôturée. "
              + "Les écrans Inscriptions, Paiements et les fiches élèves basculeront sur la nouvelle année. "
              + "Aucune donnée historique n'est supprimée.";

        _actionConfirmee = async () =>
        {
            await _anneeScolaireService.ActiverAnneeScolaireAsync(annee.Id);
            Message = $"Année « {annee.Libelle} » activée.";
        };

        OnPropertyChanged(nameof(AUneConfirmation));
    }

    [RelayCommand]
    private async Task ConfirmerAsync()
    {
        if (_actionConfirmee is null || EstEnCours)
        {
            return;
        }

        EstEnCours = true;
        var action = _actionConfirmee;
        AnnulerConfirmation();

        try
        {
            await action();
            await ChargerAsync();
        }
        catch (AutorisationRefuseeException ex)
        {
            Message = ex.Message;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Annees] Opération impossible : {ex.GetType().Name}");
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
