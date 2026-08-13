using System;

namespace Gestion_GSB_LES_SESAMES.Models;

public class Paiement
{
    public int Id { get; set; }
    public int InscriptionId { get; set; }
    public int BaremeId { get; set; }
    public string NumeroRecu { get; set; } = string.Empty;
    public decimal MontantVerse { get; set; }
    public decimal MontantPayeAvant { get; set; }
    public decimal MontantPayeApres { get; set; }
    public DateTime DatePaiement { get; set; }
    public string ModePaiement { get; set; } = string.Empty;
    public string PartieVersante { get; set; } = string.Empty;
    /// <summary>Copie historique du nom de l'opérateur, figée à l'encaissement.</summary>
    public string EnregistrePar { get; set; } = string.Empty;

    /// <summary>
    /// Auteur vérifiable du versement. Nullable : les paiements antérieurs à
    /// l'authentification n'ont aucun utilisateur rattaché.
    /// </summary>
    public int? EnregistreParUtilisateurId { get; set; }
    public Utilisateur? EnregistreParUtilisateur { get; set; }

    public Inscription Inscription { get; set; } = null!;
    public Bareme Bareme { get; set; } = null!;
}
