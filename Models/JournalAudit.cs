using System;

namespace Gestion_GSB_LES_SESAMES.Models;

public class JournalAudit
{
    public int Id { get; set; }
    public int UtilisateurId { get; set; }
    public string Action { get; set; } = string.Empty;
    public DateTime DateAction { get; set; }
    public string EntiteConcernee { get; set; } = string.Empty;
    public string Motif { get; set; } = string.Empty;

    public Utilisateur Utilisateur { get; set; } = null!;
}
