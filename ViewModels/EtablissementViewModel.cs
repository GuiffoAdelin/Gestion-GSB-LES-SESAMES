using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gestion_GSB_LES_SESAMES.Services;

namespace Gestion_GSB_LES_SESAMES.ViewModels;

/// <summary>
/// Informations de l'établissement, stockées en clé/valeur et destinées aux
/// documents officiels. RecuService pourra les lire ultérieurement.
/// </summary>
public partial class EtablissementViewModel : ViewModelBase
{
    public const string CleNom = "etablissement.nom";
    public const string CleNomCourt = "etablissement.nom_court";
    public const string CleDevise = "etablissement.devise";
    public const string CleAdresse = "etablissement.adresse";
    public const string CleTelephone = "etablissement.telephone";
    public const string CleEmail = "etablissement.email";
    public const string CleSiteWeb = "etablissement.site_web";
    public const string CleLogo = "etablissement.logo";

    private readonly ParametreService _parametreService;

    [ObservableProperty] private string _nom = string.Empty;
    [ObservableProperty] private string _nomCourt = string.Empty;
    [ObservableProperty] private string _devise = string.Empty;
    [ObservableProperty] private string _adresse = string.Empty;
    [ObservableProperty] private string _telephone = string.Empty;
    [ObservableProperty] private string _email = string.Empty;
    [ObservableProperty] private string _siteWeb = string.Empty;
    [ObservableProperty] private string _logo = string.Empty;
    [ObservableProperty] private string _message = string.Empty;
    [ObservableProperty] private bool _estEnCours;

    public EtablissementViewModel(ParametreService parametreService)
    {
        _parametreService = parametreService;
    }

    public async Task ChargerAsync()
    {
        Nom = await _parametreService.ObtenirAsync(CleNom, "Groupe Scolaire Bilingue Les Sésames");
        NomCourt = await _parametreService.ObtenirAsync(CleNomCourt, "GSB Les Sésames");
        Devise = await _parametreService.ObtenirAsync(CleDevise, "FCFA");
        Adresse = await _parametreService.ObtenirAsync(CleAdresse);
        Telephone = await _parametreService.ObtenirAsync(CleTelephone);
        Email = await _parametreService.ObtenirAsync(CleEmail);
        SiteWeb = await _parametreService.ObtenirAsync(CleSiteWeb);
        Logo = await _parametreService.ObtenirAsync(CleLogo, RecuService.CheminLogo() ?? string.Empty);
    }

    [RelayCommand]
    private async Task EnregistrerAsync()
    {
        if (EstEnCours) return;

        if (string.IsNullOrWhiteSpace(Nom) || string.IsNullOrWhiteSpace(NomCourt))
        {
            Message = "Le nom et le nom court de l'établissement sont obligatoires.";
            return;
        }

        EstEnCours = true;

        try
        {
            await _parametreService.DefinirAsync(CleNom, Nom.Trim());
            await _parametreService.DefinirAsync(CleNomCourt, NomCourt.Trim());
            await _parametreService.DefinirAsync(CleDevise, Devise.Trim());
            await _parametreService.DefinirAsync(CleAdresse, Adresse.Trim());
            await _parametreService.DefinirAsync(CleTelephone, Telephone.Trim());
            await _parametreService.DefinirAsync(CleEmail, Email.Trim());
            await _parametreService.DefinirAsync(CleSiteWeb, SiteWeb.Trim());
            await _parametreService.DefinirAsync(CleLogo, Logo.Trim());

            Message = "Informations de l'établissement enregistrées.";
        }
        catch (AutorisationRefuseeException ex)
        {
            Message = ex.Message;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Etablissement] Enregistrement impossible : {ex.GetType().Name}");
            Message = "Les informations n'ont pas pu être enregistrées.";
        }

        EstEnCours = false;
    }
}
