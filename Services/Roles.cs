using System;

namespace Gestion_GSB_LES_SESAMES.Services;

/// <summary>
/// Rôles applicatifs. Trois valeurs stables : une table dédiée n'est pas justifiée.
/// </summary>
public static class Roles
{
    public const string Administrateur = "Administrateur";
    public const string Caissier = "Caissier";
    public const string Consultation = "Consultation";

    public static readonly string[] Tous = { Administrateur, Caissier, Consultation };

    public static bool EstConnu(string role) => Array.IndexOf(Tous, role) >= 0;
}

/// <summary>
/// Levée lorsqu'une opération est refusée au rôle de l'utilisateur connecté.
/// Les services l'utilisent pour que la règle tienne même si l'interface est contournée.
/// </summary>
public class AutorisationRefuseeException : Exception
{
    public AutorisationRefuseeException(string message) : base(message)
    {
    }
}

public static class AutorisationsExtensions
{
    public static bool EstAdministrateur(this SessionUtilisateur session)
        => session.EstConnecte && session.Role == Roles.Administrateur;

    public static bool EstCaissier(this SessionUtilisateur session)
        => session.EstConnecte && session.Role == Roles.Caissier;

    public static bool EstConsultation(this SessionUtilisateur session)
        => session.EstConnecte && session.Role == Roles.Consultation;

    /// <summary>Administrateur ou caissier : les deux rôles autorisés à encaisser.</summary>
    public static bool PeutEncaisser(this SessionUtilisateur session)
        => session.EstAdministrateur() || session.EstCaissier();

    public static void ExigerAdministrateur(this SessionUtilisateur session, string operation)
    {
        if (!session.EstAdministrateur())
        {
            throw new AutorisationRefuseeException(
                $"Opération réservée aux administrateurs : {operation}.");
        }
    }

    public static void ExigerEncaissement(this SessionUtilisateur session)
    {
        if (!session.PeutEncaisser())
        {
            throw new AutorisationRefuseeException(
                "Votre rôle ne permet pas d'enregistrer un paiement.");
        }
    }
}
