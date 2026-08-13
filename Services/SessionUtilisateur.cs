using Gestion_GSB_LES_SESAMES.Models;

namespace Gestion_GSB_LES_SESAMES.Services;

/// <summary>
/// Identité de l'utilisateur connecté, sans le mot de passe ni son empreinte.
/// </summary>
public record UtilisateurCourant(int Id, string Identifiant, string Libelle, string Role);

/// <summary>
/// Utilisateur connecté pour la durée d'exécution. Rien n'est écrit sur disque :
/// fermer l'application termine la session.
/// </summary>
public class SessionUtilisateur
{
    public UtilisateurCourant? UtilisateurCourant { get; private set; }

    public bool EstConnecte => UtilisateurCourant is not null;

    public int? UtilisateurId => UtilisateurCourant?.Id;

    public string Identifiant => UtilisateurCourant?.Identifiant ?? string.Empty;

    public string Libelle => UtilisateurCourant?.Libelle ?? string.Empty;

    public string Role => UtilisateurCourant?.Role ?? string.Empty;

    public void Connexion(Utilisateur utilisateur)
    {
        var libelle = $"{utilisateur.Nom} {utilisateur.Prenom}".Trim();

        UtilisateurCourant = new UtilisateurCourant(
            utilisateur.Id,
            utilisateur.Identifiant,
            string.IsNullOrEmpty(libelle) ? utilisateur.Identifiant : libelle,
            utilisateur.Role);
    }

    public void Deconnexion() => UtilisateurCourant = null;
}
