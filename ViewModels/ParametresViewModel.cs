using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gestion_GSB_LES_SESAMES.Data;
using Gestion_GSB_LES_SESAMES.Services;

namespace Gestion_GSB_LES_SESAMES.ViewModels;

public partial class SectionParametre : ObservableObject
{
    public SectionParametre(string nom, string description)
    {
        Nom = nom;
        Description = description;
    }

    public string Nom { get; }
    public string Description { get; }

    [ObservableProperty] private bool _estActive;
}

/// <summary>
/// Console d'administration. Chaque section est chargée à la demande ;
/// la configuration est réservée à l'administrateur.
/// </summary>
public partial class ParametresViewModel : ViewModelBase
{
    public const string SectionAnnees = "Années scolaires";
    public const string SectionTarifs = "Grilles tarifaires";
    public const string SectionEtablissement = "Établissement";
    public const string SectionUtilisateurs = "Utilisateurs et sécurité";
    public const string SectionAudit = "Journal d'audit";

    private readonly AppDbContext _context;
    private readonly SessionUtilisateur _session;

    [ObservableProperty] private object? _sectionCourante;
    [ObservableProperty] private string _message = string.Empty;
    [ObservableProperty] private bool _estEnCours;

    public ParametresViewModel(AppDbContext context, SessionUtilisateur session)
    {
        _context = context;
        _session = session;

        Sections = new List<SectionParametre>();

        if (_session.EstAdministrateur())
        {
            Sections.Add(new SectionParametre(SectionAnnees, "Créer et activer une année scolaire."));
            Sections.Add(new SectionParametre(SectionTarifs, "Configurer les tranches et leurs montants."));
            Sections.Add(new SectionParametre(SectionEtablissement, "Coordonnées utilisées sur les documents."));
            Sections.Add(new SectionParametre(SectionUtilisateurs, "Comptes, rôles et accès."));
            Sections.Add(new SectionParametre(SectionAudit, "Historique des opérations sensibles."));
        }
    }

    public List<SectionParametre> Sections { get; }

    public bool ADesSections => Sections.Count > 0;

    public string UtilisateurConnecte => _session.Libelle;
    public string RoleConnecte => _session.Role;

    public async Task ChargerAsync()
    {
        if (!ADesSections)
        {
            Message = "La configuration de l'établissement est réservée aux administrateurs. "
                    + "Votre rôle donne accès aux écrans nécessaires à votre travail.";
            return;
        }

        await OuvrirAsync(SectionAnnees);
    }

    [RelayCommand]
    private async Task OuvrirAsync(string nom)
    {
        if (EstEnCours)
        {
            return;
        }

        EstEnCours = true;
        Message = string.Empty;

        foreach (var section in Sections)
        {
            section.EstActive = section.Nom == nom;
        }

        try
        {
            SectionCourante = await ConstruireAsync(nom);
        }
        catch (AutorisationRefuseeException ex)
        {
            SectionCourante = null;
            Message = ex.Message;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Parametres] Section « {nom} » indisponible : {ex.GetType().Name}");
            SectionCourante = null;
            Message = $"La section « {nom} » n'a pas pu être chargée.";
        }

        EstEnCours = false;
    }

    private async Task<object> ConstruireAsync(string nom)
    {
        switch (nom)
        {
            case SectionTarifs:
                var tarifs = new BaremesViewModel(
                    new BaremeService(_context, _session),
                    new AnneeScolaireService(_context, _session));
                await tarifs.ChargerAsync();
                return tarifs;

            case SectionEtablissement:
                var etablissement = new EtablissementViewModel(new ParametreService(_context, _session));
                await etablissement.ChargerAsync();
                return etablissement;

            case SectionUtilisateurs:
                var utilisateurs = new UtilisateursViewModel(
                    new AuthentificationService(_context), _session);
                await utilisateurs.ChargerAsync();
                return utilisateurs;

            case SectionAudit:
                var audit = new JournalAuditViewModel(new JournalAuditService(_context));
                await audit.ChargerAsync();
                return audit;

            default:
                var annees = new AnneesScolairesViewModel(
                    new AnneeScolaireService(_context, _session), _context);
                await annees.ChargerAsync();
                return annees;
        }
    }
}
