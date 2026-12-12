using Backend.Models;
using Microsoft.EntityFrameworkCore;

namespace Backend.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    // DbSets existants
    public DbSet<User> Users => Set<User>();
    public DbSet<StudentProfile> StudentProfiles => Set<StudentProfile>();
    public DbSet<TeacherProfile> TeacherProfiles => Set<TeacherProfile>();
    public DbSet<AcademicManagerProfile> ManagerProfiles => Set<AcademicManagerProfile>();
    public DbSet<ParentProfile> ParentProfiles => Set<ParentProfile>();
    public DbSet<ParentStudent> ParentStudents => Set<ParentStudent>();

    // NOUVEAU DbSet pour les classes
    public DbSet<Classe> Classes => Set<Classe>();

    // DbSets pour e-Babillard Publications
    public DbSet<Publication> Publications => Set<Publication>();
    public DbSet<Ciblage> Ciblages => Set<Ciblage>();
    public DbSet<PieceJointe> PiecesJointes => Set<PieceJointe>();

    // DbSets pour e-TextBook
    public DbSet<Seance> Seances => Set<Seance>();
    public DbSet<Commentaire> Commentaires => Set<Commentaire>();

    // --- Module e-Académie ---
    public DbSet<AnneeAcademique> AnneesAcademiques => Set<AnneeAcademique>();
    public DbSet<Periode> Periodes => Set<Periode>();
    public DbSet<Journal> Journals => Set<Journal>();

    // --- e-Académie Sprint 2 : structure pédagogique ---
    public DbSet<Filiere> Filieres => Set<Filiere>();
    public DbSet<Niveau> Niveaux => Set<Niveau>();
    public DbSet<UniteEnseignement> UnitesEnseignement => Set<UniteEnseignement>();
    public DbSet<Matiere> Matieres => Set<Matiere>();
    public DbSet<Salle> Salles => Set<Salle>();
    public DbSet<Inscription> Inscriptions => Set<Inscription>();

    // --- e-Académie Sprint 3 : programmation et affectations ---
    public DbSet<Enseignement> Enseignements => Set<Enseignement>();
    public DbSet<Affectation> Affectations => Set<Affectation>();

    // --- e-Académie Sprint 4 : emplois du temps ---
    public DbSet<Creneau> Creneaux => Set<Creneau>();
    public DbSet<Indisponibilite> Indisponibilites => Set<Indisponibilite>();
    public DbSet<Ajustement> Ajustements => Set<Ajustement>();

    // --- e-Académie Sprint 5 : ressources pédagogiques ---
    public DbSet<RessourcePedagogique> RessourcesPedagogiques => Set<RessourcePedagogique>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>(e =>
        {
            e.HasIndex(u => u.Email).IsUnique();

            e.HasOne(u => u.StudentProfile).WithOne(p => p.User)
                .HasForeignKey<StudentProfile>(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(u => u.TeacherProfile).WithOne(p => p.User)
                .HasForeignKey<TeacherProfile>(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(u => u.ManagerProfile).WithOne(p => p.User)
                .HasForeignKey<AcademicManagerProfile>(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(u => u.ParentProfile).WithOne(p => p.User)
                .HasForeignKey<ParentProfile>(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<StudentProfile>().HasIndex(s => s.Matricule).IsUnique();
        b.Entity<TeacherProfile>().HasIndex(t => t.Matricule).IsUnique();

        b.Entity<ParentStudent>(e =>
        {
            e.HasKey(x => new { x.ParentUserId, x.StudentUserId });
            e.HasOne(x => x.Parent).WithMany(p => p.Children)
                .HasForeignKey(x => x.ParentUserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Student).WithMany(s => s.Parents)
                .HasForeignKey(x => x.StudentUserId).OnDelete(DeleteBehavior.Cascade);
        });

        // ✅ NOUVEAU : Configuration de la table Classe
        b.Entity<Classe>(e =>
        {
            e.HasIndex(c => c.Code).IsUnique();
            e.HasMany(c => c.Etudiants).WithOne(s => s.Classe)
                .HasForeignKey(s => s.ClasseId).OnDelete(DeleteBehavior.SetNull);
        });

        // Configurations pour e-Babillard Publications
        b.Entity<Publication>(e =>
        {
            e.HasIndex(p => new { p.Statut, p.DatePublication });
            e.HasOne(p => p.Auteur).WithMany().HasForeignKey(p => p.AuteurId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Ciblage>(e =>
        {
            e.HasIndex(c => new { c.Type, c.CibleId });
            e.HasIndex(c => new { c.PublicationId, c.Type, c.CibleId }).IsUnique();
        });

        b.Entity<PieceJointe>(e =>
        {
            e.HasIndex(pj => pj.PublicationId);
        });

        // Configurations pour e-TextBook
        b.Entity<Seance>(e =>
        {
            e.HasIndex(s => new { s.ClasseId, s.Date });
            e.HasIndex(s => new { s.EnseignantId, s.Date });

            e.HasOne(s => s.Classe).WithMany()
                .HasForeignKey(s => s.ClasseId).OnDelete(DeleteBehavior.Restrict);

            e.HasOne(s => s.Enseignant).WithMany()
                .HasForeignKey(s => s.EnseignantId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Commentaire>(e =>
        {
            e.HasIndex(c => c.SeanceId);

            e.HasOne(c => c.Seance).WithMany(s => s.Commentaires)
                .HasForeignKey(c => c.SeanceId).OnDelete(DeleteBehavior.Cascade);

            e.HasOne(c => c.Auteur).WithMany()
                .HasForeignKey(c => c.AuteurId).OnDelete(DeleteBehavior.Restrict);
        });

        // --- Module e-Académie ---
        b.Entity<AnneeAcademique>(e =>
        {
            e.HasIndex(a => a.Libelle).IsUnique();
            e.HasMany(a => a.Periodes).WithOne(p => p.AnneeAcademique)
                .HasForeignKey(p => p.AnneeAcademiqueId).OnDelete(DeleteBehavior.Cascade);
        });

        // --- e-Académie Sprint 2 : structure pédagogique ---
        b.Entity<Filiere>(e =>
        {
            e.HasIndex(f => f.Code).IsUnique();
        });

        b.Entity<Niveau>(e =>
        {
            e.HasIndex(n => new { n.FiliereId, n.Code }).IsUnique();
            e.HasOne(n => n.Filiere).WithMany(f => f.Niveaux)
                .HasForeignKey(n => n.FiliereId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<UniteEnseignement>(e =>
        {
            e.HasIndex(u => u.Code).IsUnique();
        });

        b.Entity<Matiere>(e =>
        {
            e.HasIndex(m => m.Code).IsUnique();
            e.HasOne(m => m.UniteEnseignement).WithMany(u => u.Matieres)
                .HasForeignKey(m => m.UniteEnseignementId).OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<Salle>(e =>
        {
            e.HasIndex(s => s.Code).IsUnique();
        });

        b.Entity<Inscription>(e =>
        {
            // RG-11 : une seule classe par étudiant et par année académique
            e.HasIndex(i => new { i.EtudiantId, i.AnneeAcademiqueId }).IsUnique();
            e.HasOne(i => i.Etudiant).WithMany()
                .HasForeignKey(i => i.EtudiantId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(i => i.Classe).WithMany(c => c.Inscriptions)
                .HasForeignKey(i => i.ClasseId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(i => i.AnneeAcademique).WithMany()
                .HasForeignKey(i => i.AnneeAcademiqueId).OnDelete(DeleteBehavior.Cascade);
        });

        // Rattachements de la classe (SP-02, colonnes nullables = additif)
        b.Entity<Classe>(e =>
        {
            e.HasOne(c => c.FiliereRef).WithMany(f => f.Classes)
                .HasForeignKey(c => c.FiliereId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(c => c.NiveauRef).WithMany()
                .HasForeignKey(c => c.NiveauId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(c => c.AnneeAcademique).WithMany()
                .HasForeignKey(c => c.AnneeAcademiqueId).OnDelete(DeleteBehavior.SetNull);
        });

        // --- e-Académie Sprint 3 : programmation et affectations ---
        b.Entity<Enseignement>(e =>
        {
            // Une seule programmation d'une matière dans une classe pour une période
            e.HasIndex(x => new { x.MatiereId, x.ClasseId, x.AnneeAcademiqueId, x.PeriodeId }).IsUnique();
            e.HasOne(x => x.Matiere).WithMany()
                .HasForeignKey(x => x.MatiereId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Classe).WithMany()
                .HasForeignKey(x => x.ClasseId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.AnneeAcademique).WithMany()
                .HasForeignKey(x => x.AnneeAcademiqueId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Periode).WithMany()
                .HasForeignKey(x => x.PeriodeId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.EnseignantResponsable).WithMany()
                .HasForeignKey(x => x.EnseignantResponsableId).OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<Affectation>(e =>
        {
            e.HasIndex(a => new { a.EnseignementId, a.EnseignantId, a.IsActive });
            e.HasOne(a => a.Enseignement).WithMany(x => x.Affectations)
                .HasForeignKey(a => a.EnseignementId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(a => a.Enseignant).WithMany(t => t.Affectations)
                .HasForeignKey(a => a.EnseignantId).OnDelete(DeleteBehavior.Restrict);
        });

        // --- e-Académie Sprint 4 : emplois du temps ---
        b.Entity<Creneau>(e =>
        {
            e.HasIndex(c => new { c.ClasseId, c.Jour });
            e.HasIndex(c => new { c.SalleId, c.Jour });
            e.HasOne(c => c.Enseignement).WithMany(x => x.Creneaux)
                .HasForeignKey(c => c.EnseignementId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(c => c.Classe).WithMany()
                .HasForeignKey(c => c.ClasseId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(c => c.Salle).WithMany()
                .HasForeignKey(c => c.SalleId).OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<Indisponibilite>(e =>
        {
            e.HasIndex(i => i.EnseignantId);
            e.HasOne(i => i.Enseignant).WithMany(t => t.Indisponibilites)
                .HasForeignKey(i => i.EnseignantId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Ajustement>(e =>
        {
            e.HasIndex(a => a.CreneauId);
            e.HasOne(a => a.Creneau).WithMany()
                .HasForeignKey(a => a.CreneauId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(a => a.Auteur).WithMany()
                .HasForeignKey(a => a.AuteurId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(a => a.AncienneSalle).WithMany()
                .HasForeignKey(a => a.AncienneSalleId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(a => a.NouvelleSalle).WithMany()
                .HasForeignKey(a => a.NouvelleSalleId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(a => a.AncienEnseignant).WithMany()
                .HasForeignKey(a => a.AncienEnseignantId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(a => a.NouvelEnseignant).WithMany()
                .HasForeignKey(a => a.NouvelEnseignantId).OnDelete(DeleteBehavior.SetNull);
        });

        // --- e-Académie Sprint 5 : ressources pédagogiques ---
        b.Entity<RessourcePedagogique>(e =>
        {
            e.HasIndex(r => r.EnseignementId);
            e.HasOne(r => r.Enseignement).WithMany(x => x.Ressources)
                .HasForeignKey(r => r.EnseignementId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(r => r.Auteur).WithMany()
                .HasForeignKey(r => r.AuteurId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}