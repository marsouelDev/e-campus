using Backend.Data;
using Backend.Models;
using Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Backend.Controllers;

// SP-03 : unités d'enseignement (UE) et matières.
// Contrat §9.1 : /api/v1/enseignements consomme ces référentiels.
[ApiController]
[Route("api/v1")]
[Authorize]
public class MatieresController(ApplicationDbContext db, JournalService journal) : ControllerBase
{
    // ---------- UE ----------

    [HttpGet("unites-enseignement")]
    public async Task<ActionResult<IEnumerable<UniteResponse>>> GetUnites([FromQuery] bool actives = true)
    {
        var q = db.UnitesEnseignement.AsNoTracking().Include(u => u.Matieres).AsQueryable();
        if (actives) q = q.Where(u => u.IsActive);

        var unites = await q.OrderBy(u => u.Code).ToListAsync();
        return Ok(unites.Select(UniteResponse.From));
    }

    [HttpPost("unites-enseignement")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<ActionResult<UniteResponse>> CreateUnite(UniteRequest req)
    {
        var code = req.Code?.Trim().ToUpperInvariant() ?? "";
        var intitule = req.Intitule?.Trim() ?? "";
        if (code.Length == 0 || intitule.Length == 0)
            return BadRequest(new { message = "Le code et l'intitulé sont requis." });
        if (req.CreditsECTS < 0)
            return BadRequest(new { message = "Les crédits ECTS ne peuvent pas être négatifs." });

        if (await db.UnitesEnseignement.AnyAsync(u => u.Code == code))
            return Conflict(new { message = $"L'UE '{code}' existe déjà." });

        var ue = new UniteEnseignement { Code = code, Intitule = intitule, CreditsECTS = req.CreditsECTS };
        db.UnitesEnseignement.Add(ue);
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Création", nameof(UniteEnseignement), ue.Id,
            $"UE « {intitule} » ({code}, {req.CreditsECTS} ECTS) créée");

        return CreatedAtAction(nameof(GetUnites), new { }, UniteResponse.From(ue));
    }

