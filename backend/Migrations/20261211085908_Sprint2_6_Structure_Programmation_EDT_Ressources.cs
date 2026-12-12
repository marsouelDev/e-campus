using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Backend.Migrations
{
    /// <inheritdoc />
    public partial class Sprint2_6_Structure_Programmation_EDT_Ressources : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Statut",
                table: "TeacherProfiles",
                type: "varchar(30)",
                maxLength: 30,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "AnneeAcademiqueId",
                table: "Classes",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FiliereId",
                table: "Classes",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "NiveauId",
                table: "Classes",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Filieres",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Code = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Intitule = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    IsActive = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Filieres", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Indisponibilites",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    EnseignantId = table.Column<int>(type: "int", nullable: false),
                    DateDebut = table.Column<DateOnly>(type: "date", nullable: false),
                    DateFin = table.Column<DateOnly>(type: "date", nullable: false),
                    Motif = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Statut = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreeLe = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Indisponibilites", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Indisponibilites_TeacherProfiles_EnseignantId",
                        column: x => x.EnseignantId,
                        principalTable: "TeacherProfiles",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Inscriptions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    EtudiantId = table.Column<int>(type: "int", nullable: false),
                    ClasseId = table.Column<int>(type: "int", nullable: false),
                    AnneeAcademiqueId = table.Column<int>(type: "int", nullable: false),
                    DateInscription = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Inscriptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Inscriptions_AnneesAcademiques_AnneeAcademiqueId",
                        column: x => x.AnneeAcademiqueId,
                        principalTable: "AnneesAcademiques",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Inscriptions_Classes_ClasseId",
                        column: x => x.ClasseId,
                        principalTable: "Classes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Inscriptions_StudentProfiles_EtudiantId",
                        column: x => x.EtudiantId,
                        principalTable: "StudentProfiles",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Salles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Code = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Capacite = table.Column<int>(type: "int", nullable: false),
                    Type = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Localisation = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    IsActive = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Salles", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "UnitesEnseignement",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Code = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Intitule = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreditsECTS = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnitesEnseignement", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Niveaux",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Code = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Intitule = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    FiliereId = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Niveaux", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Niveaux_Filieres_FiliereId",
                        column: x => x.FiliereId,
                        principalTable: "Filieres",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Matieres",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Code = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Intitule = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    UniteEnseignementId = table.Column<int>(type: "int", nullable: true),
                    VolumeHoraireCM = table.Column<int>(type: "int", nullable: false),
                    VolumeHoraireTD = table.Column<int>(type: "int", nullable: false),
                    VolumeHoraireTP = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Matieres", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Matieres_UnitesEnseignement_UniteEnseignementId",
                        column: x => x.UniteEnseignementId,
                        principalTable: "UnitesEnseignement",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Enseignements",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    MatiereId = table.Column<int>(type: "int", nullable: false),
                    ClasseId = table.Column<int>(type: "int", nullable: false),
                    AnneeAcademiqueId = table.Column<int>(type: "int", nullable: false),
                    PeriodeId = table.Column<int>(type: "int", nullable: true),
                    VolumeHoraireCM = table.Column<int>(type: "int", nullable: false),
                    VolumeHoraireTD = table.Column<int>(type: "int", nullable: false),
                    VolumeHoraireTP = table.Column<int>(type: "int", nullable: false),
                    EnseignantResponsableId = table.Column<int>(type: "int", nullable: true),
                    IsActive = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    CreeLe = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Enseignements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Enseignements_AnneesAcademiques_AnneeAcademiqueId",
                        column: x => x.AnneeAcademiqueId,
                        principalTable: "AnneesAcademiques",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Enseignements_Classes_ClasseId",
                        column: x => x.ClasseId,
                        principalTable: "Classes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Enseignements_Matieres_MatiereId",
                        column: x => x.MatiereId,
                        principalTable: "Matieres",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Enseignements_Periodes_PeriodeId",
                        column: x => x.PeriodeId,
                        principalTable: "Periodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Enseignements_TeacherProfiles_EnseignantResponsableId",
                        column: x => x.EnseignantResponsableId,
                        principalTable: "TeacherProfiles",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.SetNull);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Affectations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    EnseignementId = table.Column<int>(type: "int", nullable: false),
                    EnseignantId = table.Column<int>(type: "int", nullable: false),
                    Role = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DateDebut = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    DateFin = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    IsActive = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Affectations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Affectations_Enseignements_EnseignementId",
                        column: x => x.EnseignementId,
                        principalTable: "Enseignements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Affectations_TeacherProfiles_EnseignantId",
                        column: x => x.EnseignantId,
                        principalTable: "TeacherProfiles",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Creneaux",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    EnseignementId = table.Column<int>(type: "int", nullable: false),
                    ClasseId = table.Column<int>(type: "int", nullable: false),
                    Jour = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    HeureDebut = table.Column<TimeOnly>(type: "time(6)", nullable: false),
                    HeureFin = table.Column<TimeOnly>(type: "time(6)", nullable: false),
                    SalleId = table.Column<int>(type: "int", nullable: true),
                    Statut = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreeLe = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Creneaux", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Creneaux_Classes_ClasseId",
                        column: x => x.ClasseId,
                        principalTable: "Classes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Creneaux_Enseignements_EnseignementId",
                        column: x => x.EnseignementId,
                        principalTable: "Enseignements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Creneaux_Salles_SalleId",
                        column: x => x.SalleId,
                        principalTable: "Salles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "RessourcesPedagogiques",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    EnseignementId = table.Column<int>(type: "int", nullable: false),
                    Titre = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Description = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Type = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Chapitre = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    FichierNom = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    FichierChemin = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    FichierTaille = table.Column<long>(type: "bigint", nullable: true),
                    LienExterne = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AuteurId = table.Column<int>(type: "int", nullable: false),
                    DatePublication = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Visible = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RessourcesPedagogiques", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RessourcesPedagogiques_Enseignements_EnseignementId",
                        column: x => x.EnseignementId,
                        principalTable: "Enseignements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RessourcesPedagogiques_Users_AuteurId",
                        column: x => x.AuteurId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Ajustements",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    CreneauId = table.Column<int>(type: "int", nullable: false),
                    Type = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AncienJour = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AncienneHeureDebut = table.Column<TimeOnly>(type: "time(6)", nullable: true),
                    AncienneHeureFin = table.Column<TimeOnly>(type: "time(6)", nullable: true),
                    AncienneSalleId = table.Column<int>(type: "int", nullable: true),
                    AncienEnseignantId = table.Column<int>(type: "int", nullable: true),
                    NouveauJour = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    NouvelleHeureDebut = table.Column<TimeOnly>(type: "time(6)", nullable: true),
                    NouvelleHeureFin = table.Column<TimeOnly>(type: "time(6)", nullable: true),
                    NouvelleSalleId = table.Column<int>(type: "int", nullable: true),
                    NouvelEnseignantId = table.Column<int>(type: "int", nullable: true),
                    Motif = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AuteurId = table.Column<int>(type: "int", nullable: true),
                    Date = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Ajustements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Ajustements_Creneaux_CreneauId",
                        column: x => x.CreneauId,
                        principalTable: "Creneaux",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Ajustements_Salles_AncienneSalleId",
                        column: x => x.AncienneSalleId,
                        principalTable: "Salles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Ajustements_Salles_NouvelleSalleId",
                        column: x => x.NouvelleSalleId,
                        principalTable: "Salles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Ajustements_TeacherProfiles_AncienEnseignantId",
                        column: x => x.AncienEnseignantId,
                        principalTable: "TeacherProfiles",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Ajustements_TeacherProfiles_NouvelEnseignantId",
                        column: x => x.NouvelEnseignantId,
                        principalTable: "TeacherProfiles",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Ajustements_Users_AuteurId",
                        column: x => x.AuteurId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_Classes_AnneeAcademiqueId",
                table: "Classes",
                column: "AnneeAcademiqueId");

            migrationBuilder.CreateIndex(
                name: "IX_Classes_FiliereId",
                table: "Classes",
                column: "FiliereId");

            migrationBuilder.CreateIndex(
                name: "IX_Classes_NiveauId",
                table: "Classes",
                column: "NiveauId");

            migrationBuilder.CreateIndex(
                name: "IX_Affectations_EnseignantId",
                table: "Affectations",
                column: "EnseignantId");

            migrationBuilder.CreateIndex(
                name: "IX_Affectations_EnseignementId_EnseignantId_IsActive",
                table: "Affectations",
                columns: new[] { "EnseignementId", "EnseignantId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_Ajustements_AncienEnseignantId",
                table: "Ajustements",
                column: "AncienEnseignantId");

            migrationBuilder.CreateIndex(
                name: "IX_Ajustements_AncienneSalleId",
                table: "Ajustements",
                column: "AncienneSalleId");

            migrationBuilder.CreateIndex(
                name: "IX_Ajustements_AuteurId",
                table: "Ajustements",
                column: "AuteurId");

            migrationBuilder.CreateIndex(
                name: "IX_Ajustements_CreneauId",
                table: "Ajustements",
                column: "CreneauId");

            migrationBuilder.CreateIndex(
                name: "IX_Ajustements_NouvelEnseignantId",
                table: "Ajustements",
                column: "NouvelEnseignantId");

            migrationBuilder.CreateIndex(
                name: "IX_Ajustements_NouvelleSalleId",
                table: "Ajustements",
                column: "NouvelleSalleId");

            migrationBuilder.CreateIndex(
                name: "IX_Creneaux_ClasseId_Jour",
                table: "Creneaux",
                columns: new[] { "ClasseId", "Jour" });

            migrationBuilder.CreateIndex(
                name: "IX_Creneaux_EnseignementId",
                table: "Creneaux",
                column: "EnseignementId");

            migrationBuilder.CreateIndex(
                name: "IX_Creneaux_SalleId_Jour",
                table: "Creneaux",
                columns: new[] { "SalleId", "Jour" });

            migrationBuilder.CreateIndex(
                name: "IX_Enseignements_AnneeAcademiqueId",
                table: "Enseignements",
                column: "AnneeAcademiqueId");

            migrationBuilder.CreateIndex(
                name: "IX_Enseignements_ClasseId",
                table: "Enseignements",
                column: "ClasseId");

            migrationBuilder.CreateIndex(
                name: "IX_Enseignements_EnseignantResponsableId",
                table: "Enseignements",
                column: "EnseignantResponsableId");

            migrationBuilder.CreateIndex(
                name: "IX_Enseignements_MatiereId_ClasseId_AnneeAcademiqueId_PeriodeId",
                table: "Enseignements",
                columns: new[] { "MatiereId", "ClasseId", "AnneeAcademiqueId", "PeriodeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Enseignements_PeriodeId",
                table: "Enseignements",
                column: "PeriodeId");

            migrationBuilder.CreateIndex(
                name: "IX_Filieres_Code",
                table: "Filieres",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Indisponibilites_EnseignantId",
                table: "Indisponibilites",
                column: "EnseignantId");

            migrationBuilder.CreateIndex(
                name: "IX_Inscriptions_AnneeAcademiqueId",
                table: "Inscriptions",
                column: "AnneeAcademiqueId");

            migrationBuilder.CreateIndex(
                name: "IX_Inscriptions_ClasseId",
                table: "Inscriptions",
                column: "ClasseId");

            migrationBuilder.CreateIndex(
                name: "IX_Inscriptions_EtudiantId_AnneeAcademiqueId",
                table: "Inscriptions",
                columns: new[] { "EtudiantId", "AnneeAcademiqueId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Matieres_Code",
                table: "Matieres",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Matieres_UniteEnseignementId",
                table: "Matieres",
                column: "UniteEnseignementId");

            migrationBuilder.CreateIndex(
                name: "IX_Niveaux_FiliereId_Code",
                table: "Niveaux",
                columns: new[] { "FiliereId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RessourcesPedagogiques_AuteurId",
                table: "RessourcesPedagogiques",
                column: "AuteurId");

            migrationBuilder.CreateIndex(
                name: "IX_RessourcesPedagogiques_EnseignementId",
                table: "RessourcesPedagogiques",
                column: "EnseignementId");

            migrationBuilder.CreateIndex(
                name: "IX_Salles_Code",
                table: "Salles",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UnitesEnseignement_Code",
                table: "UnitesEnseignement",
                column: "Code",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Classes_AnneesAcademiques_AnneeAcademiqueId",
                table: "Classes",
                column: "AnneeAcademiqueId",
                principalTable: "AnneesAcademiques",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Classes_Filieres_FiliereId",
                table: "Classes",
                column: "FiliereId",
                principalTable: "Filieres",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Classes_Niveaux_NiveauId",
                table: "Classes",
                column: "NiveauId",
                principalTable: "Niveaux",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Classes_AnneesAcademiques_AnneeAcademiqueId",
                table: "Classes");

            migrationBuilder.DropForeignKey(
                name: "FK_Classes_Filieres_FiliereId",
                table: "Classes");

            migrationBuilder.DropForeignKey(
                name: "FK_Classes_Niveaux_NiveauId",
                table: "Classes");

            migrationBuilder.DropTable(
                name: "Affectations");

            migrationBuilder.DropTable(
                name: "Ajustements");

            migrationBuilder.DropTable(
                name: "Indisponibilites");

            migrationBuilder.DropTable(
                name: "Inscriptions");

            migrationBuilder.DropTable(
                name: "Niveaux");

            migrationBuilder.DropTable(
                name: "RessourcesPedagogiques");

            migrationBuilder.DropTable(
                name: "Creneaux");

            migrationBuilder.DropTable(
                name: "Filieres");

            migrationBuilder.DropTable(
                name: "Enseignements");

            migrationBuilder.DropTable(
                name: "Salles");

            migrationBuilder.DropTable(
                name: "Matieres");

            migrationBuilder.DropTable(
                name: "UnitesEnseignement");

            migrationBuilder.DropIndex(
                name: "IX_Classes_AnneeAcademiqueId",
                table: "Classes");

            migrationBuilder.DropIndex(
                name: "IX_Classes_FiliereId",
                table: "Classes");

            migrationBuilder.DropIndex(
                name: "IX_Classes_NiveauId",
                table: "Classes");

            migrationBuilder.DropColumn(
                name: "Statut",
                table: "TeacherProfiles");

            migrationBuilder.DropColumn(
                name: "AnneeAcademiqueId",
                table: "Classes");

            migrationBuilder.DropColumn(
                name: "FiliereId",
                table: "Classes");

            migrationBuilder.DropColumn(
                name: "NiveauId",
                table: "Classes");
        }
    }
}
