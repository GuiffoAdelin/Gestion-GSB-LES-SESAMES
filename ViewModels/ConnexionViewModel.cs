using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gestion_GSB_LES_SESAMES.Models;
using Gestion_GSB_LES_SESAMES.Services;

namespace Gestion_GSB_LES_SESAMES.ViewModels;

public partial class ConnexionViewModel : ViewModelBase
{
    private readonly AuthentificationService _authentificationService;

    [ObservableProperty] private string _identifiant = string.Empty;
    [ObservableProperty] private string _motDePasse = string.Empty;
    [ObservableProperty] private string _confirmationMotDePasse = string.Empty;
    [ObservableProperty] private string _nom = string.Empty;
    [ObservableProperty] private string _prenom = string.Empty;
    [ObservableProperty] private string _message = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PeutValider))]
    private bool _estEnCours;

    /// <summary>Aucun administrateur actif en base : le premier compte doit être créé.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LibelleBouton))]
    private bool _premierDemarrage;

    public ConnexionViewModel(AuthentificationService authentificationService)
    {
        _authentificationService = authentificationService;
    }

    /// <summary>Logo officiel chargé depuis Images, ou null s'il n'a pas été déposé.</summary>
    public Bitmap? Logo { get; } = ChargerLogo();

    public bool ALogo => Logo is not null;

    private static Bitmap? ChargerLogo()
    {
        var chemin = RecuService.CheminLogo();

        if (chemin is null)
        {
            return null;
        }

        try
        {
            return new Bitmap(chemin);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Connexion] Logo illisible : {ex.GetType().Name}");
            return null;
        }
    }

    public bool PeutValider => !EstEnCours;

    public string LibelleBouton => PremierDemarrage ? "Créer le compte administrateur" : "Se connecter";

    public Action<Utilisateur>? SurConnexionReussie { get; set; }

    public async Task ChargerAsync()
    {
        try
        {
            PremierDemarrage = await _authentificationService.PremierDemarrageAsync();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Connexion] État initial illisible : {ex.GetType().Name}");
            Message = "La base de données n'est pas accessible.";
        }

        if (PremierDemarrage)
        {
            Message = "Aucun compte n'existe encore. Créez le compte administrateur de l'établissement.";
        }
    }

    [RelayCommand]
    private async Task ValiderAsync()
    {
        if (EstEnCours)
        {
            return;
        }

        EstEnCours = true;
        Message = string.Empty;

        try
        {
            if (PremierDemarrage)
            {
                await CreerPremierCompteAsync();
            }
            else
            {
                await SeConnecterAsync();
            }
        }
        finally
        {
            EstEnCours = false;
        }
    }

    private async Task SeConnecterAsync()
    {
        RetourConnexion retour;
        try
        {
            retour = await _authentificationService.ConnecterAsync(Identifiant, MotDePasse);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Connexion] Échec technique : {ex.GetType().Name}");
            Message = "La connexion n'a pas pu aboutir. Réessayez.";
            return;
        }

        switch (retour.Resultat)
        {
            case ResultatConnexion.Reussie:
                MotDePasse = string.Empty;
                SurConnexionReussie?.Invoke(retour.Utilisateur!);
                break;

            case ResultatConnexion.CompteDesactive:
                MotDePasse = string.Empty;
                Message = "Ce compte est désactivé. Contactez l'administrateur.";
                break;

            default:
                // Message unique : il ne révèle pas lequel des deux champs est erroné.
                MotDePasse = string.Empty;
                Message = "Identifiant ou mot de passe incorrect.";
                break;
        }
    }

    private async Task CreerPremierCompteAsync()
    {
        if (MotDePasse != ConfirmationMotDePasse)
        {
            Message = "Les deux mots de passe ne correspondent pas.";
            return;
        }

        Utilisateur utilisateur;
        try
        {
            utilisateur = await _authentificationService.CreerPremierAdministrateurAsync(
                Identifiant, MotDePasse, Nom, Prenom);
        }
        catch (ArgumentException ex)
        {
            Message = ex.Message;
            return;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Connexion] Création du premier compte impossible : {ex.GetType().Name}");
            Message = "Le compte n'a pas pu être créé.";
            return;
        }

        MotDePasse = string.Empty;
        ConfirmationMotDePasse = string.Empty;

        SurConnexionReussie?.Invoke(utilisateur);
    }
}
