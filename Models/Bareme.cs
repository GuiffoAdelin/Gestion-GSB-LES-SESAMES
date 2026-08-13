using System;
using System.Collections.Generic;

namespace Gestion_GSB_LES_SESAMES.Models;

public class Bareme
{
    public int Id { get; set; }
    public int AnneeScolaireId { get; set; }
    public string Niveau { get; set; } = string.Empty;
    public string Regime { get; set; } = string.Empty;
    public int NumeroTranche { get; set; }
    public decimal MontantAttendu { get; set; }

    /// <summary>
    /// Seules les lignes actives servent aux nouveaux calculs. Une ligne remplacée
    /// reste en base, inactive, pour que les paiements déjà encaissés conservent
    /// le tarif qui leur a été appliqué.
    /// </summary>
    public bool EstActif { get; set; } = true;

    public DateTime DateCreation { get; set; }

    public AnneeScolaire AnneeScolaire { get; set; } = null!;
    public ICollection<Paiement> Paiements { get; set; } = new List<Paiement>();
}
