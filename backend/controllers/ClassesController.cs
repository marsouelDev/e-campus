using Backend.Data;
using Backend.Models;
using Backend.Models.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Backend.Controllers;

[ApiController]
[Route("api/classes")]
[Authorize]
public class ClassesController(ApplicationDbContext db) : ControllerBase
{
   
    [HttpGet]
    public async Task<ActionResult<IEnumerable<ClasseResponse>>> GetAll([FromQuery] bool actives = true)
    {
        var query = db.Classes.AsNoTracking();
        if (actives) query = query.Where(c => c.IsActive);

        var classes = await query
            .OrderBy(c => c.Code)  // ← Tri sur l'entité, traduisible en SQL
            .Select(c => new ClasseResponse(
                c.Id,
                c.Code,
                c.Libelle,
                c.Niveau,
                c.Filiere,
                c.IsActive,
                c.Etudiants.Count(e => e.User.IsActive)))
            .ToListAsync();

        return Ok(classes);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ClasseResponse>> GetOne(int id)
    {
        var c = await db.Classes.AsNoTracking()
            .Select(c => new ClasseResponse(
                c.Id, c.Code, c.Libelle, c.Niveau, c.Filiere, c.IsActive,
                c.Etudiants.Count(e => e.User.IsActive)))
            .FirstOrDefaultAsync(c => c.Id == id);

        return c is null ? NotFound(new { message = "Classe introuvable." }) : Ok(c);
    }

    // GET api/classes/mes-classes : classes de l'enseignant connecté (via affectations)
    [HttpGet("mes-classes")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Enseignant},{Roles.Responsable}")]
    public async Task<ActionResult<IEnumerable<ClasseResponse>>> MesClasses()
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userIdClaim is null || !int.TryParse(userIdClaim, out int userId))
            return Unauthorized(new { message = "Utilisateur non identifié." });

        var role = User.FindFirstValue(ClaimTypes.Role) ?? "";

        // Admin et Responsable voient toutes les classes actives
        if (role == Roles.Admin || role == Roles.Responsable)
        {
            var classes = await db.Classes.AsNoTracking()
                .Where(c => c.IsActive)
                .OrderBy(c => c.Code)
                .Select(c => new ClasseResponse(
                    c.Id, c.Code, c.Libelle, c.Niveau, c.Filiere, c.IsActive,
                    c.Etudiants.Count(e => e.User.IsActive)))
                .ToListAsync();
            return Ok(classes);
        }

        // Enseignant : uniquement ses classes via les affectations actives
        var enseignant = await db.TeacherProfiles.AsNoTracking()
            .FirstOrDefaultAsync(t => t.UserId == userId);
        if (enseignant is null)
            return Ok(Array.Empty<ClasseResponse>());

        var classesIds = await db.Affectations.AsNoTracking()
            .Where(a => a.EnseignantId == enseignant.UserId && a.IsActive)
            .Select(a => a.Enseignement.ClasseId)
            .Distinct()
            .ToListAsync();

        var mesClasses = await db.Classes.AsNoTracking()
            .Where(c => classesIds.Contains(c.Id) && c.IsActive)
            .OrderBy(c => c.Code)
            .Select(c => new ClasseResponse(
                c.Id, c.Code, c.Libelle, c.Niveau, c.Filiere, c.IsActive,
                c.Etudiants.Count(e => e.User.IsActive)))
            .ToListAsync();

        return Ok(mesClasses);
    }

    [HttpPost]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<ActionResult<ClasseResponse>> Create(ClasseCreateDto dto)
    {
        var code = dto.Code.Trim().ToUpperInvariant();

        if (await db.Classes.AnyAsync(c => c.Code == code))
            return Conflict(new { message = $"Le code '{code}' existe déjà." });

        var classe = new Classe
        {
            Code = code,
            Libelle = dto.Libelle.Trim(),
            Niveau = dto.Niveau?.Trim(),
            Filiere = dto.Filiere?.Trim(),
            IsActive = true
        };

        db.Classes.Add(classe);
        await db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetOne), new { id = classe.Id },
            new ClasseResponse(classe.Id, classe.Code, classe.Libelle,
                classe.Niveau, classe.Filiere, classe.IsActive, 0));
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<IActionResult> Update(int id, ClasseUpdateDto dto)
    {
        var classe = await db.Classes.FindAsync(id);
        if (classe is null) return NotFound(new { message = "Classe introuvable." });

        var code = dto.Code.Trim().ToUpperInvariant();
        if (await db.Classes.AnyAsync(c => c.Code == code && c.Id != id))
            return Conflict(new { message = $"Le code '{code}' existe déjà." });

        classe.Code = code;
        classe.Libelle = dto.Libelle.Trim();
        classe.Niveau = dto.Niveau?.Trim();
        classe.Filiere = dto.Filiere?.Trim();
        classe.IsActive = dto.IsActive;

        await db.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<IActionResult> Delete(int id)
    {
        var classe = await db.Classes.FindAsync(id);
        if (classe is null) return NotFound(new { message = "Classe introuvable." });

        var nbEtudiants = await db.StudentProfiles
            .CountAsync(s => s.ClasseId == id && s.User.IsActive);
        if (nbEtudiants > 0)
            return BadRequest(new
            {
                message = $"Impossible de supprimer : {nbEtudiants} étudiant(s) actif(s) dans cette classe."
            });

        classe.IsActive = false;
        await db.SaveChangesAsync();
        return NoContent();
    }
}