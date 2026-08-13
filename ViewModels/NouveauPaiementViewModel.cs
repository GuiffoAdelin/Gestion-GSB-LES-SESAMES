using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gestion_GSB_LES_SESAMES.Data;
using Gestion_GSB_LES_SESAMES.Models;
using Gestion_GSB_LES_SESAMES.Services;
using Microsoft.EntityFrameworkCore;

namespace Gestion_GSB_LES_SESAMES.ViewModels;

public partial class NouveauPaiementViewModel : ViewModelBase
{
    private readonly AppDbContext _context;
    private readonly BaremeService _baremeService;
    private readonly PaiementService _paiementService;
    private readonly RecuService _recuService;
    private readonly SessionUtilisateur _session;
    private readonly int _inscriptionId;

    [ObservableProperty] private Bareme? _baremeSelectionne;
    [ObservableProperty] private decimal _montant;
    [ObservableProperty] private string _modePaiement = ModesPaiementDisponibles[0];
    [ObservableProperty] private string _partieVersante = string.Empty;
    [ObservableProperty] private string _message = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PeutEnregistrer))]
    private bool _estEnCours;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PeutEnregistrer))]
    [NotifyPropertyChangedFor(nameof(LibelleAnnuler))]
    private bool _paiementEnregistre;
    [ObservableProperty] private string _niveau = string.Empty;
    [ObservableProperty] private string _classe = string.Empty;
    [ObservableProperty] private string _anneeScolaire = string.Empty;

    private static readonly string[] ModesPaiementDisponibles = { "Espèces", "Mobile Money", "Virement" };

    public NouveauPaiementViewModel(
        AppDbContext context,
        BaremeService baremeService,
        PaiementService paiementService,
        RecuService recuService,
        SessionUtilisateur session,
        int inscriptionId,
        string nomComplet,
        string matricule)
    {
        _context = context;
        _baremeService = baremeService;
        _paiementService = paiementService;
        _recuService = recuService;
        _session = session;
        _inscriptionId = inscriptionId;

        NomComplet = nomComplet;
        Matricule = matricule;
    }

    /// <summary>
    /// Agent qui encaisse : identité de l'utilisateur connecté, jamais saisie ici.
    /// </summary>
    [ObservableProperty] private string _operateur = string.Empty;

    public string NomComplet { get; }
    public string Matricule { get; }
    public IReadOnlyList<string> ModesPaiement => ModesPaiementDisponibles;
    public ObservableCollection<Bareme> Tranches { get; } = new();

    public Action? SurFin { get; set; }

    public bool PeutEnregistrer => !EstEnCours && !PaiementEnregistre;

    // Une fois le versement en base, « Annuler » serait mensonger : il n'y a plus rien à annuler.
    public string LibelleAnnuler => PaiementEnregistre ? "Fermer" : "Annuler";

    public async Task ChargerAsync()
    {
        var inscription = await _context.Inscriptions
            .Include(i => i.AnneeScolaire)
            .FirstOrDefaultAsync(i => i.Id == _inscriptionId);

        if (inscription is null)
        {
            Message = "L'inscription liée à cet élève est introuvable.";
            return;
        }

        Operateur = _session.Libelle;

        Niveau = inscription.Niveau;
        Classe = inscription.Classe;
        AnneeScolaire = inscription.AnneeScolaire.Libelle;

        var baremes = await _baremeService.ObtenirBaremeApplicableAsync(
            inscription.AnneeScolaireId, inscription.Niveau);

        foreach (var bareme in baremes)
        {
            Tranches.Add(bareme);
        }

        if (Tranches.Count == 0)
        {
            Message = $"Aucun barème n'est paramétré pour le niveau « {inscription.Niveau} » sur {inscription.AnneeScolaire.Libelle}.";
        }
    }

    [RelayCommand]
    private async Task EnregistrerAsync()
    {
        if (EstEnCours || PaiementEnregistre)
        {
            return;
        }

        if (BaremeSelectionne is null)
        {
            Message = "Sélectionnez la tranche concernée par ce versement.";
            return;
        }

        if (Montant <= 0)
        {
            Message = "Le montant versé doit être supérieur à zéro.";
            return;
        }

        EstEnCours = true;
        Message = string.Empty;

        Paiement paiement;
        try
        {
            paiement = await _paiementService.EnregistrerPaiementAsync(
                _inscriptionId,
                BaremeSelectionne.Id,
                Montant,
                ModePaiement,
                PartieVersante);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[NouveauPaiement] Échec de l'enregistrement (inscription {_inscriptionId}) : {ex}");
            Message = $"Le paiement n'a pas été enregistré : {MessageLisible(ex)}";
            EstEnCours = false;
            return;
        }

        // À partir d'ici le paiement est en base. Un échec du reçu ne doit jamais
        // laisser croire que le versement n'a pas été encaissé.
        PaiementEnregistre = true;

        try
        {
            var chemin = Path.Combine(
                Path.GetTempPath(), "gsb-sesames-recus", $"{paiement.NumeroRecu}.pdf");

            await _recuService.GenererRecuPdfAsync(paiement.Id, chemin);

            Process.Start(new ProcessStartInfo
            {
                FileName = chemin,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[NouveauPaiement] Reçu indisponible pour le paiement {paiement.Id} : {ex}");
            Message = $"Le paiement N° {paiement.NumeroRecu} a bien été enregistré, "
                    + $"mais le reçu n'a pas pu être généré ou ouvert : {MessageLisible(ex)}";
            EstEnCours = false;
            return;
        }

        EstEnCours = false;
        SurFin?.Invoke();
    }

    [RelayCommand]
    private void Annuler() => SurFin?.Invoke();

    private static string MessageLisible(Exception ex) => ex switch
    {
        InvalidOperationException or ArgumentException => ex.Message,
        DbUpdateException => "l'écriture en base de données a échoué.",
        _ => "une erreur inattendue est survenue."
    };
}
