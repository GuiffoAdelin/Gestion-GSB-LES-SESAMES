using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gestion_GSB_LES_SESAMES.Data;
using Gestion_GSB_LES_SESAMES.Services;

namespace Gestion_GSB_LES_SESAMES.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    public const string DestinationEleves = "Élèves";
    public const string DestinationInscriptions = "Inscriptions";
    public const string DestinationPaiements = "Paiements";
    public const string DestinationRecus = "Reçus";
    public const string DestinationParametres = "Paramètres";
    public const string DestinationAccueil = "Accueil";
    public const string DestinationRapports = "Rapports et exports";

    private readonly RechercheEleveViewModel _rechercheEleve;
    private readonly AppDbContext _context;
    private readonly PaiementService _paiementService;
    private readonly SessionUtilisateur _session;

    [ObservableProperty]
    private object? _vueCourante;

    public MainWindowViewModel(
        RechercheEleveViewModel rechercheEleve,
        AppDbContext context,
        PaiementService paiementService,
        SessionUtilisateur session)
    {
        _rechercheEleve = rechercheEleve;
        _context = context;
        _paiementService = paiementService;
        _session = session;

        _rechercheEleve.SurOuvertureFiche = eleveId => OuvrirFicheCommand.Execute(eleveId);
        _rechercheEleve.SurAjoutEleve = () => OuvrirAjoutEleveCommand.Execute(null);

        Destinations = new List<ElementNavigation>
        {
            new(DestinationAccueil),
            new(DestinationEleves),
            new(DestinationInscriptions),
            new(DestinationPaiements),
            new(DestinationRecus),
            new(DestinationRapports),
            new(DestinationParametres)
        };

        Naviguer(DestinationEleves);
    }

    public IReadOnlyList<ElementNavigation> Destinations { get; }

    public string UtilisateurConnecte => _session.Libelle;
    public string RoleConnecte => _session.Role;

    public Action? SurDeconnexion { get; set; }

    [RelayCommand]
    private void Deconnecter() => SurDeconnexion?.Invoke();

    [RelayCommand]
    private void Naviguer(string destination)
    {
        foreach (var element in Destinations)
        {
            element.EstActif = element.Nom == destination;
        }

        if (destination == DestinationEleves)
        {
            VueCourante = _rechercheEleve;
            return;
        }

        if (destination == DestinationAccueil)
        {
            OuvrirAccueilCommand.Execute(null);
            return;
        }

        if (destination == DestinationInscriptions)
        {
            OuvrirInscriptionsCommand.Execute(null);
            return;
        }

        if (destination == DestinationPaiements)
        {
            OuvrirPaiementsCommand.Execute(null);
            return;
        }

        if (destination == DestinationParametres)
        {
            OuvrirParametresCommand.Execute(null);
            return;
        }

        if (destination == DestinationRecus)
        {
            OuvrirRecusCommand.Execute(null);
            return;
        }

        if (destination == DestinationRapports)
        {
            OuvrirRapportsCommand.Execute(null);
            return;
        }

        VueCourante = new PlaceholderViewModel(destination);
    }

    [RelayCommand]
    private async Task OuvrirInscriptionsAsync()
    {
        var liste = new InscriptionsListeViewModel(
            new InscriptionService(_context),
            new AnneeScolaireService(_context, _session))
        {
            SurOuvertureFiche = eleveId => OuvrirFicheCommand.Execute(eleveId)
        };

        try
        {
            await liste.ChargerAsync();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Inscriptions] Échec du chargement de la liste : {ex}");

            VueCourante = new PlaceholderViewModel(
                "Inscriptions indisponibles",
                "La liste des inscriptions n'a pas pu être chargée.");
            return;
        }

        VueCourante = liste;
    }

    [RelayCommand]
    private async Task OuvrirRecusAsync()
    {
        var recus = new RecherchesRecusViewModel(
            _paiementService,
            new RecuService(_context, _paiementService));

        try
        {
            await recus.ChargerAsync();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Recus] Échec du chargement : {ex}");

            VueCourante = new PlaceholderViewModel(
                "Reçus indisponibles",
                "La liste des reçus n'a pas pu être chargée.");
            return;
        }

        VueCourante = recus;
    }

    [RelayCommand]
    private async Task OuvrirRapportsAsync()
    {
        var rapports = new RapportsViewModel(
            new RapportService(_context, _session), _context, _session);

        try
        {
            await rapports.ChargerAsync();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Rapports] Échec du chargement : {ex.GetType().Name}");

            VueCourante = new PlaceholderViewModel(
                "Rapports indisponibles", "L'écran des rapports n'a pas pu être chargé.");
            return;
        }

        VueCourante = rapports;
    }

    [RelayCommand]
    private async Task OuvrirAccueilAsync()
    {
        var accueil = new AccueilViewModel(new TableauDeBordService(_context))
        {
            SurNavigation = Naviguer
        };

        try
        {
            await accueil.ChargerAsync();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Accueil] Échec du chargement des statistiques : {ex}");

            VueCourante = new PlaceholderViewModel(
                "Accueil indisponible",
                "Les chiffres de l'établissement n'ont pas pu être chargés.");
            return;
        }

        VueCourante = accueil;
    }

    [RelayCommand]
    private async Task OuvrirParametresAsync()
    {
        var parametres = new ParametresViewModel(_context, _session);

        try
        {
            await parametres.ChargerAsync();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Parametres] Échec du chargement : {ex}");

            VueCourante = new PlaceholderViewModel(
                "Paramètres indisponibles",
                "Les paramètres n'ont pas pu être chargés.");
            return;
        }

        VueCourante = parametres;
    }

    [RelayCommand]
    private async Task OuvrirPaiementsAsync()
    {
        var liste = new PaiementsListeViewModel(
            _paiementService,
            new AnneeScolaireService(_context, _session),
            new RecuService(_context, _paiementService));

        try
        {
            await liste.ChargerAsync();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Paiements] Échec du chargement de la liste : {ex}");

            VueCourante = new PlaceholderViewModel(
                "Paiements indisponibles",
                "La liste des paiements n'a pas pu être chargée.");
            return;
        }

        VueCourante = liste;
    }

    [RelayCommand]
    private async Task OuvrirFicheAsync(int eleveId)
    {
        var fiche = new FicheEleveViewModel(_context, _paiementService, eleveId)
        {
            SurRetour = () => Naviguer(DestinationEleves)
        };

        fiche.SurNouveauPaiement = () => OuvrirNouveauPaiementCommand.Execute(fiche);
        fiche.SurHistoriquePaiements = () => OuvrirHistoriqueCommand.Execute(fiche);
        fiche.SurVoirInscription = () => OuvrirInscriptionCommand.Execute(fiche);
        fiche.SurInscrireExistant = () => OuvrirInscriptionExistantCommand.Execute(fiche);

        try
        {
            await fiche.ChargerAsync();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[FicheEleve] Échec du chargement de l'élève {eleveId} : {ex}");

            VueCourante = new PlaceholderViewModel(
                "Fiche indisponible",
                "Le dossier de cet élève n'a pas pu être chargé.");
            return;
        }

        VueCourante = fiche;
    }

    [RelayCommand]
    private async Task OuvrirNouveauPaiementAsync(FicheEleveViewModel fiche)
    {
        var saisie = new NouveauPaiementViewModel(
            _context,
            new BaremeService(_context, _session),
            _paiementService,
            new RecuService(_context, _paiementService),
            _session,
            fiche.InscriptionId,
            fiche.NomComplet,
            fiche.Matricule)
        {
            // Recharge la fiche depuis la base : la situation financière est recalculée
            // par PaiementService, jamais reconstituée dans le formulaire.
            SurFin = () => OuvrirFicheCommand.Execute(fiche.EleveId)
        };

        try
        {
            await saisie.ChargerAsync();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[NouveauPaiement] Échec de l'ouverture du formulaire : {ex}");

            VueCourante = new PlaceholderViewModel(
                "Saisie indisponible",
                "Le formulaire de paiement n'a pas pu être ouvert.");
            return;
        }

        VueCourante = saisie;
    }

    [RelayCommand]
    private async Task OuvrirHistoriqueAsync(FicheEleveViewModel fiche)
    {
        var historique = new HistoriquePaiementsViewModel(
            _context,
            _paiementService,
            new RecuService(_context, _paiementService),
            fiche.InscriptionId,
            fiche.NomComplet,
            fiche.Matricule)
        {
            SurRetour = () => OuvrirFicheCommand.Execute(fiche.EleveId)
        };

        try
        {
            await historique.ChargerAsync();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Historique] Échec du chargement (inscription {fiche.InscriptionId}) : {ex}");

            VueCourante = new PlaceholderViewModel(
                "Historique indisponible",
                "Les paiements de cet élève n'ont pas pu être chargés.");
            return;
        }

        VueCourante = historique;
    }

    [RelayCommand]
    private async Task OuvrirInscriptionAsync(FicheEleveViewModel fiche)
    {
        var detail = new DetailInscriptionViewModel(_context, fiche.InscriptionId)
        {
            SurRetour = () => OuvrirFicheCommand.Execute(fiche.EleveId)
        };

        try
        {
            await detail.ChargerAsync();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Inscription] Échec du chargement (inscription {fiche.InscriptionId}) : {ex}");

            VueCourante = new PlaceholderViewModel(
                "Inscription indisponible",
                "Le détail de l'inscription n'a pas pu être chargé.");
            return;
        }

        VueCourante = detail;
    }

    [RelayCommand]
    private async Task OuvrirInscriptionExistantAsync(FicheEleveViewModel fiche)
    {
        var saisie = new InscrireExistantViewModel(
            new InscriptionService(_context),
            new AnneeScolaireService(_context, _session),
            fiche.EleveId,
            fiche.NomComplet,
            fiche.Matricule)
        {
            SurAnnuler = () => OuvrirFicheCommand.Execute(fiche.EleveId),
            SurInscriptionCreee = eleveId => OuvrirFicheCommand.Execute(eleveId)
        };

        try
        {
            await saisie.ChargerAsync();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[InscrireExistant] Échec de l'ouverture du formulaire : {ex}");

            VueCourante = new PlaceholderViewModel(
                "Inscription indisponible",
                "Le formulaire d'inscription n'a pas pu être ouvert.");
            return;
        }

        VueCourante = saisie;
    }

    [RelayCommand]
    private async Task OuvrirAjoutEleveAsync()
    {
        var ajout = new AjouterEleveViewModel(
            new EleveService(_context),
            new InscriptionService(_context),
            new AnneeScolaireService(_context, _session))
        {
            SurAnnuler = () => Naviguer(DestinationEleves),
            SurEleveCree = eleveId => OuvrirFicheCommand.Execute(eleveId)
        };

        try
        {
            await ajout.ChargerAsync();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[AjouterEleve] Échec de l'ouverture du formulaire : {ex}");

            VueCourante = new PlaceholderViewModel(
                "Ajout indisponible",
                "Le formulaire de création d'élève n'a pas pu être ouvert.");
            return;
        }

        VueCourante = ajout;
    }
}
