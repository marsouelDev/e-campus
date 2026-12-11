using Backend.Data;
using Backend.Models;
using Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Backend.Controllers;

// SP-01 : gestion des filières et des niveaux (CDC §4.2).
[ApiController]
[Route("api/v1/filieres")]
[Authorize]
public class FilieresController(ApplicationDbContext db, JournalService journal) : ControllerBase
{
    // ---------- Consultation ----------

    [HttpGet]
    public async Task<ActionResult<IEnumerable<FiliereResponse>>> GetAll([FromQuery] bool actives = true)
    {
        var q = db.Filieres.AsNoTracking().Include(f => f.Niveaux).AsQueryable();
        if (actives) q = q.Where(f => f.IsActive);

        var filieres = await q.OrderBy(f => f.Code).ToListAsync();
        return Ok(filieres.Select(FiliereResponse.From));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<FiliereResponse>> GetOne(int id)
    {
        var f = await db.Filieres.AsNoTracking().Include(x => x.Niveaux)
            .FirstOrDefaultAsync(x => x.Id == id);
        return f is null ? NotFound() : Ok(FiliereResponse.From(f));
    }

    // ---------- Filières ----------

    [HttpPost]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<ActionResult<FiliereResponse>> Create(FiliereRequest req)
    {
        var code = req.Code?.Trim().ToUpperInvariant() ?? "";
        var intitule = req.Intitule?.Trim() ?? "";
        if (code.Length == 0 || intitule.Length == 0)
            return BadRequest(new { message = "Le code et l'intitulé sont requis." });

        if (await db.Filieres.AnyAsync(f => f.Code == code))
            return Conflict(new { message = $"La filière '{code}' existe déjà." });

        var filiere = new Filiere { Code = code, Intitule = intitule };
        db.Filieres.Add(filiere);
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Création", nameof(Filiere), filiere.Id,
            $"Filière « {intitule} » ({code}) créée");

        return CreatedAtAction(nameof(GetOne), new { id = filiere.Id }, FiliereResponse.From(filiere));
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<ActionResult<FiliereResponse>> Update(int id, FiliereRequest req)
    {
        var filiere = await db.Filieres.Include(f => f.Niveaux).FirstOrDefaultAsync(f => f.Id == id);
        if (filiere is null) return NotFound();

        var code = req.Code?.Trim().ToUpperInvariant() ?? "";
        var intitule = req.Intitule?.Trim() ?? "";
        if (code.Length == 0 || intitule.Length == 0)
            return BadRequest(new { message = "Le code et l'intitulé sont requis." });

        if (await db.Filieres.AnyAsync(f => f.Code == code && f.Id != id))
            return Conflict(new { message = $"La filière '{code}' existe déjà." });

        var avant = $"{filiere.Intitule} ({filiere.Code})";
        filiere.Code = code;
        filiere.Intitule = intitule;
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Modification", nameof(Filiere), id,
            $"Filière modifiée : {avant} → {intitule} ({code})");

        return Ok(FiliereResponse.From(filiere));
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<IActionResult> Delete(int id)
    {
        var filiere = await db.Filieres.Include(f => f.Niveaux).FirstOrDefaultAsync(f => f.Id == id);
        if (filiere is null) return NotFound();

        var nbClasses = await db.Classes.CountAsync(c => c.FiliereId == id);
        if (nbClasses > 0 || filiere.Niveaux.Count > 0)
            return BadRequest(new { message =
                $"Impossible de supprimer : {nbClasses} classe(s) et {filiere.Niveaux.Count} niveau(x) y sont rattachés." });

        db.Filieres.Remove(filiere);
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Suppression", nameof(Filiere), id,
            $"Filière « {filiere.Intitule} » ({filiere.Code}) supprimée");

        return NoContent();
    }

    // ---------- Niveaux (SP-01) ----------

    [HttpPost("{id:int}/niveaux")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<ActionResult<FiliereResponse>> AddNiveau(int id, NiveauRequest req)
    {
        var filiere = await db.Filieres.Include(f => f.Niveaux).FirstOrDefaultAsync(f => f.Id == id);
        if (filiere is null) return NotFound();

        var code = req.Code?.Trim().ToUpperInvariant() ?? "";
        var intitule = req.Intitule?.Trim() ?? "";
        if (code.Length == 0 || intitule.Length == 0)
            return BadRequest(new { message = "Le code et l'intitulé sont requis." });

        if (filiere.Niveaux.Any(n => n.Code == code))
            return Conflict(new { message = $"Le niveau '{code}' existe déjà dans cette filière." });

        filiere.Niveaux.Add(new Niveau { Code = code, Intitule = intitule });
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Création", nameof(Niveau), filiere.Id,
            $"Niveau « {intitule} » ({code}) ajouté à la filière « {filiere.Intitule} »");

        return Ok(FiliereResponse.From(filiere));
    }

    [HttpPut("niveaux/{niveauId:int}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<ActionResult<FiliereResponse>> UpdateNiveau(int niveauId, NiveauRequest req)
    {
        var niveau = await db.Niveaux.Include(n => n.Filiere).ThenInclude(f => f.Niveaux)
            .FirstOrDefaultAsync(n => n.Id == niveauId);
        if (niveau is null) return NotFound();

        var code = req.Code?.Trim().ToUpperInvariant() ?? "";
        var intitule = req.Intitule?.Trim() ?? "";
        if (code.Length == 0 || intitule.Length == 0)
            return BadRequest(new { message = "Le code et l'intitulé sont requis." });

        if (niveau.Filiere.Niveaux.Any(n => n.Code == code && n.Id != niveauId))
            return Conflict(new { message = $"Le niveau '{code}' existe déjà dans cette filière." });

        var avant = $"{niveau.Intitule} ({niveau.Code})";
        niveau.Code = code;
        niveau.Intitule = intitule;
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Modification", nameof(Niveau), niveauId,
            $"Niveau modifié : {avant} → {intitule} ({code})");

        return Ok(FiliereResponse.From(niveau.Filiere));
    }

    [HttpDelete("niveaux/{niveauId:int}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<IActionResult> DeleteNiveau(int niveauId)
    {
        var niveau = await db.Niveaux.Include(n => n.Filiere).ThenInclude(f => f.Niveaux)
            .FirstOrDefaultAsync(n => n.Id == niveauId);
        if (niveau is null) return NotFound();

        var nbClasses = await db.Classes.CountAsync(c => c.NiveauId == niveauId);
        if (nbClasses > 0)
            return BadRequest(new { message = $"Impossible de supprimer : {nbClasses} classe(s) y sont rattachées." });

        var filiere = niveau.Filiere;
        db.Niveaux.Remove(niveau);
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Suppression", nameof(Niveau), niveauId,
            $"Niveau « {niveau.Intitule} » supprimé de la filière « {filiere.Intitule} »");

        return Ok(FiliereResponse.From(filiere));
    }
}
