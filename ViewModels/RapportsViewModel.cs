using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gestion_GSB_LES_SESAMES.Data;
using Gestion_GSB_LES_SESAMES.Services;
using Microsoft.EntityFrameworkCore;

namespace Gestion_GSB_LES_SESAMES.ViewModels;

public record OptionAnnee(int Id, string Libelle)
{
    public override string ToString() => Libelle;
}

public partial class RapportsViewModel : ViewModelBase
{
    public const string RapportComplet = "Export complet Excel";

    private readonly RapportService _rapportService;
    private readonly AppDbContext _context;
    private readonly SessionUtilisateur _session;

    [ObservableProperty] private OptionAnnee? _anneeSelectionnee;
    [ObservableProperty] private string _typeRapport = RapportComplet;
    [ObservableProperty] private string _message = string.Empty;
    [ObservableProperty] private string _cheminFichier = string.Empty;
    [ObservableProperty] private bool _estEnCours;

    public RapportsViewModel(RapportService rapportService, AppDbContext context, SessionUtilisateur session)
    {
        _rapportService = rapportService;
        _context = context;
        _session = session;
    }

    public ObservableCollection<OptionAnnee> Annees { get; } = new();

    /// <summary>
    /// Les rapports thématiques sont des vues du même classeur : chaque feuille
    /// correspond à un type. La structure reste ouverte à des exports séparés.
    /// </summary>
    public IReadOnlyList<string> TypesRapport { get; } = new[]
    {
        RapportComplet,
        "Synthèse générale",
        "Situation par classe",
        "Situation par élève",
        "Détail des paiements",
        "Situation des tranches"
    };

    public bool PeutExporter => _session.EstAdministrateur();

    public bool AUnFichier => !string.IsNullOrEmpty(CheminFichier);

    public async Task ChargerAsync()
    {
        Annees.Clear();

        var annees = await _context.AnneesScolaires.AsNoTracking()
            .OrderByDescending(a => a.EstActive).ThenByDescending(a => a.Libelle)
            .Select(a => new OptionAnnee(a.Id, a.Libelle))
            .ToListAsync();

        foreach (var a in annees)
        {
            Annees.Add(a);
        }

        AnneeSelectionnee = Annees.FirstOrDefault();

        if (!PeutExporter)
        {
            Message = "La génération des exports financiers est réservée aux administrateurs.";
        }
    }

    [RelayCommand]
    private async Task GenererAsync()
    {
        if (EstEnCours)
        {
            return;
        }

        if (AnneeSelectionnee is null)
        {
            Message = "Sélectionnez l'année scolaire à exporter.";
            return;
        }

        EstEnCours = true;
        Message = string.Empty;
        CheminFichier = string.Empty;

        try
        {
            var dossier = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "GSB-Rapports");

            CheminFichier = await _rapportService.ExporterAsync(AnneeSelectionnee.Id, dossier);
            Message = $"Classeur généré pour l'année {AnneeSelectionnee.Libelle}.";
            OnPropertyChanged(nameof(AUnFichier));
        }
        catch (AutorisationRefuseeException ex)
        {
            Message = ex.Message;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Rapports] Export impossible : {ex}");
            Message = "Le classeur n'a pas pu être généré.";
        }

        EstEnCours = false;
    }

    [RelayCommand]
    private void OuvrirFichier()
    {
        if (!AUnFichier)
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo { FileName = CheminFichier, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Rapports] Ouverture impossible : {ex.GetType().Name}");
            Message = "Le fichier a été généré mais n'a pas pu être ouvert automatiquement.";
        }
    }
}
