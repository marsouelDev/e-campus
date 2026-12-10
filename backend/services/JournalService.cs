using System.Security.Claims;
using Backend.Data;
using Backend.Models;

namespace Backend.Services;

// Journalisation des actions sensibles (exigence « Traçabilité » du CDC).
// Le journal est en écriture seule : aucun endpoint de modification ou de suppression.
public class JournalService(ApplicationDbContext db)
{
    public async Task LogAsync(
        ClaimsPrincipal user,
        string action,
        string entite,
        int? entiteId = null,
        string? details = null)
    {
        var idText = user.FindFirstValue(ClaimTypes.NameIdentifier);
        var userId = int.TryParse(idText, out var id) ? id : (int?)null;

        db.Journals.Add(new Journal
        {
            UtilisateurId = userId,
            Utilisateur = user.FindFirstValue(ClaimTypes.Email),
            Action = action,
            Entite = entite,
            EntiteId = entiteId,
            Details = details is { Length: > 1000 } ? details[..1000] : details
        });
        await db.SaveChangesAsync();
    }
}
