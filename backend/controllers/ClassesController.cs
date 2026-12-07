using Backend.Data;
using Backend.Models;
using Backend.Models.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Backend.Controllers;

[ApiController]
[Route("api/classes")]
[Authorize]
public class ClassesController(ApplicationDbContext db) : ControllerBase
{
    /// <summary>
    /// Liste toutes les classes (actives par défaut).
    /// Accessible à tous les authentifiés.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<ClasseResponse>>> GetAll([FromQuery] bool actives = true)
    {
        var query = db.Classes.AsNoTracking();
        if (actives) query = query.Where(c => c.IsActive);

        // ✅ TRIER D'ABORD (sur l'entité), PUIS projeter vers le DTO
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