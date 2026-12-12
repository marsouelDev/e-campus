using Backend.Data;
using Backend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Backend.Controllers;

// Consultation du journal des actions sensibles — réservé à l'administrateur.
// Écriture seule côté API : aucune modification ni suppression n'est exposée.
[ApiController]
[Route("api/v1/journal")]
[Authorize(Roles = Roles.Admin)]
public class JournalController(ApplicationDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IEnumerable<JournalResponse>>> GetAll(
        [FromQuery] string? action,
        [FromQuery] string? entite,
        [FromQuery] int take = 200)
    {
        var query = db.Journals.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(action))
            query = query.Where(j => j.Action == action);
        if (!string.IsNullOrWhiteSpace(entite))
            query = query.Where(j => j.Entite == entite);

        var items = await query
            .OrderByDescending(j => j.Date)
            .Take(Math.Clamp(take, 1, 500))
            .ToListAsync();

        return Ok(items.Select(JournalResponse.From));
    }
}
