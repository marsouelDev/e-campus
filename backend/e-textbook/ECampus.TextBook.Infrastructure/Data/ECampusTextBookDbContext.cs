using ECampus.TextBook.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ECampus.TextBook.Infrastructure.Data;

public class ECampusTextBookDbContext : DbContext
{
    public ECampusTextBookDbContext(DbContextOptions<ECampusTextBookDbContext> options)
        : base(options)
    {
    }

    public DbSet<Seance> Seances { get; set; }
    public DbSet<Commentaire> Commentaires { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Seance>()
            .HasMany(s => s.Commentaires)
            .WithOne()
            .HasForeignKey(c => c.SeanceId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}