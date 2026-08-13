using System;
using System.Collections.Generic;

namespace Gestion_GSB_LES_SESAMES.Models;

public class Eleve
{
    public int Id { get; set; }
    public string Matricule { get; set; } = string.Empty;
    public string Nom { get; set; } = string.Empty;
    public string Prenom { get; set; } = string.Empty;
    public DateTime DateNaissance { get; set; }
    public string NomParent { get; set; } = string.Empty;
    public string TelephoneParent { get; set; } = string.Empty;

    public ICollection<Inscription> Inscriptions { get; set; } = new List<Inscription>();
}