    [HttpPut("unites-enseignement/{id:int}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<ActionResult<UniteResponse>> UpdateUnite(int id, UniteRequest req)
    {
        var ue = await db.UnitesEnseignement.Include(u => u.Matieres).FirstOrDefaultAsync(u => u.Id == id);
        if (ue is null) return NotFound();

        var code = req.Code?.Trim().ToUpperInvariant() ?? "";
        var intitule = req.Intitule?.Trim() ?? "";
        if (code.Length == 0 || intitule.Length == 0)
            return BadRequest(new { message = "Le code et l'intitulé sont requis." });
        if (req.CreditsECTS < 0)
            return BadRequest(new { message = "Les crédits ECTS ne peuvent pas être négatifs." });

        if (await db.UnitesEnseignement.AnyAsync(u => u.Code == code && u.Id != id))
            return Conflict(new { message = $"L'UE '{code}' existe déjà." });

        var avant = $"{ue.Intitule} ({ue.Code}, {ue.CreditsECTS} ECTS)";
        ue.Code = code;
        ue.Intitule = intitule;
        ue.CreditsECTS = req.CreditsECTS;
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Modification", nameof(UniteEnseignement), id,
            $"UE modifiée : {avant} → {intitule} ({code}, {req.CreditsECTS} ECTS)");

        return Ok(UniteResponse.From(ue));
    }

    [HttpDelete("unites-enseignement/{id:int}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<IActionResult> DeleteUnite(int id)
    {
        var ue = await db.UnitesEnseignement.Include(u => u.Matieres).FirstOrDefaultAsync(u => u.Id == id);
        if (ue is null) return NotFound();

        if (ue.Matieres.Count > 0)
            return BadRequest(new { message =
                $"Impossible de supprimer : {ue.Matieres.Count} matière(s) y sont rattachées." });

        db.UnitesEnseignement.Remove(ue);
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Suppression", nameof(UniteEnseignement), id,
            $"UE « {ue.Intitule} » ({ue.Code}) supprimée");

        return NoContent();
    }

    // ---------- Matières ----------

    [HttpGet("matieres")]
    public async Task<ActionResult<IEnumerable<MatiereResponse>>> GetMatieres(
        [FromQuery] bool actives = true, [FromQuery] int? ue = null)
    {
        var q = db.Matieres.AsNoTracking().Include(m => m.UniteEnseignement).AsQueryable();
        if (actives) q = q.Where(m => m.IsActive);
        if (ue.HasValue) q = q.Where(m => m.UniteEnseignementId == ue);

        var matieres = await q.OrderBy(m => m.Code).ToListAsync();
        return Ok(matieres.Select(MatiereResponse.From));
    }

    [HttpPost("matieres")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<ActionResult<MatiereResponse>> CreateMatiere(MatiereRequest req)
    {
        if (CheckMatiere(req) is { } err) return BadRequest(new { message = err });

        var code = req.Code.Trim().ToUpperInvariant();
        if (await db.Matieres.AnyAsync(m => m.Code == code))
            return Conflict(new { message = $"La matière '{code}' existe déjà." });

        if (req.UniteEnseignementId.HasValue &&
            !await db.UnitesEnseignement.AnyAsync(u => u.Id == req.UniteEnseignementId))
            return BadRequest(new { message = "L'UE sélectionnée est introuvable." });

        var matiere = new Matiere
        {
            Code = code,
            Intitule = req.Intitule.Trim(),
            UniteEnseignementId = req.UniteEnseignementId,
            VolumeHoraireCM = req.VolumeHoraireCM,
            VolumeHoraireTD = req.VolumeHoraireTD,
            VolumeHoraireTP = req.VolumeHoraireTP
        };
        db.Matieres.Add(matiere);
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Création", nameof(Matiere), matiere.Id,
            $"Matière « {matiere.Intitule} » ({code}) créée — CM {matiere.VolumeHoraireCM}h, " +
            $"TD {matiere.VolumeHoraireTD}h, TP {matiere.VolumeHoraireTP}h");

        return CreatedAtAction(nameof(GetMatieres), new { }, MatiereResponse.From(matiere));
    }

    [HttpPut("matieres/{id:int}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<ActionResult<MatiereResponse>> UpdateMatiere(int id, MatiereRequest req)
    {
        if (CheckMatiere(req) is { } err) return BadRequest(new { message = err });

        var matiere = await db.Matieres.Include(m => m.UniteEnseignement)
            .FirstOrDefaultAsync(m => m.Id == id);
        if (matiere is null) return NotFound();

        var code = req.Code.Trim().ToUpperInvariant();
        if (await db.Matieres.AnyAsync(m => m.Code == code && m.Id != id))
            return Conflict(new { message = $"La matière '{code}' existe déjà." });

        if (req.UniteEnseignementId.HasValue &&
            !await db.UnitesEnseignement.AnyAsync(u => u.Id == req.UniteEnseignementId))
            return BadRequest(new { message = "L'UE sélectionnée est introuvable." });

        var avant = $"{matiere.Intitule} ({matiere.Code})";
        matiere.Code = code;
        matiere.Intitule = req.Intitule.Trim();
        matiere.UniteEnseignementId = req.UniteEnseignementId;
        matiere.VolumeHoraireCM = req.VolumeHoraireCM;
        matiere.VolumeHoraireTD = req.VolumeHoraireTD;
        matiere.VolumeHoraireTP = req.VolumeHoraireTP;
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Modification", nameof(Matiere), id,
            $"Matière modifiée : {avant} → {matiere.Intitule} ({code})");

        return Ok(MatiereResponse.From(matiere));
    }

    [HttpDelete("matieres/{id:int}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<IActionResult> DeleteMatiere(int id)
    {
        var matiere = await db.Matieres.FindAsync(id);
        if (matiere is null) return NotFound();

        if (await db.Enseignements.AnyAsync(e => e.MatiereId == id))
            return BadRequest(new { message =
                "Impossible de supprimer : cette matière est programmée dans au moins un enseignement." });

        db.Matieres.Remove(matiere);
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Suppression", nameof(Matiere), id,
            $"Matière « {matiere.Intitule} » ({matiere.Code}) supprimée");

        return NoContent();
    }

    private static string? CheckMatiere(MatiereRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Intitule))
            return "Le code et l'intitulé sont requis.";
        if (req.VolumeHoraireCM < 0 || req.VolumeHoraireTD < 0 || req.VolumeHoraireTP < 0)
            return "Les volumes horaires ne peuvent pas être négatifs.";
        if (req.VolumeHoraireCM + req.VolumeHoraireTD + req.VolumeHoraireTP == 0)
            return "Au moins un volume horaire (CM, TD ou TP) doit être supérieur à 0.";
        return null;
    }
}
