using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using ClosedXML.Excel;
using Gestion_GSB_LES_SESAMES.Data;
using Microsoft.EntityFrameworkCore;

namespace Gestion_GSB_LES_SESAMES.Services;

/// <summary>
/// Export financier vers un classeur XLSX. Strictement en lecture seule sur les
/// données métier : aucune écriture hormis la trace d'audit de l'export lui-même.
/// </summary>
public class RapportService
{
    public const string VersionApplication = "1.0";

    private readonly AppDbContext _context;
    private readonly SessionUtilisateur _session;

    public RapportService(AppDbContext context, SessionUtilisateur session)
    {
        _context = context;
        _session = session;
    }

    private sealed record LigneInscription(
        int InscriptionId, string Matricule, string Nom, string Prenom,
        string Niveau, string Classe, string Statut);

    private sealed record LignePaiement(
        DateTime Date, string NumeroRecu, string Matricule, string Nom, string Prenom,
        string Classe, string Niveau, string Regime, int Tranche,
        decimal Montant, string Mode, string Agent, int InscriptionId);

    public async Task<string> ExporterAsync(int anneeScolaireId, string dossierSortie)
    {
        _session.ExigerAdministrateur("générer un export financier");

        var annee = await _context.AnneesScolaires
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == anneeScolaireId)
            ?? throw new InvalidOperationException("Année scolaire introuvable.");

        // Toutes les lectures sont AsNoTracking : rien ne peut être modifié par erreur.
        var inscriptions = await _context.Inscriptions.AsNoTracking()
            .Where(i => i.AnneeScolaireId == anneeScolaireId)
            .Select(i => new LigneInscription(
                i.Id, i.Eleve.Matricule, i.Eleve.Nom, i.Eleve.Prenom,
                i.Niveau, i.Classe, i.Statut))
            .ToListAsync();

        var paiements = await _context.Paiements.AsNoTracking()
            .Where(p => p.Inscription.AnneeScolaireId == anneeScolaireId)
            .OrderByDescending(p => p.DatePaiement).ThenByDescending(p => p.Id)
            .Select(p => new LignePaiement(
                p.DatePaiement, p.NumeroRecu,
                p.Inscription.Eleve.Matricule, p.Inscription.Eleve.Nom, p.Inscription.Eleve.Prenom,
                p.Inscription.Classe, p.Inscription.Niveau,
                p.Bareme.Regime, p.Bareme.NumeroTranche,
                p.MontantVerse, p.ModePaiement, p.EnregistrePar, p.InscriptionId))
            .ToListAsync();

        var baremes = await _context.Baremes.AsNoTracking()
            .Where(b => b.AnneeScolaireId == anneeScolaireId && b.EstActif)
            .OrderBy(b => b.Niveau).ThenBy(b => b.Regime).ThenBy(b => b.NumeroTranche)
            .ToListAsync();

        // Les tranches viennent des barèmes réellement configurés, jamais d'une liste figée.
        var tranches = baremes.Select(b => b.NumeroTranche).Distinct().OrderBy(t => t).ToList();

        var attenduParNiveau = baremes
            .GroupBy(b => b.Niveau)
            .ToDictionary(g => g.Key, g => g.Sum(b => b.MontantAttendu));

        var totalEleves = await _context.Eleves.AsNoTracking().CountAsync();
        var etablissement = await ObtenirAsync("etablissement.nom", "Groupe Scolaire Bilingue Les Sésames");

        var chemin = Path.Combine(dossierSortie, ConstruireNomFichier(annee.Libelle));
        Directory.CreateDirectory(dossierSortie);

        using (var classeur = new XLWorkbook())
        {
            EcrireSynthese(classeur, etablissement, annee.Libelle, inscriptions, paiements,
                attenduParNiveau, totalEleves);
            EcrireParClasse(classeur, inscriptions, paiements, attenduParNiveau, tranches);
            EcrireFeuillesClasses(classeur, inscriptions, paiements, attenduParNiveau, tranches);
            EcrireDetailPaiements(classeur, paiements, annee.Libelle);
            EcrireSituationTranches(classeur, inscriptions, paiements, baremes, tranches);
            EcrireMetadonnees(classeur, etablissement, annee.Libelle);

            classeur.SaveAs(chemin);
        }

