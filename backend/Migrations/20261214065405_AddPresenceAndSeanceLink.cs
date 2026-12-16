using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Backend.Migrations
{
    /// <inheritdoc />
    public partial class AddPresenceAndSeanceLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CreneauId",
                table: "Seances",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Presences",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    SeanceId = table.Column<int>(type: "int", nullable: false),
                    EtudiantId = table.Column<int>(type: "int", nullable: false),
                    Statut = table.Column<int>(type: "int", nullable: false),
                    HeureMarquage = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    Motif = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    MarqueParId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Presences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Presences_Seances_SeanceId",
                        column: x => x.SeanceId,
                        principalTable: "Seances",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Presences_Users_EtudiantId",
                        column: x => x.EtudiantId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Presences_Users_MarqueParId",
                        column: x => x.MarqueParId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_Seances_CreneauId",
                table: "Seances",
                column: "CreneauId");

            migrationBuilder.CreateIndex(
                name: "IX_Presences_EtudiantId",
                table: "Presences",
                column: "EtudiantId");

            migrationBuilder.CreateIndex(
                name: "IX_Presences_MarqueParId",
                table: "Presences",
                column: "MarqueParId");

            migrationBuilder.CreateIndex(
                name: "IX_Presences_SeanceId_EtudiantId",
                table: "Presences",
                columns: new[] { "SeanceId", "EtudiantId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Seances_Creneaux_CreneauId",
                table: "Seances",
                column: "CreneauId",
                principalTable: "Creneaux",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Seances_Creneaux_CreneauId",
                table: "Seances");

            migrationBuilder.DropTable(
                name: "Presences");

            migrationBuilder.DropIndex(
                name: "IX_Seances_CreneauId",
                table: "Seances");

            migrationBuilder.DropColumn(
                name: "CreneauId",
                table: "Seances");
        }
    }
}
