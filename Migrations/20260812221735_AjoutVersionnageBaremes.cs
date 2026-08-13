using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gestion_GSB_LES_SESAMES.Migrations
{
    /// <inheritdoc />
    public partial class AjoutVersionnageBaremes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "DateCreation",
                table: "Baremes",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<bool>(
                name: "EstActif",
                table: "Baremes",
                type: "boolean",
                nullable: false,
                // Valeur par defaut portee a true : les baremes deja en base doivent
                // rester actifs, sinon le montant attendu des inscriptions tomberait a zero.
                defaultValue: true);

            migrationBuilder.CreateIndex(
                name: "IX_Baremes_AnneeScolaireId_Niveau_Regime_NumeroTranche",
                table: "Baremes",
                columns: new[] { "AnneeScolaireId", "Niveau", "Regime", "NumeroTranche" },
                unique: true,
                filter: "\"EstActif\"");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Baremes_AnneeScolaireId_Niveau_Regime_NumeroTranche",
                table: "Baremes");

            migrationBuilder.DropColumn(
                name: "DateCreation",
                table: "Baremes");

            migrationBuilder.DropColumn(
                name: "EstActif",
                table: "Baremes");
        }
    }
}
