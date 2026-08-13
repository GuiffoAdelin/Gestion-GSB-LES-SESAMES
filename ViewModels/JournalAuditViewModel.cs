using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using Gestion_GSB_LES_SESAMES.Services;

namespace Gestion_GSB_LES_SESAMES.ViewModels;

public record LigneAudit(string Date, string Utilisateur, string Action, string Entite, string Motif);

public partial class JournalAuditViewModel : ViewModelBase
{
    public const string ToutesActions = "Toutes les actions";
    public const string TousUtilisateurs = "Tous les utilisateurs";

    private readonly JournalAuditService _journalAuditService;
    private List<LigneAudit> _tout = new();

    [ObservableProperty] private string _recherche = string.Empty;
    [ObservableProperty] private string _actionFiltre = ToutesActions;
    [ObservableProperty] private string _utilisateurFiltre = TousUtilisateurs;
    [ObservableProperty] private string _message = string.Empty;
    [ObservableProperty] private int _nombreAffiche;

    public JournalAuditViewModel(JournalAuditService journalAuditService)
    {
        _journalAuditService = journalAuditService;
    }

    public ObservableCollection<LigneAudit> Entrees { get; } = new();
    public ObservableCollection<string> Actions { get; } = new() { ToutesActions };
    public ObservableCollection<string> Utilisateurs { get; } = new() { TousUtilisateurs };
    public bool ADesEntrees => Entrees.Count > 0;

    public async Task ChargerAsync()
    {
        var entrees = await _journalAuditService.ListerDerniersAsync(200);

        _tout = entrees.Select(j => new LigneAudit(
            j.DateAction.ToLocalTime().ToString("dd/MM/yyyy à HH:mm"),
            j.Utilisateur is null ? "Compte supprimé" : j.Utilisateur.Identifiant,
            j.Action,
            j.EntiteConcernee,
            j.Motif)).ToList();

        Actions.Clear();
        Actions.Add(ToutesActions);
        foreach (var a in _tout.Select(e => e.Action).Distinct().OrderBy(a => a)) Actions.Add(a);

        Utilisateurs.Clear();
        Utilisateurs.Add(TousUtilisateurs);
        foreach (var u in _tout.Select(e => e.Utilisateur).Distinct().OrderBy(u => u)) Utilisateurs.Add(u);

        Appliquer();
    }

    private void Appliquer()
    {
        Entrees.Clear();

        var terme = Recherche.Trim();

        foreach (var e in _tout.Where(e =>
            (ActionFiltre == ToutesActions || e.Action == ActionFiltre) &&
            (UtilisateurFiltre == TousUtilisateurs || e.Utilisateur == UtilisateurFiltre) &&
            (terme.Length == 0
             || e.Entite.Contains(terme, StringComparison.OrdinalIgnoreCase)
             || e.Motif.Contains(terme, StringComparison.OrdinalIgnoreCase)
             || e.Action.Contains(terme, StringComparison.OrdinalIgnoreCase))))
        {
            Entrees.Add(e);
        }

        NombreAffiche = Entrees.Count;
        OnPropertyChanged(nameof(ADesEntrees));
        Message = Entrees.Count == 0 ? "Aucune entrée ne correspond aux filtres." : string.Empty;
    }

    partial void OnRechercheChanged(string value) => Appliquer();
    partial void OnActionFiltreChanged(string value) => Appliquer();
    partial void OnUtilisateurFiltreChanged(string value) => Appliquer();
}
