using Backend.Data;
using Backend.Models;
using Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Backend.Controllers;

// SP-02 / SP-07 : classes v1 du module e-Académie, rattachées à une filière,
// un niveau et une année (RG-02). Le controller e-Babillard (api/classes)
// reste intact et continue de fonctionner sur les mêmes données.
[ApiController]
[Route("api/v1/classes")]
[Authorize]
public class ClassesAcademieController(ApplicationDbContext db, JournalService journal) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IEnumerable<ClasseAcademiqueResponse>>> GetAll(
        [FromQuery] bool actives = true, [FromQuery] int? annee = null, [FromQuery] int? filiere = null)
    {
        var q = db.Classes.AsNoTracking()
            .Include(c => c.FiliereRef)
            .Include(c => c.NiveauRef)
            .Include(c => c.AnneeAcademique)
            .Include(c => c.Etudiants).ThenInclude(e => e.User)
            .AsQueryable();

        if (actives) q = q.Where(c => c.IsActive);
        if (annee.HasValue) q = q.Where(c => c.AnneeAcademiqueId == annee);
        if (filiere.HasValue) q = q.Where(c => c.FiliereId == filiere);

        var classes = await q.OrderBy(c => c.Code).ToListAsync();
        return Ok(classes.Select(ClasseAcademiqueResponse.From));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ClasseAcademiqueResponse>> GetOne(int id)
    {
        var c = await db.Classes.AsNoTracking()
            .Include(x => x.FiliereRef)
            .Include(x => x.NiveauRef)
            .Include(x => x.AnneeAcademique)
            .Include(x => x.Etudiants).ThenInclude(e => e.User)
            .FirstOrDefaultAsync(x => x.Id == id);

        return c is null ? NotFound() : Ok(ClasseAcademiqueResponse.From(c));
    }

    [HttpPost]
    [Authorize(Roles = Roles.Responsable)]
    public async Task<ActionResult<ClasseAcademiqueResponse>> Create(ClasseAcademiqueRequest req)
    {
        var code = req.Code?.Trim().ToUpperInvariant() ?? "";
        var libelle = req.Libelle?.Trim() ?? "";
        if (code.Length == 0 || libelle.Length == 0)
            return BadRequest(new { message = "Le code et le libellé sont requis." });

        if (await db.Classes.AnyAsync(c => c.Code == code))
            return Conflict(new { message = $"La classe '{code}' existe déjà." });

        if (req.FiliereId.HasValue && !await db.Filieres.AnyAsync(f => f.Id == req.FiliereId && f.IsActive))
            return BadRequest(new { message = "La filière sélectionnée est introuvable ou inactive." });
        if (req.NiveauId.HasValue && !await db.Niveaux.AnyAsync(n => n.Id == req.NiveauId && n.IsActive))
            return BadRequest(new { message = "Le niveau sélectionné est introuvable ou inactive." });
        if (req.AnneeAcademiqueId.HasValue && !await db.AnneesAcademiques.AnyAsync(a => a.Id == req.AnneeAcademiqueId))
            return BadRequest(new { message = "L'année académique sélectionnée est introuvable." });

        // RG-02 : le niveau doit appartenir à la filière choisie
        if (req.FiliereId.HasValue && req.NiveauId.HasValue)
        {
            var niveauOk = await db.Niveaux
                .AnyAsync(n => n.Id == req.NiveauId && n.FiliereId == req.FiliereId);
            if (!niveauOk)
                return BadRequest(new { message = "Ce niveau n'appartient pas à la filière sélectionnée." });
        }

        // Synchronisation des chaînes lisibles (e-Babillard) avec les références
        var filiere = req.FiliereId.HasValue
            ? await db.Filieres.AsNoTracking().FirstAsync(f => f.Id == req.FiliereId) : null;
        var niveau = req.NiveauId.HasValue
            ? await db.Niveaux.AsNoTracking().FirstAsync(n => n.Id == req.NiveauId) : null;

        var classe = new Classe
        {
            Code = code,
            Libelle = libelle,
            FiliereId = req.FiliereId,
            NiveauId = req.NiveauId,
            AnneeAcademiqueId = req.AnneeAcademiqueId,
            Filiere = filiere?.Intitule,
            Niveau = niveau?.Intitule,
            IsActive = req.IsActive ?? true
        };
        db.Classes.Add(classe);
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Création", nameof(Classe), classe.Id,
            $"Classe « {libelle} » ({code}) créée" +
            (filiere is null ? "" : $", filière « {filiere.Intitule} »") +
            (niveau is null ? "" : $", niveau « {niveau.Intitule} »"));

        return CreatedAtAction(nameof(GetOne), new { id = classe.Id }, await Response(classe));
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.Responsable)]
    public async Task<ActionResult<ClasseAcademiqueResponse>> Update(int id, ClasseAcademiqueRequest req)
    {
        var classe = await db.Classes
            .Include(c => c.FiliereRef)
            .Include(c => c.NiveauRef)
            .Include(c => c.AnneeAcademique)
            .Include(c => c.Etudiants).ThenInclude(e => e.User)
            .FirstOrDefaultAsync(c => c.Id == id);
        if (classe is null) return NotFound();

        // RG-10 : année clôturée = lecture seule
        if (classe.AnneeAcademique?.Statut == StatutsAnnee.Cloturee)
            return BadRequest(new { message = "Cette classe est rattachée à une année clôturée (lecture seule)." });

        var code = req.Code?.Trim().ToUpperInvariant() ?? "";
        var libelle = req.Libelle?.Trim() ?? "";
        if (code.Length == 0 || libelle.Length == 0)
            return BadRequest(new { message = "Le code et le libellé sont requis." });

        if (await db.Classes.AnyAsync(c => c.Code == code && c.Id != id))
            return Conflict(new { message = $"La classe '{code}' existe déjà." });

        if (req.FiliereId.HasValue && !await db.Filieres.AnyAsync(f => f.Id == req.FiliereId && f.IsActive))
            return BadRequest(new { message = "La filière sélectionnée est introuvable ou inactive." });
        if (req.NiveauId.HasValue && !await db.Niveaux.AnyAsync(n => n.Id == req.NiveauId && n.IsActive))
            return BadRequest(new { message = "Le niveau sélectionné est introuvable ou inactive." });
        if (req.AnneeAcademiqueId.HasValue && !await db.AnneesAcademiques.AnyAsync(a => a.Id == req.AnneeAcademiqueId))
            return BadRequest(new { message = "L'année académique sélectionnée est introuvable." });

        if (req.FiliereId.HasValue && req.NiveauId.HasValue)
        {
            var niveauOk = await db.Niveaux
                .AnyAsync(n => n.Id == req.NiveauId && n.FiliereId == req.FiliereId);
            if (!niveauOk)
                return BadRequest(new { message = "Ce niveau n'appartient pas à la filière sélectionnée." });
        }

        var filiere = req.FiliereId.HasValue
            ? await db.Filieres.AsNoTracking().FirstAsync(f => f.Id == req.FiliereId) : null;
        var niveau = req.NiveauId.HasValue
            ? await db.Niveaux.AsNoTracking().FirstAsync(n => n.Id == req.NiveauId) : null;

        var avant = $"{classe.Libelle} ({classe.Code})";
        classe.Code = code;
        classe.Libelle = libelle;
        classe.FiliereId = req.FiliereId;
        classe.NiveauId = req.NiveauId;
        classe.AnneeAcademiqueId = req.AnneeAcademiqueId;
        classe.Filiere = filiere?.Intitule;
        classe.Niveau = niveau?.Intitule;
        if (req.IsActive.HasValue) classe.IsActive = req.IsActive.Value;
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Modification", nameof(Classe), id,
            $"Classe modifiée : {avant} → {libelle} ({code})");

        return Ok(await Response(classe));
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = Roles.Responsable)]
    public async Task<IActionResult> Delete(int id)
    {
        var classe = await db.Classes
            .Include(c => c.AnneeAcademique)
            .Include(c => c.Etudiants).ThenInclude(e => e.User)
            .FirstOrDefaultAsync(c => c.Id == id);
        if (classe is null) return NotFound();

        if (classe.AnneeAcademique?.Statut == StatutsAnnee.Cloturee)
            return BadRequest(new { message = "Cette classe est rattachée à une année clôturée (lecture seule)." });

        var nb = classe.Etudiants.Count(e => e.User.IsActive);
        if (nb > 0)
            return BadRequest(new { message = $"Impossible de supprimer : {nb} étudiant(s) actif(s) dans cette classe." });

        if (await db.Enseignements.AnyAsync(e => e.ClasseId == id))
            return BadRequest(new { message =
                "Impossible de supprimer : des enseignements sont programmés dans cette classe." });

        classe.IsActive = false;
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Désactivation", nameof(Classe), id,
            $"Classe « {classe.Libelle} » ({classe.Code}) désactivée");

        return NoContent();
    }

    private async Task<ClasseAcademiqueResponse> Response(Classe c) =>
        ClasseAcademiqueResponse.From(await db.Classes.AsNoTracking()
            .Include(x => x.FiliereRef)
            .Include(x => x.NiveauRef)
            .Include(x => x.AnneeAcademique)
            .Include(x => x.Etudiants).ThenInclude(e => e.User)
            .FirstAsync(x => x.Id == c.Id));
}
