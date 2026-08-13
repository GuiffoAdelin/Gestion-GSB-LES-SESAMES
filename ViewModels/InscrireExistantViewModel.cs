using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gestion_GSB_LES_SESAMES.Models;
using Gestion_GSB_LES_SESAMES.Services;

namespace Gestion_GSB_LES_SESAMES.ViewModels;

public partial class InscrireExistantViewModel : ViewModelBase
{
    private static readonly string[] StatutsDisponibles = { "Nouveau", "Ancien" };

    private readonly InscriptionService _inscriptionService;
    private readonly AnneeScolaireService _anneeScolaireService;
    private readonly int _eleveId;

    private int _anneeScolaireId;

    [ObservableProperty] private string? _niveauSelectionne;
    [ObservableProperty] private string _classe = string.Empty;
    [ObservableProperty] private string _statut = StatutsDisponibles[0];

    [ObservableProperty] private string _anneeScolaire = string.Empty;
    [ObservableProperty] private string _message = string.Empty;
    [ObservableProperty] private bool _saisiePossible;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PeutConfirmer))]
    private bool _estEnCours;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PeutConfirmer))]
    private bool _inscriptionEnregistree;

    public InscrireExistantViewModel(
        InscriptionService inscriptionService,
        AnneeScolaireService anneeScolaireService,
        int eleveId,
        string nomComplet,
        string matricule)
    {
        _inscriptionService = inscriptionService;
        _anneeScolaireService = anneeScolaireService;
        _eleveId = eleveId;

        NomComplet = nomComplet;
        Matricule = matricule;
    }

    public string NomComplet { get; }
    public string Matricule { get; }
    public IReadOnlyList<string> Niveaux => Models.Niveaux.Tous;
    public IReadOnlyList<string> Statuts => StatutsDisponibles;

    // Même double barrière que AjouterEleveViewModel : EstEnCours couvre le traitement,
    // InscriptionEnregistree verrouille définitivement une fois la ligne écrite.
    public bool PeutConfirmer => !EstEnCours && !InscriptionEnregistree;

    public Action? SurAnnuler { get; set; }
    public Action<int>? SurInscriptionCreee { get; set; }

    public async Task ChargerAsync()
    {
        var annee = await _anneeScolaireService.ObtenirAnneeActiveAsync();

        if (annee is null)
        {
            Message = "Aucune année scolaire active. Activez une année avant d'inscrire cet élève.";
            return;
        }

        _anneeScolaireId = annee.Id;
        AnneeScolaire = annee.Libelle;
        SaisiePossible = true;
    }

    [RelayCommand]
    private async Task ConfirmerAsync()
    {
        if (!PeutConfirmer)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(NiveauSelectionne))
        {
            Message = "Sélectionnez le niveau de l'élève.";
            return;
        }

        if (string.IsNullOrWhiteSpace(Classe))
        {
            Message = "La classe est obligatoire.";
            return;
        }

        EstEnCours = true;
        Message = string.Empty;

        try
        {
            await _inscriptionService.InscrireEleveAsync(
                _eleveId, _anneeScolaireId, NiveauSelectionne, Classe.Trim(), Statut);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[InscrireExistant] Échec pour l'élève {_eleveId} : {ex}");

            Message = ex is InvalidOperationException or ArgumentException
                ? ex.Message
                : "L'inscription n'a pas pu être enregistrée.";

            EstEnCours = false;
            return;
        }

        InscriptionEnregistree = true;
        EstEnCours = false;

        SurInscriptionCreee?.Invoke(_eleveId);
    }

    [RelayCommand]
    private void Annuler() => SurAnnuler?.Invoke();
}
