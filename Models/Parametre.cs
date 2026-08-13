namespace Gestion_GSB_LES_SESAMES.Models;

/// <summary>
/// Réglage applicatif persistant, stocké en clé/valeur.
/// </summary>
public class Parametre
{
    public int Id { get; set; }
    public string Cle { get; set; } = string.Empty;
    public string Valeur { get; set; } = string.Empty;
}
