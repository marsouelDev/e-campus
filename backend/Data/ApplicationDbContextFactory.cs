using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Backend.Data;

// Utilisé uniquement par « dotnet ef migrations add » pour créer les migrations
// sans démarrer l'application (aucun impact sur le fonctionnement normal).
public class ApplicationDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    public ApplicationDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseMySql(
                "Server=localhost;Port=3306;Database=ecampus_design;User=root;Password=design-only;",
                new MySqlServerVersion(new Version(8, 0, 36)))
            .Options);
}
