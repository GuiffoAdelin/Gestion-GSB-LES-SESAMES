using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gestion_GSB_LES_SESAMES.Migrations
{
    /// <inheritdoc />
    public partial class AjoutUtilisateurSurPaiement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "EnregistreParUtilisateurId",
                table: "Paiements",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Paiements_EnregistreParUtilisateurId",
                table: "Paiements",
                column: "EnregistreParUtilisateurId");

            migrationBuilder.AddForeignKey(
                name: "FK_Paiements_Utilisateurs_EnregistreParUtilisateurId",
                table: "Paiements",
                column: "EnregistreParUtilisateurId",
                principalTable: "Utilisateurs",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Paiements_Utilisateurs_EnregistreParUtilisateurId",
                table: "Paiements");

            migrationBuilder.DropIndex(
                name: "IX_Paiements_EnregistreParUtilisateurId",
                table: "Paiements");

            migrationBuilder.DropColumn(
                name: "EnregistreParUtilisateurId",
                table: "Paiements");
        }
    }
}
