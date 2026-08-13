using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Gestion_GSB_LES_SESAMES.Data;
using Gestion_GSB_LES_SESAMES.Models;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Gestion_GSB_LES_SESAMES.Services;

public class RecuService
{
    private const string Ministere = "MINISTÈRE DE L'ÉDUCATION DE BASE";
    private const string DelegationRegionale = "DÉLÉGATION RÉGIONALE DE L'ADAMAOUA";
    private const string DelegationDepartementale = "DÉLÉGATION DÉPARTEMENTALE DE LA VINA";
    private const string NomEcole = "GROUPE SCOLAIRE BILINGUE LES SÉSAMES";
    private const string Republique = "RÉPUBLIQUE DU CAMEROUN";
    private const string Devise = "Paix - Travail - Patrie";

    private static readonly string Bleu = "#1B3A6B";
    private static readonly string Gris = "#5B6470";
    private static readonly string Trait = "#9AA3AE";
    private static readonly string FondTitre = "#EEF3F9";

    /// <summary>
    /// Noms acceptés pour le logo officiel, cherchés dans le dossier Images
    /// copié à côté de l'exécutable. Absence tolérée : le reçu se génère sans logo.
    /// </summary>
    private static readonly string[] NomsLogo =
    {
        "logo-ecole.png", "logo-ecole.jpg", "logo-ecole.jpeg"
    };

    private static readonly string[] ExtensionsImage = { ".png", ".jpg", ".jpeg" };

    static RecuService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    private readonly AppDbContext _context;
    private readonly PaiementService _paiementService;

    public RecuService(AppDbContext context, PaiementService paiementService)
    {
        _context = context;
        _paiementService = paiementService;
    }

    /// <summary>
    /// Chemin du logo officiel, ou null s'il n'a pas encore été déposé.
    /// </summary>
    public static string? CheminLogo()
    {
        var dossier = Path.Combine(AppContext.BaseDirectory, "Images");

        if (!Directory.Exists(dossier))
        {
            return null;
        }

        var attendu = NomsLogo
            .Select(nom => Path.Combine(dossier, nom))
            .FirstOrDefault(File.Exists);

        if (attendu is not null)
        {
            return attendu;
        }

        // Repli : n'importe quelle image déposée dans Images, quel que soit son nom.
        return Directory.EnumerateFiles(dossier)
            .Where(f => ExtensionsImage.Contains(Path.GetExtension(f).ToLowerInvariant()))
            .OrderBy(f => f)
            .FirstOrDefault();
    }

    public async Task<string> GenererRecuPdfAsync(int paiementId, string cheminSortie)
    {
        var paiement = await _context.Paiements
            .Include(p => p.Bareme)
            .Include(p => p.Inscription).ThenInclude(i => i.Eleve)
            .Include(p => p.Inscription).ThenInclude(i => i.AnneeScolaire)
            .FirstOrDefaultAsync(p => p.Id == paiementId)
            ?? throw new InvalidOperationException($"Aucun paiement trouvé pour l'identifiant {paiementId}.");

        var situation = await _paiementService.ObtenirSituationFinanciereAsync(paiement.InscriptionId);

        var dossier = Path.GetDirectoryName(Path.GetFullPath(cheminSortie));
        if (!string.IsNullOrEmpty(dossier))
        {
            Directory.CreateDirectory(dossier);
        }

        Composer(paiement, situation).GeneratePdf(cheminSortie);

        return cheminSortie;
    }

