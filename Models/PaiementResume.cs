using System;

namespace Gestion_GSB_LES_SESAMES.Models;

public record PaiementResume(
    int PaiementId,
    DateTime DatePaiement,
    string NumeroRecu,
    string NomEleve,
    string Matricule,
    string Regime,
    int Tranche,
    decimal Montant,
    string Mode)
{
    public string Date => DatePaiement.ToLocalTime().ToString("dd/MM/yyyy à HH:mm");

    public string MontantFormate => $"{Montant:N0} FCFA";

    public string Designation => $"{Regime} · Tranche {Tranche}";
}
