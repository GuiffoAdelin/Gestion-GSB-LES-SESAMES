using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gestion_GSB_LES_SESAMES.Data;
using Microsoft.EntityFrameworkCore;

namespace Gestion_GSB_LES_SESAMES.ViewModels;

public partial class DetailInscriptionViewModel : ViewModelBase
{
    private readonly AppDbContext _context;
    private readonly int _inscriptionId;

    [ObservableProperty] private string _nomComplet = string.Empty;
    [ObservableProperty] private string _matricule = string.Empty;
    [ObservableProperty] private string _niveau = string.Empty;
    [ObservableProperty] private string _classe = string.Empty;
    [ObservableProperty] private string _statut = string.Empty;
    [ObservableProperty] private string _anneeScolaire = string.Empty;
    [ObservableProperty] private bool _anneeActive;
    [ObservableProperty] private bool _aUneInscription;
    [ObservableProperty] private string _message = string.Empty;

    public DetailInscriptionViewModel(AppDbContext context, int inscriptionId)
    {
        _context = context;
        _inscriptionId = inscriptionId;
    }

    public Action? SurRetour { get; set; }

    public async Task ChargerAsync()
    {
        var inscription = await _context.Inscriptions
            .Include(i => i.Eleve)
            .Include(i => i.AnneeScolaire)
            .FirstOrDefaultAsync(i => i.Id == _inscriptionId);

        if (inscription is null)
        {
            Message = "Cette inscription est introuvable.";
            return;
        }

        NomComplet = $"{inscription.Eleve.Nom} {inscription.Eleve.Prenom}";
        Matricule = inscription.Eleve.Matricule;
        Niveau = inscription.Niveau;
        Classe = inscription.Classe;
        Statut = inscription.Statut;
        AnneeScolaire = inscription.AnneeScolaire.Libelle;
        AnneeActive = inscription.AnneeScolaire.EstActive;
        AUneInscription = true;
    }

    [RelayCommand]
    private void Retour() => SurRetour?.Invoke();
}
