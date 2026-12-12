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
    }
}