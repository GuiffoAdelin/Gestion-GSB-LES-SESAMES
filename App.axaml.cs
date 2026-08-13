using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Data.Core;
using Avalonia.Data.Core.Plugins;
using System.Linq;
using Avalonia.Markup.Xaml;
using Gestion_GSB_LES_SESAMES.Data;
using Gestion_GSB_LES_SESAMES.Models;
using Gestion_GSB_LES_SESAMES.Services;
using Gestion_GSB_LES_SESAMES.ViewModels;
using Gestion_GSB_LES_SESAMES.Views;

namespace Gestion_GSB_LES_SESAMES;

public partial class App : Application
{
    private AppDbContext? _context;
    private SessionUtilisateur? _session;
    private IClassicDesktopStyleApplicationLifetime? _bureau;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // Avoid duplicate validations from both Avalonia and the CommunityToolkit.
            // More info: https://docs.avaloniaui.net/docs/guides/development-guides/data-validation#manage-validationplugins
            DisableAvaloniaDataAnnotationValidation();

            _bureau = desktop;
            _context = new AppDbContext(AppDbContextFactory.CreateOptions());
            _session = new SessionUtilisateur();

            AfficherConnexion();
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>L'application démarre sur la connexion et y revient à la déconnexion.</summary>
    private void AfficherConnexion()
    {
        var vm = new ConnexionViewModel(new AuthentificationService(_context!));
        var fenetre = new ConnexionWindow { DataContext = vm };

        vm.SurConnexionReussie = utilisateur => AfficherApplication(utilisateur, fenetre);
        fenetre.Opened += async (_, _) => await vm.ChargerAsync();

        RemplacerFenetre(fenetre);
    }

    private void AfficherApplication(Utilisateur utilisateur, Window connexion)
    {
        _session!.Connexion(utilisateur);

        var paiementService = new PaiementService(_context!, _session);

        var vm = new MainWindowViewModel(
            new RechercheEleveViewModel(new EleveService(_context!)),
            _context!,
            paiementService,
            _session)
        {
            SurDeconnexion = Deconnecter
        };

        var fenetre = new MainWindow { DataContext = vm };

        _bureau!.MainWindow = fenetre;
        fenetre.Show();
        connexion.Close();
    }

    private async void Deconnecter()
    {
        if (_session!.UtilisateurId is int utilisateurId)
        {
            await new JournalAuditService(_context!).ConsignerAsync(
                utilisateurId, JournalAuditService.Deconnexion, $"Utilisateur {_session.Identifiant}");
        }

        _session.Deconnexion();
        AfficherConnexion();
    }

    /// <summary>
    /// La nouvelle fenêtre est ouverte avant la fermeture de l'ancienne :
    /// l'application ne se termine jamais entre deux écrans.
    /// </summary>
    private void RemplacerFenetre(Window fenetre)
    {
        var precedente = _bureau!.MainWindow;

        _bureau.MainWindow = fenetre;
        fenetre.Show();

        precedente?.Close();
    }

    private void DisableAvaloniaDataAnnotationValidation()
    {
        // Get an array of plugins to remove
        var dataValidationPluginsToRemove =
            BindingPlugins.DataValidators.OfType<DataAnnotationsValidationPlugin>().ToArray();

        // remove each entry found
        foreach (var plugin in dataValidationPluginsToRemove)
        {
            BindingPlugins.DataValidators.Remove(plugin);
        }
    }
}
