using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Gestion_GSB_LES_SESAMES.Models;
using Microsoft.EntityFrameworkCore;

namespace Gestion_GSB_LES_SESAMES.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<AnneeScolaire> AnneesScolaires { get; set; }
    public DbSet<Eleve> Eleves { get; set; }
    public DbSet<Inscription> Inscriptions { get; set; }
    public DbSet<Bareme> Baremes { get; set; }
    public DbSet<Paiement> Paiements { get; set; }
    public DbSet<Utilisateur> Utilisateurs { get; set; }
    public DbSet<JournalAudit> JournauxAudit { get; set; }
    public DbSet<Parametre> Parametres { get; set; }

    /// <summary>
    /// Un compte utilisateur ne se supprime jamais : il se désactive. Sans ce garde-fou,
    /// EF Core vide EnregistreParUtilisateurId sur les paiements suivis avant de supprimer
    /// le compte, ce qui contourne le ON DELETE RESTRICT de PostgreSQL et efface
    /// la traçabilité des encaissements.
    /// </summary>
    private void BloquerSuppressionUtilisateur()
    {
        var supprimes = ChangeTracker.Entries<Utilisateur>()
            .Where(e => e.State == EntityState.Deleted)
            .Select(e => e.Entity.Identifiant)
            .ToList();

        if (supprimes.Count > 0)
        {
            throw new InvalidOperationException(
                "La suppression d'un compte utilisateur est interdite : elle ferait disparaître " +
                "la traçabilité des paiements enregistrés. Désactivez le compte à la place. " +
                $"Compte(s) concerné(s) : {string.Join(", ", supprimes)}.");
        }
    }

    public override int SaveChanges()
    {
        BloquerSuppressionUtilisateur();
        return base.SaveChanges();
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        BloquerSuppressionUtilisateur();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        BloquerSuppressionUtilisateur();
        return base.SaveChangesAsync(cancellationToken);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        BloquerSuppressionUtilisateur();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AnneeScolaire>(entity =>
        {
            entity.HasIndex(a => a.Libelle).IsUnique();
        });

        modelBuilder.Entity<Utilisateur>(entity =>
        {
            entity.HasIndex(u => u.Identifiant).IsUnique();
        });

        modelBuilder.Entity<Parametre>(entity =>
        {
            entity.HasIndex(p => p.Cle).IsUnique();
        });

        modelBuilder.Entity<Eleve>(entity =>
        {
            entity.HasIndex(e => e.Matricule).IsUnique();
        });

        modelBuilder.Entity<Inscription>(entity =>
        {
            entity.HasIndex(i => new { i.EleveId, i.AnneeScolaireId }).IsUnique();

            entity.HasOne(i => i.Eleve)
                .WithMany(e => e.Inscriptions)
                .HasForeignKey(i => i.EleveId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(i => i.AnneeScolaire)
                .WithMany(a => a.Inscriptions)
                .HasForeignKey(i => i.AnneeScolaireId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Bareme>(entity =>
        {
            entity.Property(b => b.MontantAttendu).HasPrecision(12, 2);

            entity.HasIndex(b => new { b.AnneeScolaireId, b.Niveau, b.Regime });

            // Un seul tarif actif par année, niveau, régime et tranche.
            entity.HasIndex(b => new { b.AnneeScolaireId, b.Niveau, b.Regime, b.NumeroTranche })
                .HasFilter("\"EstActif\"")
                .IsUnique();

            entity.HasOne(b => b.AnneeScolaire)
                .WithMany(a => a.Baremes)
                .HasForeignKey(b => b.AnneeScolaireId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Paiement>(entity =>
        {
            entity.Property(p => p.MontantVerse).HasPrecision(12, 2);
            entity.Property(p => p.MontantPayeAvant).HasPrecision(12, 2);
            entity.Property(p => p.MontantPayeApres).HasPrecision(12, 2);

            entity.HasIndex(p => p.NumeroRecu).IsUnique();
            entity.HasIndex(p => p.DatePaiement);

            entity.HasOne(p => p.Inscription)
                .WithMany(i => i.Paiements)
                .HasForeignKey(p => p.InscriptionId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(p => p.Bareme)
                .WithMany(b => b.Paiements)
                .HasForeignKey(p => p.BaremeId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(p => p.EnregistreParUtilisateur)
                .WithMany()
                .HasForeignKey(p => p.EnregistreParUtilisateurId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<JournalAudit>(entity =>
        {
            entity.HasOne(j => j.Utilisateur)
                .WithMany(u => u.JournauxAudit)
                .HasForeignKey(j => j.UtilisateurId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
