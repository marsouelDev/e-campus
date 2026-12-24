using Backend.Data;
using Backend.Models;
using Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Backend.Controllers;

// SP-04 : gestion des salles (code, capacité, type, localisation).
[ApiController]
[Route("api/v1/salles")]
[Authorize]
public class SallesController(ApplicationDbContext db, JournalService journal) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IEnumerable<SalleResponse>>> GetAll([FromQuery] bool actives = true)
    {
        var q = db.Salles.AsNoTracking().AsQueryable();
        if (actives) q = q.Where(s => s.IsActive);

        var salles = await q.OrderBy(s => s.Code).ToListAsync();
        return Ok(salles.Select(SalleResponse.From));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<SalleResponse>> GetOne(int id)
    {
        var s = await db.Salles.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        return s is null ? NotFound() : Ok(SalleResponse.From(s));
    }

    // GET api/v1/salles/mes-salles : salles où l'enseignant connecté a des créneaux (via affectations)
    [HttpGet("mes-salles")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Enseignant},{Roles.Responsable}")]
    public async Task<ActionResult<IEnumerable<SalleResponse>>> MesSalles()
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userIdClaim is null || !int.TryParse(userIdClaim, out int userId))
            return Unauthorized(new { message = "Utilisateur non identifié." });

        var role = User.FindFirstValue(ClaimTypes.Role) ?? "";

        // Admin et Responsable voient toutes les salles actives
        if (role == Roles.Admin || role == Roles.Responsable)
        {
            var salles = await db.Salles.AsNoTracking()
                .Where(s => s.IsActive)
                .OrderBy(s => s.Code)
                .Select(s => SalleResponse.From(s))
                .ToListAsync();
            return Ok(salles);
        }

        // Enseignant : uniquement les salles de ses créneaux via affectations actives
        var enseignant = await db.TeacherProfiles.AsNoTracking()
            .FirstOrDefaultAsync(t => t.UserId == userId);
        if (enseignant is null)
            return Ok(Array.Empty<SalleResponse>());

        var salleIds = await db.Creneaux.AsNoTracking()
            .Where(c => db.Affectations.Any(a =>
                a.EnseignantId == enseignant.UserId
                && a.IsActive
                && a.EnseignementId == c.EnseignementId))
            .Select(c => c.SalleId)
            .Distinct()
            .ToListAsync();

        var mesSalles = await db.Salles.AsNoTracking()
            .Where(s => salleIds.Contains(s.Id) && s.IsActive)
            .OrderBy(s => s.Code)
            .Select(s => SalleResponse.From(s))
            .ToListAsync();

        return Ok(mesSalles);
    }

    [HttpPost]
    [Authorize(Roles = Roles.Responsable)]
    public async Task<ActionResult<SalleResponse>> Create(SalleRequest req)
    {
        if (Check(req) is { } err) return BadRequest(new { message = err });

        var code = req.Code.Trim().ToUpperInvariant();
        if (await db.Salles.AnyAsync(s => s.Code == code))
            return Conflict(new { message = $"La salle '{code}' existe déjà." });

        var salle = new Salle
        {
            Code = code,
            Capacite = req.Capacite,
            Type = req.Type?.Trim(),
            Localisation = req.Localisation?.Trim()
        };
        db.Salles.Add(salle);
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Création", nameof(Salle), salle.Id,
            $"Salle « {code} » créée (capacité {salle.Capacite}, {salle.Type ?? "type non défini"})");

        return CreatedAtAction(nameof(GetOne), new { id = salle.Id }, SalleResponse.From(salle));
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.Responsable)]
    public async Task<ActionResult<SalleResponse>> Update(int id, SalleRequest req)
    {
        if (Check(req) is { } err) return BadRequest(new { message = err });

        var salle = await db.Salles.FindAsync(id);
        if (salle is null) return NotFound();

        var code = req.Code.Trim().ToUpperInvariant();
        if (await db.Salles.AnyAsync(s => s.Code == code && s.Id != id))
            return Conflict(new { message = $"La salle '{code}' existe déjà." });

        var avant = $"{salle.Code} (capacité {salle.Capacite})";
        salle.Code = code;
        salle.Capacite = req.Capacite;
        salle.Type = req.Type?.Trim();
        salle.Localisation = req.Localisation?.Trim();
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Modification", nameof(Salle), id,
            $"Salle modifiée : {avant} → {code} (capacité {req.Capacite})");

        return Ok(SalleResponse.From(salle));
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = Roles.Responsable)]
    public async Task<IActionResult> Delete(int id)
    {
        var salle = await db.Salles.FindAsync(id);
        if (salle is null) return NotFound();

        // Soft delete (exigence « Intégrité » du CDC) : pas de suppression physique
        // si la salle est programmée dans un créneau.
        var utilisee = await db.Creneaux.AnyAsync(c => c.SalleId == id);
        if (utilisee)
        {
            if (salle.IsActive)
            {
                salle.IsActive = false;
                await db.SaveChangesAsync();
                await journal.LogAsync(User, "Désactivation", nameof(Salle), id,
                    $"Salle « {salle.Code} » désactivée (utilisée dans des créneaux)");
            }
            return NoContent();
        }

        db.Salles.Remove(salle);
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Suppression", nameof(Salle), id,
            $"Salle « {salle.Code} » supprimée");

        return NoContent();
    }

    private static string? Check(SalleRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Code))
            return "Le code de la salle est requis.";
        if (req.Capacite <= 0)
            return "La capacité doit être supérieure à 0.";
        return null;
    }
}