    private static IDocument Composer(Paiement paiement, SituationFinanciere situation)
    {
        var eleve = paiement.Inscription.Eleve;
        var inscription = paiement.Inscription;

        // Solde figé sur ce versement : une réimpression reste fidèle à l'instant du paiement.
        var soldeApres = situation.MontantAttendu - paiement.MontantPayeApres;
        var logo = CheminLogo();

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                // Moitié d'une feuille A4 : deux reçus par page imprimée.
                page.Size(PageSizes.A5.Landscape());
                page.Margin(8, Unit.Millimetre);
                page.DefaultTextStyle(t => t.FontSize(7.5f));

                page.Content().Column(corps =>
                {
                    corps.Item().Element(c => Entete(c, inscription, logo));
                    corps.Item().PaddingTop(3).LineHorizontal(1).LineColor(Bleu);
                    corps.Item().PaddingTop(5).Element(c => Titre(c, paiement));

                    corps.Item().PaddingTop(5).Element(c => TableauEleve(c, eleve, inscription));
                    corps.Item().PaddingTop(4).Element(c => TableauPaiement(c, paiement));
                    corps.Item().PaddingTop(4).Element(c => Total(c, paiement, situation, soldeApres));
                    corps.Item().PaddingTop(4).Element(c => Signatures(c, paiement));
                });
            });
        });
    }

    private static void Entete(IContainer container, Inscription inscription, string? logo)
    {
        // Trois zones : chaîne administrative à gauche, logo au centre, timbre
        // national à droite. Dans chaque zone, le texte est centré sur sa colonne.
        container.Row(ligne =>
        {
            ligne.RelativeItem(4).Column(gauche =>
            {
                gauche.Item().AlignCenter().Text(Ministere).FontSize(6.5f).Bold();
                gauche.Item().AlignCenter().Text(DelegationRegionale).FontSize(6.5f);
                gauche.Item().AlignCenter().Text(DelegationDepartementale).FontSize(6.5f);
                gauche.Item().PaddingTop(2).AlignCenter()
                    .Text(NomEcole).FontSize(7.5f).Bold().FontColor(Bleu);
            });

            ligne.RelativeItem(2).AlignCenter().AlignMiddle().Element(centre =>
            {
                if (logo is null)
                {
                    centre.Height(46);
                    return;
                }

                // MaxHeight + FitArea : le ratio d'origine du logo est conservé.
                centre.MaxHeight(46).Image(logo).FitArea();
            });

            ligne.RelativeItem(4).Column(droite =>
            {
                droite.Item().AlignCenter().Text(Republique).FontSize(6.5f).Bold();
                droite.Item().AlignCenter().Text(Devise).FontSize(6.5f).Italic();
                droite.Item().PaddingTop(2).AlignCenter()
                    .Text($"ANNÉE SCOLAIRE : {inscription.AnneeScolaire.Libelle}")
                    .FontSize(7.5f).Bold().FontColor(Bleu);
            });
        });
    }

    private static void Titre(IContainer container, Paiement paiement)
    {
        // Bloc de référence centré sur toute la largeur du bandeau.
        container.Background(FondTitre).Border(0.6f).BorderColor(Bleu).Padding(5).Column(bloc =>
        {
            bloc.Item().AlignCenter()
                .Text("REÇU DE PAIEMENT").FontSize(12).Bold().FontColor(Bleu).LetterSpacing(0.08f);

            bloc.Item().PaddingTop(1).AlignCenter()
                .Text($"N° {paiement.NumeroRecu}").FontSize(10).Bold();

            bloc.Item().PaddingTop(1).AlignCenter()
                .Text($"Date : {paiement.DatePaiement.ToLocalTime():dd/MM/yyyy à HH:mm}")
                .FontSize(7).FontColor(Gris);
        });
    }

    private static void TableauEleve(IContainer container, Eleve eleve, Inscription inscription)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(colonnes =>
            {
                colonnes.ConstantColumn(70);
                colonnes.RelativeColumn();
                colonnes.ConstantColumn(70);
                colonnes.RelativeColumn();
            });

            Cellule(table, "Nom et prénom", true);
            Cellule(table, $"{eleve.Nom} {eleve.Prenom}", false, gras: true);
            Cellule(table, "Matricule", true);
            Cellule(table, eleve.Matricule, false, gras: true);

            Cellule(table, "Classe", true);
            Cellule(table, inscription.Classe, false);
            Cellule(table, "Niveau", true);
            Cellule(table, inscription.Niveau, false);

            // L'année scolaire figure déjà dans l'en-tête : la case est rendue
            // à la date de naissance, sans ajouter de ligne au tableau.
            Cellule(table, "Né(e) le", true);
            Cellule(table, eleve.DateNaissance.ToLocalTime().ToString("dd/MM/yyyy"), false);
            Cellule(table, "Statut", true);
            Cellule(table, inscription.Statut, false);
        });
    }

    private static void Cellule(TableDescriptor table, string texte, bool estLibelle, bool gras = false)
    {
        var cellule = table.Cell()
            .Border(0.4f).BorderColor(Trait)
            .Background(estLibelle ? FondTitre : "#FFFFFF")
            .PaddingVertical(2.5f).PaddingHorizontal(4)
            .Text(texte).FontSize(7.5f);

        if (estLibelle)
        {
            cellule.FontColor(Gris);
        }

        if (gras)
        {
            cellule.Bold();
        }
    }

    private static void TableauPaiement(IContainer container, Paiement paiement)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(colonnes =>
            {
                colonnes.RelativeColumn(4);
                colonnes.ConstantColumn(85);
                colonnes.ConstantColumn(85);
                colonnes.ConstantColumn(85);
            });

            table.Header(entete =>
            {
                entete.Cell().Element(EnteteCellule).Text("Désignation / Tranche");
                entete.Cell().Element(EnteteCellule).AlignRight().Text("Montant attendu");
                entete.Cell().Element(EnteteCellule).AlignRight().Text("Montant versé");
                entete.Cell().Element(EnteteCellule).AlignRight().Text("Mode de paiement");
            });

            table.Cell().Element(CorpsCellule)
                .Text($"{paiement.Bareme.Regime} : tranche {paiement.Bareme.NumeroTranche}").FontSize(7.5f);
            table.Cell().Element(CorpsCellule).AlignRight()
                .Text(Montant(paiement.Bareme.MontantAttendu)).FontSize(7.5f);
            table.Cell().Element(CorpsCellule).AlignRight()
                .Text(Montant(paiement.MontantVerse)).FontSize(8.5f).Bold().FontColor(Bleu);
            table.Cell().Element(CorpsCellule).AlignRight()
                .Text(paiement.ModePaiement).FontSize(7.5f);
        });
    }

    private static void Total(
        IContainer container, Paiement paiement, SituationFinanciere situation, decimal soldeApres)
    {
        container.Row(ligne =>
        {
            ligne.RelativeItem(5).Border(0.4f).BorderColor(Trait).Padding(4).Column(gauche =>
            {
                gauche.Item().Text("SITUATION DE L'INSCRIPTION").FontSize(6.5f).Bold().FontColor(Gris);
                gauche.Item().PaddingTop(2).Row(l =>
                {
                    l.RelativeItem().Text("Payé avant ce versement").FontSize(7);
                    l.ConstantItem(70).AlignRight().Text(Montant(paiement.MontantPayeAvant)).FontSize(7);
                });
                gauche.Item().Row(l =>
                {
                    l.RelativeItem().Text("Attendu sur l'année").FontSize(7);
                    l.ConstantItem(70).AlignRight().Text(Montant(situation.MontantAttendu)).FontSize(7);
                });
                gauche.Item().Row(l =>
                {
                    l.RelativeItem().Text(soldeApres >= 0 ? "Reste à payer" : "Avance").FontSize(7).Bold();
                    l.ConstantItem(70).AlignRight()
                        .Text(Montant(Math.Abs(soldeApres))).FontSize(7).Bold();
                });
            });

            ligne.ConstantItem(6);

            ligne.RelativeItem(4).Border(1).BorderColor(Bleu).Background(FondTitre).Padding(5)
                .Column(droite =>
                {
                    droite.Item().Text("TOTAL PAYÉ").FontSize(7).Bold().FontColor(Gris);
                    droite.Item().PaddingTop(1)
                        .Text(Montant(paiement.MontantPayeApres)).FontSize(13).Bold().FontColor(Bleu);
                    droite.Item().PaddingTop(1)
                        .Text("cumul après ce versement").FontSize(6).FontColor(Gris);
                });
        });
    }

    private static void Signatures(IContainer container, Paiement paiement)
    {
        container.Row(ligne =>
        {
            ligne.RelativeItem().Border(0.4f).BorderColor(Trait).Padding(4).Column(colonne =>
            {
                colonne.Item().Text("Partie versante").FontSize(6.5f).FontColor(Gris);
                colonne.Item().Text(paiement.PartieVersante).FontSize(8).Bold();
                colonne.Item().PaddingTop(12).Text("Signature").FontSize(6).FontColor(Gris);
            });

            ligne.ConstantItem(6);

            ligne.RelativeItem().Border(0.4f).BorderColor(Trait).Padding(4).Column(colonne =>
            {
                colonne.Item().Text("Opérateur").FontSize(6.5f).FontColor(Gris);
                colonne.Item().Text(paiement.EnregistrePar).FontSize(8).Bold();
                colonne.Item().PaddingTop(12).Text("Signature et cachet de l'établissement")
                    .FontSize(6).FontColor(Gris);
            });
        });
    }

    private static IContainer EnteteCellule(IContainer container) =>
        container.Border(0.4f).BorderColor(Trait).Background(FondTitre)
            .PaddingVertical(2.5f).PaddingHorizontal(4)
            .DefaultTextStyle(t => t.FontSize(6.5f).Bold().FontColor(Bleu));

    private static IContainer CorpsCellule(IContainer container) =>
        container.Border(0.4f).BorderColor(Trait).PaddingVertical(3).PaddingHorizontal(4);

    private static string Montant(decimal valeur) => $"{valeur:N0} FCFA";
}
