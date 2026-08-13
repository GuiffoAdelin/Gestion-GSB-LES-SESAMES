namespace Gestion_GSB_LES_SESAMES.Models;

public record InscriptionResume(
    int EleveId,
    int InscriptionId,
    string Nom,
    string Prenom,
    string Matricule,
    string Niveau,
    string Classe,
    string Statut)
{
    public string NomComplet => $"{Nom} {Prenom}";

    public string Details => $"{Matricule}   ·   {Niveau}   ·   {Classe}";
}