        await new JournalAuditService(_context).ConsignerAsync(
            _session.UtilisateurId!.Value,
            JournalAuditService.ExportExcel,
            "Rapport financier",
            $"Année {annee.Libelle} : {inscriptions.Count} inscription(s), {paiements.Count} paiement(s)");

        return chemin;
    }

    private Task<string> ObtenirAsync(string cle, string defaut)
        => new ParametreService(_context, _session).ObtenirAsync(cle, defaut);

    private static string ConstruireNomFichier(string libelleAnnee)
    {
        var annee = Regex.Replace(libelleAnnee, @"[^A-Za-z0-9\-]", "_");
        return $"GSB_Les_Sesames_Rapport_Financier_{annee}_{DateTime.Now:yyyyMMdd}.xlsx";
    }

    private static decimal AttenduPour(LigneInscription i, IReadOnlyDictionary<string, decimal> attendus)
        => attendus.TryGetValue(i.Niveau, out var m) ? m : 0m;

    private static double Taux(decimal encaisse, decimal attendu)
        => attendu <= 0 ? 0d : (double)(encaisse / attendu);

    private static void EnTete(IXLWorksheet f, int ligne, params string[] titres)
    {
        for (var c = 0; c < titres.Length; c++)
        {
            var cellule = f.Cell(ligne, c + 1);
            cellule.Value = titres[c];
            cellule.Style.Font.Bold = true;
            cellule.Style.Fill.BackgroundColor = XLColor.FromHtml("#EEF3F9");
            cellule.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
        }
    }

    private static void Titre(IXLWorksheet f, string texte)
    {
        var cellule = f.Cell(1, 1);
        cellule.Value = texte;
        cellule.Style.Font.Bold = true;
        cellule.Style.Font.FontSize = 13;
        cellule.Style.Font.FontColor = XLColor.FromHtml("#1B3A6B");
    }

    private const string FormatMontant = "#,##0 \"FCFA\"";
    private const string FormatTaux = "0.0%";

    private static void EcrireSynthese(
        XLWorkbook classeur, string etablissement, string annee,
        List<LigneInscription> inscriptions, List<LignePaiement> paiements,
        Dictionary<string, decimal> attendus, int totalEleves)
    {
        var f = classeur.Worksheets.Add("Synthèse");
        Titre(f, "Synthèse financière");

        var attendu = inscriptions.Sum(i => AttenduPour(i, attendus));
        var encaisse = paiements.Sum(p => p.Montant);

        var infos = new (string, XLCellValue)[]
        {
            ("Établissement", etablissement),
            ("Année scolaire", annee),
            ("Date de génération", DateTime.Now),
            ("Généré par", "")
        };

        var l = 3;
        foreach (var (libelle, valeur) in infos)
        {
            f.Cell(l, 1).Value = libelle;
            f.Cell(l, 1).Style.Font.Bold = true;
            f.Cell(l, 2).Value = valeur;
            if (libelle == "Date de génération")
            {
                f.Cell(l, 2).Style.DateFormat.Format = "dd/mm/yyyy hh:mm";
            }
            l++;
        }

        l++;
        f.Cell(l, 1).Value = "Indicateur";
        f.Cell(l, 2).Value = "Valeur";
        EnTete(f, l, "Indicateur", "Valeur");
        l++;

        void Ligne(string libelle, XLCellValue valeur, string? format = null)
        {
            f.Cell(l, 1).Value = libelle;
            f.Cell(l, 2).Value = valeur;
            if (format is not null) f.Cell(l, 2).Style.NumberFormat.Format = format;
            l++;
        }

        Ligne("Élèves enregistrés (toutes années)", totalEleves);
        Ligne("Élèves inscrits sur l'année", inscriptions.Select(i => i.Matricule).Distinct().Count());
        Ligne("Inscriptions", inscriptions.Count);
        Ligne("Paiements", paiements.Count);
        Ligne("Total attendu", attendu, FormatMontant);
        Ligne("Total encaissé", encaisse, FormatMontant);
        Ligne("Reste à payer", Math.Max(attendu - encaisse, 0m), FormatMontant);
        Ligne("Taux de recouvrement", Taux(encaisse, attendu), FormatTaux);

        f.Columns(1, 2).AdjustToContents();
    }

    private static void EcrireParClasse(
        XLWorkbook classeur, List<LigneInscription> inscriptions, List<LignePaiement> paiements,
        Dictionary<string, decimal> attendus, List<int> tranches)
    {
        var f = classeur.Worksheets.Add("Par classe");
        Titre(f, "Situation financière par classe");

        var colonnes = new List<string> { "Classe", "Nombre d'élèves", "Montant attendu" };
        colonnes.AddRange(tranches.Select(t => $"Tranche {t}"));
        colonnes.AddRange(new[] { "Total encaissé", "Reste à payer", "Taux de recouvrement" });

        const int enTete = 3;
        EnTete(f, enTete, colonnes.ToArray());

        var l = enTete + 1;
        var classes = inscriptions.Select(i => i.Classe).Distinct().OrderBy(c => c).ToList();

        foreach (var classe in classes)
        {
            var deLaClasse = inscriptions.Where(i => i.Classe == classe).ToList();
            var ids = deLaClasse.Select(i => i.InscriptionId).ToHashSet();
            var versements = paiements.Where(p => ids.Contains(p.InscriptionId)).ToList();

            var attendu = deLaClasse.Sum(i => AttenduPour(i, attendus));
            var encaisse = versements.Sum(p => p.Montant);

            var c = 1;
            f.Cell(l, c++).Value = classe;
            f.Cell(l, c++).Value = deLaClasse.Count;
            Montant(f, l, c++, attendu);

            foreach (var t in tranches)
            {
                Montant(f, l, c++, versements.Where(p => p.Tranche == t).Sum(p => p.Montant));
            }

            Montant(f, l, c++, encaisse);
            Montant(f, l, c++, Math.Max(attendu - encaisse, 0m));
            f.Cell(l, c).Value = Taux(encaisse, attendu);
            f.Cell(l, c).Style.NumberFormat.Format = FormatTaux;
            l++;
        }

        if (classes.Count > 0)
        {
            var total = attendus.Count == 0 ? 0m : inscriptions.Sum(i => AttenduPour(i, attendus));
            var encaisseTotal = paiements.Sum(p => p.Montant);

            var c = 1;
            f.Cell(l, 1).Value = "TOTAL GÉNÉRAL";
            f.Row(l).Style.Font.Bold = true;
            f.Row(l).Style.Fill.BackgroundColor = XLColor.FromHtml("#F5F5F5");
            c++;
            f.Cell(l, c++).Value = inscriptions.Count;
            Montant(f, l, c++, total);
            foreach (var t in tranches)
            {
                Montant(f, l, c++, paiements.Where(p => p.Tranche == t).Sum(p => p.Montant));
            }
            Montant(f, l, c++, encaisseTotal);
            Montant(f, l, c++, Math.Max(total - encaisseTotal, 0m));
            f.Cell(l, c).Value = Taux(encaisseTotal, total);
            f.Cell(l, c).Style.NumberFormat.Format = FormatTaux;

            f.Range(enTete, 1, l - 1, colonnes.Count).SetAutoFilter();
        }

        f.SheetView.FreezeRows(enTete);
        f.Columns(1, colonnes.Count).AdjustToContents();
    }

    private static void EcrireFeuillesClasses(
        XLWorkbook classeur, List<LigneInscription> inscriptions, List<LignePaiement> paiements,
        Dictionary<string, decimal> attendus, List<int> tranches)
    {
        foreach (var classe in inscriptions.Select(i => i.Classe).Distinct().OrderBy(c => c))
        {
            var f = classeur.Worksheets.Add(NomFeuilleValide(classe, classeur));
            Titre(f, $"Classe {classe}");

            var colonnes = new List<string> { "Matricule", "Nom", "Prénom", "Régime", "Montant attendu" };
            colonnes.AddRange(tranches.Select(t => $"Tranche {t}"));
            colonnes.AddRange(new[] { "Total payé", "Reste à payer", "Taux de paiement" });

            const int enTete = 3;
            EnTete(f, enTete, colonnes.ToArray());

            var l = enTete + 1;
            foreach (var i in inscriptions.Where(x => x.Classe == classe).OrderBy(x => x.Nom).ThenBy(x => x.Prenom))
            {
                var versements = paiements.Where(p => p.InscriptionId == i.InscriptionId).ToList();
                var attendu = AttenduPour(i, attendus);
                var paye = versements.Sum(p => p.Montant);

                var c = 1;
                f.Cell(l, c++).Value = i.Matricule;
                f.Cell(l, c++).Value = i.Nom;
                f.Cell(l, c++).Value = i.Prenom;
                f.Cell(l, c++).Value = versements.Select(p => p.Regime).Distinct().FirstOrDefault() ?? i.Statut;
                Montant(f, l, c++, attendu);

                foreach (var t in tranches)
                {
                    Montant(f, l, c++, versements.Where(p => p.Tranche == t).Sum(p => p.Montant));
                }

                Montant(f, l, c++, paye);
                Montant(f, l, c++, Math.Max(attendu - paye, 0m));
                f.Cell(l, c).Value = Taux(paye, attendu);
                f.Cell(l, c).Style.NumberFormat.Format = FormatTaux;
                l++;
            }

            var deLaClasse = inscriptions.Where(x => x.Classe == classe).ToList();
            var ids = deLaClasse.Select(x => x.InscriptionId).ToHashSet();
            var tousVersements = paiements.Where(p => ids.Contains(p.InscriptionId)).ToList();
            var attenduClasse = deLaClasse.Sum(x => AttenduPour(x, attendus));
            var payeClasse = tousVersements.Sum(p => p.Montant);

            f.Cell(l, 1).Value = "TOTAL";
            f.Row(l).Style.Font.Bold = true;
            f.Row(l).Style.Fill.BackgroundColor = XLColor.FromHtml("#F5F5F5");
            var col = 5;
            Montant(f, l, col++, attenduClasse);
            foreach (var t in tranches)
            {
                Montant(f, l, col++, tousVersements.Where(p => p.Tranche == t).Sum(p => p.Montant));
            }
            Montant(f, l, col++, payeClasse);
            Montant(f, l, col++, Math.Max(attenduClasse - payeClasse, 0m));
            f.Cell(l, col).Value = Taux(payeClasse, attenduClasse);
            f.Cell(l, col).Style.NumberFormat.Format = FormatTaux;

            f.Range(enTete, 1, Math.Max(l - 1, enTete), colonnes.Count).SetAutoFilter();
            f.SheetView.FreezeRows(enTete);
            f.Columns(1, colonnes.Count).AdjustToContents();
        }
    }

    private static void EcrireDetailPaiements(XLWorkbook classeur, List<LignePaiement> paiements, string annee)
    {
        var f = classeur.Worksheets.Add("Détail paiements");
        Titre(f, "Détail des paiements");

        var colonnes = new[]
        {
            "Date", "Numéro de reçu", "Matricule", "Nom", "Prénom", "Classe", "Niveau",
            "Régime", "Tranche", "Montant", "Mode de paiement", "Agent ayant enregistré", "Année scolaire"
        };

        const int enTete = 3;
        EnTete(f, enTete, colonnes);

        var l = enTete + 1;
        foreach (var p in paiements)
        {
            f.Cell(l, 1).Value = p.Date.ToLocalTime();
            f.Cell(l, 1).Style.DateFormat.Format = "dd/mm/yyyy hh:mm";
            f.Cell(l, 2).Value = p.NumeroRecu;
            f.Cell(l, 3).Value = p.Matricule;
            f.Cell(l, 4).Value = p.Nom;
            f.Cell(l, 5).Value = p.Prenom;
            f.Cell(l, 6).Value = p.Classe;
            f.Cell(l, 7).Value = p.Niveau;
            f.Cell(l, 8).Value = p.Regime;
            f.Cell(l, 9).Value = p.Tranche;
            Montant(f, l, 10, p.Montant);
            f.Cell(l, 11).Value = p.Mode;
            f.Cell(l, 12).Value = string.IsNullOrWhiteSpace(p.Agent) ? "Non renseigné" : p.Agent;
            f.Cell(l, 13).Value = annee;
            l++;
        }

        if (paiements.Count > 0)
        {
            f.Cell(l, 9).Value = "TOTAL";
            Montant(f, l, 10, paiements.Sum(p => p.Montant));
            f.Row(l).Style.Font.Bold = true;
            f.Range(enTete, 1, l - 1, colonnes.Length).SetAutoFilter();
        }

        f.SheetView.FreezeRows(enTete);
        f.Columns(1, colonnes.Length).AdjustToContents();
    }

    private static void EcrireSituationTranches(
        XLWorkbook classeur, List<LigneInscription> inscriptions, List<LignePaiement> paiements,
        List<Models.Bareme> baremes, List<int> tranches)
    {
        var f = classeur.Worksheets.Add("Situation tranches");
        Titre(f, "Situation par tranche");

        var colonnes = new[]
        {
            "Niveau", "Régime", "Tranche", "Montant attendu par élève",
            "Élèves concernés", "Montant attendu total", "Montant encaissé",
            "Nombre de paiements", "Reste", "Taux de recouvrement"
        };

        const int enTete = 3;
        EnTete(f, enTete, colonnes);

        var l = enTete + 1;
        foreach (var b in baremes)
        {
            var eleves = inscriptions.Count(i => i.Niveau == b.Niveau);
            var ids = inscriptions.Where(i => i.Niveau == b.Niveau).Select(i => i.InscriptionId).ToHashSet();
            var versements = paiements
                .Where(p => p.Tranche == b.NumeroTranche && p.Regime == b.Regime && ids.Contains(p.InscriptionId))
                .ToList();

            var attenduTotal = b.MontantAttendu * eleves;
            var encaisse = versements.Sum(p => p.Montant);

            f.Cell(l, 1).Value = b.Niveau;
            f.Cell(l, 2).Value = b.Regime;
            f.Cell(l, 3).Value = b.NumeroTranche;
            Montant(f, l, 4, b.MontantAttendu);
            f.Cell(l, 5).Value = eleves;
            Montant(f, l, 6, attenduTotal);
            Montant(f, l, 7, encaisse);
            f.Cell(l, 8).Value = versements.Count;
            Montant(f, l, 9, Math.Max(attenduTotal - encaisse, 0m));
            f.Cell(l, 10).Value = Taux(encaisse, attenduTotal);
            f.Cell(l, 10).Style.NumberFormat.Format = FormatTaux;
            l++;
        }

        if (baremes.Count > 0)
        {
            f.Range(enTete, 1, l - 1, colonnes.Length).SetAutoFilter();
        }

        f.SheetView.FreezeRows(enTete);
        f.Columns(1, colonnes.Length).AdjustToContents();
    }

    private void EcrireMetadonnees(XLWorkbook classeur, string etablissement, string annee)
    {
        var f = classeur.Worksheets.Add("Métadonnées");
        Titre(f, "Origine du document");

        var lignes = new (string, XLCellValue)[]
        {
            ("Établissement", etablissement),
            ("Année scolaire exportée", annee),
            ("Date de génération", DateTime.Now),
            ("Utilisateur", _session.Libelle),
            ("Identifiant du compte", _session.Identifiant),
            ("Rôle", _session.Role),
            ("Version de l'application", VersionApplication),
            ("Portée", "Ce classeur ne contient que les données de l'année scolaire indiquée.")
        };

        var l = 3;
        foreach (var (libelle, valeur) in lignes)
        {
            f.Cell(l, 1).Value = libelle;
            f.Cell(l, 1).Style.Font.Bold = true;
            f.Cell(l, 2).Value = valeur;
            if (libelle == "Date de génération")
            {
                f.Cell(l, 2).Style.DateFormat.Format = "dd/mm/yyyy hh:mm";
            }
            l++;
        }

        f.Columns(1, 2).AdjustToContents();
    }

    private static void Montant(IXLWorksheet f, int ligne, int colonne, decimal valeur)
    {
        var cellule = f.Cell(ligne, colonne);
        cellule.Value = valeur;
        cellule.Style.NumberFormat.Format = FormatMontant;
    }

    /// <summary>Excel limite les noms d'onglet à 31 caractères et interdit certains signes.</summary>
    private static string NomFeuilleValide(string souhaite, XLWorkbook classeur)
    {
        var nom = Regex.Replace(souhaite, @"[\\/*?\[\]:]", " ").Trim();
        if (nom.Length == 0) nom = "Classe";
        if (nom.Length > 28) nom = nom[..28];

        var candidat = nom;
        var suffixe = 2;
        while (classeur.Worksheets.Any(w => string.Equals(w.Name, candidat, StringComparison.OrdinalIgnoreCase)))
        {
            candidat = $"{nom} {suffixe++}";
        }

        return candidat;
    }
}
