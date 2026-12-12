using Backend.Data;
using Backend.Models;
using Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Backend.Controllers;

// SP-06 : inscription / rattachement des étudiants à une classe pour une année.
// RG-11 : un étudiant appartient à une seule classe par année académique.
// Contrat §9.1 : GET /api/v1/etudiants?classe={id} (consommé par e-Présence).
[ApiController]
[Route("api/v1")]
[Authorize]
public class InscriptionsController(ApplicationDbContext db, JournalService journal) : ControllerBase
{
    // ---------- Contrat : étudiants d'une classe ----------

    [HttpGet("etudiants")]
    public async Task<ActionResult<IEnumerable<InscriptionResponse>>> GetEtudiants(
        [FromQuery] int? classe, [FromQuery] int? annee)
    {
        var q = db.Inscriptions.AsNoTracking()
            .Include(i => i.Etudiant).ThenInclude(e => e.User)
            .Include(i => i.Classe)
            .Include(i => i.AnneeAcademique)
            .AsQueryable();

        if (classe.HasValue) q = q.Where(i => i.ClasseId == classe);
        if (annee.HasValue) q = q.Where(i => i.AnneeAcademiqueId == annee);

        var list = await q
            .OrderBy(i => i.Classe.Code)
            .ThenBy(i => i.Etudiant.User.FullName)
            .ToListAsync();

        return Ok(list.Select(InscriptionResponse.From));
    }

    // ---------- Inscriptions ----------

    [HttpGet("inscriptions")]
    public async Task<ActionResult<IEnumerable<InscriptionResponse>>> GetAll(
        [FromQuery] int? classe, [FromQuery] int? annee)
    {
        return await GetEtudiants(classe, annee);
    }

    [HttpPost("inscriptions")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<ActionResult<InscriptionResponse>> Create(InscriptionRequest req)
    {
        var etudiant = await db.StudentProfiles.AsNoTracking()
            .Include(s => s.User)
            .FirstOrDefaultAsync(s => s.UserId == req.EtudiantId);
        if (etudiant is null || !etudiant.User.IsActive)
            return BadRequest(new { message = "Étudiant introuvable ou inactif." });

        var classe = await db.Classes.AsNoTracking()
            .Include(c => c.AnneeAcademique)
            .FirstOrDefaultAsync(c => c.Id == req.ClasseId);
        if (classe is null || !classe.IsActive)
            return BadRequest(new { message = "Classe introuvable ou inactive." });

        var annee = await db.AnneesAcademiques.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == req.AnneeAcademiqueId);
        if (annee is null)
            return BadRequest(new { message = "Année académique introuvable." });

        if (annee.Statut == StatutsAnnee.Cloturee)
            return BadRequest(new { message = "Une année clôturée est en lecture seule." });

        // RG-11 : une seule classe par étudiant et par année
        if (await db.Inscriptions.AnyAsync(i =>
                i.EtudiantId == req.EtudiantId && i.AnneeAcademiqueId == req.AnneeAcademiqueId))
            return Conflict(new { message =
                $"Cet étudiant est déjà inscrit dans une classe pour l'année {annee.Libelle}." });

        var inscription = new Inscription
        {
            EtudiantId = req.EtudiantId,
            ClasseId = req.ClasseId,
            AnneeAcademiqueId = req.AnneeAcademiqueId
        };
        db.Inscriptions.Add(inscription);

        // Compatibilité e-Babillard : la classe « courante » de l'étudiant suit la dernière inscription
        etudiant.ClasseId = req.ClasseId;
        var tracked = await db.StudentProfiles.FindAsync(req.EtudiantId);
        if (tracked is not null) tracked.ClasseId = req.ClasseId;

        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Inscription", nameof(Inscription), inscription.Id,
            $"Étudiant {etudiant.User.FullName} ({etudiant.Matricule}) inscrit en « {classe.Libelle} » pour {annee.Libelle}");

        var created = await db.Inscriptions.AsNoTracking()
            .Include(i => i.Etudiant).ThenInclude(e => e.User)
            .Include(i => i.Classe)
            .Include(i => i.AnneeAcademique)
            .FirstAsync(i => i.Id == inscription.Id);

        return Ok(InscriptionResponse.From(created));
    }

    [HttpDelete("inscriptions/{id:int}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<IActionResult> Delete(int id)
    {
        var inscription = await db.Inscriptions
            .Include(i => i.Etudiant).ThenInclude(e => e.User)
            .Include(i => i.Classe)
            .Include(i => i.AnneeAcademique)
            .FirstOrDefaultAsync(i => i.Id == id);
        if (inscription is null) return NotFound();

        if (inscription.AnneeAcademique.Statut == StatutsAnnee.Cloturee)
            return BadRequest(new { message = "Une année clôturée est en lecture seule." });

        db.Inscriptions.Remove(inscription);
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Désinscription", nameof(Inscription), id,
            $"Étudiant {inscription.Etudiant.User.FullName} désinscrit de « {inscription.Classe.Libelle} » ({inscription.AnneeAcademique.Libelle})");

        return NoContent();
    }
}
