using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gestion_GSB_LES_SESAMES.Models;
using Gestion_GSB_LES_SESAMES.Services;
using Microsoft.EntityFrameworkCore;

namespace Gestion_GSB_LES_SESAMES.ViewModels;

public partial class AjouterEleveViewModel : ViewModelBase
{
    private const string StatutNouvelEleve = "Nouveau";

    private readonly EleveService _eleveService;
    private readonly InscriptionService _inscriptionService;
    private readonly AnneeScolaireService _anneeScolaireService;

    private int _anneeScolaireId;

    [ObservableProperty] private string _nom = string.Empty;
    [ObservableProperty] private string _prenom = string.Empty;
    [ObservableProperty] private DateTimeOffset? _dateNaissance;
    [ObservableProperty] private string _nomParent = string.Empty;
    [ObservableProperty] private string _telephoneParent = string.Empty;
    [ObservableProperty] private string? _niveauSelectionne;
    [ObservableProperty] private string _classe = string.Empty;

    [ObservableProperty] private string _anneeScolaire = string.Empty;
    [ObservableProperty] private string _message = string.Empty;
    [ObservableProperty] private bool _saisiePossible;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PeutConfirmer))]
    private bool _estEnCours;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PeutConfirmer))]
    private bool _eleveEnregistre;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EtapeSaisie))]
    private bool _etapeConfirmation;

    [ObservableProperty] private string _matriculePropose = string.Empty;

    public AjouterEleveViewModel(
        EleveService eleveService,
        InscriptionService inscriptionService,
        AnneeScolaireService anneeScolaireService)
    {
        _eleveService = eleveService;
        _inscriptionService = inscriptionService;
        _anneeScolaireService = anneeScolaireService;
    }

    public IReadOnlyList<string> Niveaux => Models.Niveaux.Tous;

    public bool EtapeSaisie => !EtapeConfirmation;

    // Une fois l'élève écrit en base, plus aucun second envoi n'est possible :
    // c'est ce verrou qui empêche le doublon, pas seulement l'état « en cours ».
    public bool PeutConfirmer => !EstEnCours && !EleveEnregistre;

    public Action? SurAnnuler { get; set; }
    public Action<int>? SurEleveCree { get; set; }

    public async Task ChargerAsync()
    {
        var annee = await _anneeScolaireService.ObtenirAnneeActiveAsync();

        if (annee is null)
        {
            Message = "Aucune année scolaire active. Activez une année avant d'inscrire un élève.";
            return;
        }

        _anneeScolaireId = annee.Id;
        AnneeScolaire = annee.Libelle;
        SaisiePossible = true;
    }

    [RelayCommand]
    private async Task PreparerAsync()
    {
        Message = string.Empty;

        if (string.IsNullOrWhiteSpace(Nom) || string.IsNullOrWhiteSpace(Prenom))
        {
            Message = "Le nom et le prénom sont obligatoires.";
            return;
        }

        if (DateNaissance is null)
        {
            Message = "La date de naissance est obligatoire.";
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

        try
        {
            MatriculePropose = await _eleveService.GenererMatriculeAsync(_anneeScolaireId, NiveauSelectionne);
            EtapeConfirmation = true;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[AjouterEleve] Génération du matricule impossible : {ex}");
            Message = "Le matricule n'a pas pu être généré. Vérifiez le paramétrage de l'année scolaire.";
        }
        finally
        {
            EstEnCours = false;
        }
    }

    [RelayCommand]
    private void Modifier()
    {
        EtapeConfirmation = false;
        Message = string.Empty;
    }

    [RelayCommand]
    private async Task ConfirmerAsync()
    {
        if (!PeutConfirmer)
        {
            return;
        }

        EstEnCours = true;
        Message = string.Empty;

        Eleve eleve;
        try
        {
            eleve = await _eleveService.CreerEleveAsync(new Eleve
            {
                Matricule = MatriculePropose,
                Nom = Nom.Trim(),
                Prenom = Prenom.Trim(),
                DateNaissance = new DateTime(
                    DateNaissance!.Value.Year, DateNaissance.Value.Month, DateNaissance.Value.Day,
                    0, 0, 0, DateTimeKind.Utc),
                NomParent = NomParent.Trim(),
                TelephoneParent = TelephoneParent.Trim()
            });
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[AjouterEleve] Création de l'élève impossible : {ex}");

            Message = ex is InvalidOperationException or DbUpdateException
                ? $"Le matricule {MatriculePropose} vient d'être attribué à un autre élève. Revenez en arrière puis validez à nouveau pour en obtenir un neuf."
                : "L'élève n'a pas pu être enregistré.";

            EstEnCours = false;
            return;
        }

        // L'élève est en base : plus aucun second enregistrement ne doit partir, et un échec
        // de l'inscription ne doit pas laisser croire que la création a échoué.
        EleveEnregistre = true;

        try
        {
            await _inscriptionService.InscrireEleveAsync(
                eleve.Id, _anneeScolaireId, NiveauSelectionne!, Classe.Trim(), StatutNouvelEleve);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[AjouterEleve] Inscription impossible pour l'élève {eleve.Id} : {ex}");
            Message = $"L'élève {MatriculePropose} a bien été créé, mais son inscription pour {AnneeScolaire} a échoué. "
                    + "Reprenez l'inscription depuis sa fiche.";
            EstEnCours = false;
            return;
        }

        EstEnCours = false;
        SurEleveCree?.Invoke(eleve.Id);
    }

    [RelayCommand]
    private void Annuler() => SurAnnuler?.Invoke();
}
