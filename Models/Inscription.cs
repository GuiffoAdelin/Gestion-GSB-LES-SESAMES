using System.Collections.Generic;

namespace Gestion_GSB_LES_SESAMES.Models;

public class Inscription
{
    public int Id { get; set; }
    public int EleveId { get; set; }
    public int AnneeScolaireId { get; set; }
    public string Niveau { get; set; } = string.Empty;
    public string Classe { get; set; } = string.Empty;
    public string Statut { get; set; } = string.Empty;

    public Eleve Eleve { get; set; } = null!;
    public AnneeScolaire AnneeScolaire { get; set; } = null!;
    public ICollection<Paiement> Paiements { get; set; } = new List<Paiement>();
}
