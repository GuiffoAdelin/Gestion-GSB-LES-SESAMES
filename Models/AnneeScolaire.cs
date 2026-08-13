using System.Collections.Generic;

namespace Gestion_GSB_LES_SESAMES.Models;

public class AnneeScolaire
{
    public int Id { get; set; }
    public string Libelle { get; set; } = string.Empty;
    public bool EstActive { get; set; }

    public ICollection<Inscription> Inscriptions { get; set; } = new List<Inscription>();
    public ICollection<Bareme> Baremes { get; set; } = new List<Bareme>();
}
