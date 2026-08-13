using System;
using System.Collections.Generic;

namespace Gestion_GSB_LES_SESAMES.Models;

public class Utilisateur
{
    public int Id { get; set; }
    public string Nom { get; set; } = string.Empty;
    public string Prenom { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Telephone { get; set; } = string.Empty;
    public string Identifiant { get; set; } = string.Empty;
    public string MotDePasseHash { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;

    /// <summary>Un compte désactivé ne peut plus se connecter mais reste référencé par l'historique.</summary>
    public bool EstActif { get; set; } = true;

    public DateTime DateCreation { get; set; }
    public DateTime? DerniereConnexion { get; set; }

    public ICollection<JournalAudit> JournauxAudit { get; set; } = new List<JournalAudit>();
}
