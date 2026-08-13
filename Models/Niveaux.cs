using System.Collections.Generic;

namespace Gestion_GSB_LES_SESAMES.Models;

public static class Niveaux
{
    public const string Prematernelle = "Prematernelle";
    public const string Maternelle = "Maternelle";
    public const string Primaire = "Primaire";

    public static readonly string[] Tous = { Prematernelle, Maternelle, Primaire };

    public static readonly IReadOnlyDictionary<string, string> Codes = new Dictionary<string, string>
    {
        [Prematernelle] = "PM",
        [Maternelle] = "MA",
        [Primaire] = "PR"
    };
}
