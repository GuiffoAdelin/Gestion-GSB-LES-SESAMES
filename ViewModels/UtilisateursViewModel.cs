using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gestion_GSB_LES_SESAMES.Services;

namespace Gestion_GSB_LES_SESAMES.ViewModels;

public record LigneUtilisateur(
    int Id, string NomComplet, string Identifiant, string Role,
    bool EstActif, DateTime DateCreation, DateTime? DerniereConnexion)
{
    public string Etat => EstActif ? "Actif" : "Désactivé";

    public string Creation => DateCreation.ToLocalTime().ToString("dd/MM/yyyy");

    public string Connexion => DerniereConnexion is null
        ? "Jamais connecté"
        : DerniereConnexion.Value.ToLocalTime().ToString("dd/MM/yyyy à HH:mm");

    public string LibelleBascule => EstActif ? "Désactiver" : "Activer";
}

public partial class UtilisateursViewModel : ViewModelBase
{
    private readonly AuthentificationService _authentificationService;
    private readonly SessionUtilisateur _session;

    [ObservableProperty] private string _message = string.Empty;
    [ObservableProperty] private bool _estEnCours;
    [ObservableProperty] private bool _formulaireOuvert;

    [ObservableProperty] private string _identifiant = string.Empty;
    [ObservableProperty] private string _motDePasse = string.Empty;
    [ObservableProperty] private string _confirmation = string.Empty;
    [ObservableProperty] private string _nom = string.Empty;
    [ObservableProperty] private string _prenom = string.Empty;
    [ObservableProperty] private string _role = Roles.Caissier;

    /// <summary>Action en attente de confirmation, décrite en clair à l'utilisateur.</summary>
    [ObservableProperty] private string _demandeConfirmation = string.Empty;
    private Func<Task>? _actionConfirmee;

    public UtilisateursViewModel(AuthentificationService authentificationService, SessionUtilisateur session)
    {
        _authentificationService = authentificationService;
        _session = session;
    }

    public IReadOnlyList<string> RolesDisponibles => Roles.Tous;
    public ObservableCollection<LigneUtilisateur> Utilisateurs { get; } = new();

    public bool AUneConfirmation => !string.IsNullOrEmpty(DemandeConfirmation);

    public async Task ChargerAsync()
    {
        Utilisateurs.Clear();

        foreach (var u in await _authentificationService.ListerUtilisateursAsync(_session))
        {
            Utilisateurs.Add(new LigneUtilisateur(
                u.Id, $"{u.Nom} {u.Prenom}".Trim(), u.Identifiant, u.Role,
                u.EstActif, u.DateCreation, u.DerniereConnexion));
        }
    }

    [RelayCommand]
    private void OuvrirFormulaire()
    {
        FormulaireOuvert = true;
        Message = string.Empty;
    }

    [RelayCommand]
    private void FermerFormulaire()
    {
        FormulaireOuvert = false;
        Identifiant = Nom = Prenom = string.Empty;
        MotDePasse = Confirmation = string.Empty;
        Role = Roles.Caissier;
    }

    [RelayCommand]
    private async Task CreerAsync()
    {
        if (EstEnCours)
        {
            return;
        }

        if (MotDePasse != Confirmation)
        {
            Message = "Les deux mots de passe ne correspondent pas.";
            return;
        }

        EstEnCours = true;

        await Executer(async () =>
        {
            await _authentificationService.CreerUtilisateurAsync(
                _session, Identifiant, MotDePasse, Nom, Prenom, Role);

            Message = $"Compte « {Identifiant.Trim()} » créé avec le rôle {Role}.";
            FermerFormulaire();
        });

        EstEnCours = false;
    }

    [RelayCommand]
    private void DemanderBascule(LigneUtilisateur ligne)
    {
        DemandeConfirmation = ligne.EstActif
            ? $"Désactiver le compte « {ligne.Identifiant} » ? Il ne pourra plus se connecter. Son historique est conservé."
            : $"Réactiver le compte « {ligne.Identifiant} » ?";

        _actionConfirmee = async () =>
        {
            await _authentificationService.DefinirEtatCompteAsync(_session, ligne.Id, !ligne.EstActif);
            Message = ligne.EstActif
                ? $"Compte « {ligne.Identifiant} » désactivé."
                : $"Compte « {ligne.Identifiant} » réactivé.";
        };

        OnPropertyChanged(nameof(AUneConfirmation));
    }

    [RelayCommand]
    private void DemanderChangementRole(LigneUtilisateur ligne)
    {
        DemandeConfirmation =
            $"Attribuer le rôle « {Role} » au compte « {ligne.Identifiant} » ? Ses droits changent immédiatement.";

        _actionConfirmee = async () =>
        {
            await _authentificationService.DefinirRoleAsync(_session, ligne.Id, Role);
            Message = $"Rôle de « {ligne.Identifiant} » changé en {Role}.";
        };

        OnPropertyChanged(nameof(AUneConfirmation));
    }

    [RelayCommand]
    private void DemanderReinitialisation(LigneUtilisateur ligne)
    {
        if (MotDePasse.Length < 8 || MotDePasse != Confirmation)
        {
            Message = "Saisissez le nouveau mot de passe deux fois, avec au moins 8 caractères, "
                    + "puis relancez la réinitialisation.";
            return;
        }

        DemandeConfirmation = $"Réinitialiser le mot de passe du compte « {ligne.Identifiant} » ?";

        var nouveau = MotDePasse;
        _actionConfirmee = async () =>
        {
            await _authentificationService.ReinitialiserMotDePasseAsync(_session, ligne.Id, nouveau);
            MotDePasse = Confirmation = string.Empty;
            Message = $"Mot de passe de « {ligne.Identifiant} » réinitialisé.";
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

        await Executer(action);
        EstEnCours = false;
    }

    [RelayCommand]
    private void AnnulerConfirmation()
    {
        DemandeConfirmation = string.Empty;
        _actionConfirmee = null;
        OnPropertyChanged(nameof(AUneConfirmation));
    }

    private async Task Executer(Func<Task> action)
    {
        try
        {
            await action();
            await ChargerAsync();
        }
        catch (AutorisationRefuseeException ex)
        {
            Message = ex.Message;
        }
        catch (ArgumentException ex)
        {
            Message = ex.Message;
        }
        catch (InvalidOperationException ex)
        {
            Message = ex.Message;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Utilisateurs] Opération impossible : {ex.GetType().Name}");
            Message = "L'opération n'a pas pu aboutir.";
        }
    }
}
