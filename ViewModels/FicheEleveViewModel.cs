using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gestion_GSB_LES_SESAMES.Data;
using Gestion_GSB_LES_SESAMES.Services;
using Microsoft.EntityFrameworkCore;

namespace Gestion_GSB_LES_SESAMES.ViewModels;

public partial class FicheEleveViewModel : ViewModelBase
{
    private readonly AppDbContext _context;
    private readonly PaiementService _paiementService;
    private readonly int _eleveId;

    [ObservableProperty] private string _nomComplet = string.Empty;
    [ObservableProperty] private string _matricule = string.Empty;

    [ObservableProperty] private bool _aUneInscription;
    [ObservableProperty] private bool _peutInscrire;
    [ObservableProperty] private string _niveau = string.Empty;
    [ObservableProperty] private string _classe = string.Empty;
    [ObservableProperty] private string _anneeScolaire = string.Empty;

    [ObservableProperty] private bool _aUneSituation;
    [ObservableProperty] private string _montantAttendu = string.Empty;
    [ObservableProperty] private string _montantPaye = string.Empty;
    [ObservableProperty] private string _libelleSolde = string.Empty;
    [ObservableProperty] private string _montantSolde = string.Empty;
    [ObservableProperty] private bool _soldeEstUneAvance;
    [ObservableProperty] private string _message = string.Empty;

    public FicheEleveViewModel(AppDbContext context, PaiementService paiementService, int eleveId)
    {
        _context = context;
        _paiementService = paiementService;
        _eleveId = eleveId;
    }

    public Action? SurRetour { get; set; }
    public Action? SurNouveauPaiement { get; set; }
    public Action? SurHistoriquePaiements { get; set; }
    public Action? SurVoirInscription { get; set; }
    public Action? SurInscrireExistant { get; set; }

    public int EleveId => _eleveId;
    public int InscriptionId { get; private set; }

    public async Task ChargerAsync()
    {
        var eleve = await _context.Eleves.FirstOrDefaultAsync(e => e.Id == _eleveId);
        if (eleve is null)
        {
            Message = "Cet élève est introuvable.";
            return;
        }

        NomComplet = $"{eleve.Nom} {eleve.Prenom}";
        Matricule = eleve.Matricule;

        var inscription = await _context.Inscriptions
            .Include(i => i.AnneeScolaire)
            .FirstOrDefaultAsync(i => i.EleveId == _eleveId && i.AnneeScolaire.EstActive);

        if (inscription is null)
        {
            Message = "Cet élève n'a aucune inscription sur l'année scolaire active.";
            PeutInscrire = true;
            return;
        }

        AUneInscription = true;
        InscriptionId = inscription.Id;
        Niveau = inscription.Niveau;
        Classe = inscription.Classe;
        AnneeScolaire = inscription.AnneeScolaire.Libelle;

        try
        {
            var situation = await _paiementService.ObtenirSituationFinanciereAsync(inscription.Id);

            MontantAttendu = Formater(situation.MontantAttendu);
            MontantPaye = Formater(situation.MontantPaye);
            SoldeEstUneAvance = situation.Solde < 0;
            LibelleSolde = SoldeEstUneAvance ? "Avance" : "Reste à payer";
            MontantSolde = Formater(Math.Abs(situation.Solde));
            AUneSituation = true;
        }
        catch (InvalidOperationException ex)
        {
            Message = ex.Message;
        }
    }

    [RelayCommand]
    private void Retour() => SurRetour?.Invoke();

    [RelayCommand]
    private void NouveauPaiement() => SurNouveauPaiement?.Invoke();

    [RelayCommand]
    private void HistoriquePaiements() => SurHistoriquePaiements?.Invoke();

    [RelayCommand]
    private void VoirInscription() => SurVoirInscription?.Invoke();

    [RelayCommand]
    private void InscrireExistant() => SurInscrireExistant?.Invoke();

    private static string Formater(decimal montant) => $"{montant:N0} FCFA";
}
