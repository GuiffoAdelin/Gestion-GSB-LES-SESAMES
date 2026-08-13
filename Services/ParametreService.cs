using System.Threading.Tasks;
using Gestion_GSB_LES_SESAMES.Data;
using Gestion_GSB_LES_SESAMES.Models;
using Microsoft.EntityFrameworkCore;

namespace Gestion_GSB_LES_SESAMES.Services;

public class ParametreService
{
    /// <summary>
    /// Nom de l'agent qui encaisse. Valeur provisoire saisie dans Paramètres.
    /// À REMPLACER lorsque l'authentification sera en place : la valeur devra alors
    /// provenir de l'utilisateur connecté (table Utilisateurs) et non de ce réglage,
    /// et le champ deviendra non modifiable dans l'écran Paramètres.
    /// </summary>
    public const string CleOperateur = "operateur.actuel";

    private readonly AppDbContext _context;
    private readonly SessionUtilisateur _session;

    public ParametreService(AppDbContext context, SessionUtilisateur session)
    {
        _context = context;
        _session = session;
    }

    public async Task<string> ObtenirAsync(string cle, string valeurParDefaut = "")
    {
        var parametre = await _context.Parametres.FirstOrDefaultAsync(p => p.Cle == cle);
        return parametre?.Valeur ?? valeurParDefaut;
    }

    public async Task DefinirAsync(string cle, string valeur)
    {
        _session.ExigerAdministrateur("modifier un paramètre de l'établissement");

        var parametre = await _context.Parametres.FirstOrDefaultAsync(p => p.Cle == cle);

        if (parametre is null)
        {
            _context.Parametres.Add(new Parametre { Cle = cle, Valeur = valeur });
        }
        else
        {
            parametre.Valeur = valeur;
        }

        await _context.SaveChangesAsync();
    }

    public Task<string> ObtenirOperateurAsync() => ObtenirAsync(CleOperateur);
}
