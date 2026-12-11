using Backend.Data;
using Backend.Models;
using Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Backend.Controllers;

// SP-05 : données pédagogiques des enseignants (identité, spécialités,
// statut permanent/vacataire). Les comptes restent gérés par e-Babillard.
[ApiController]
[Route("api/v1/enseignants")]
[Authorize]
public class EnseignantsController(ApplicationDbContext db, JournalService journal) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IEnumerable<EnseignantResponse>>> GetAll([FromQuery] bool actives = true)
    {
        var q = db.TeacherProfiles.AsNoTracking()
            .Include(t => t.User)
            .Include(t => t.Affectations).ThenInclude(a => a.Enseignement).ThenInclude(e => e.AnneeAcademique)
            .AsQueryable();

        if (actives) q = q.Where(t => t.User.IsActive);

        var list = await q.OrderBy(t => t.User.FullName).ToListAsync();

        return Ok(list.Select(t => EnseignantResponse.From(t) with
        {
            NbEnseignements = t.Affectations
                .Count(a => a.IsActive && a.Enseignement.AnneeAcademique.Statut == StatutsAnnee.Active)
        }));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<EnseignantResponse>> GetOne(int id)
    {
        var t = await db.TeacherProfiles.AsNoTracking()
            .Include(x => x.User)
            .Include(x => x.Affectations).ThenInclude(a => a.Enseignement).ThenInclude(e => e.AnneeAcademique)
            .FirstOrDefaultAsync(x => x.UserId == id);

        if (t is null) return NotFound();

        return Ok(EnseignantResponse.From(t) with
        {
            NbEnseignements = t.Affectations
                .Count(a => a.IsActive && a.Enseignement.AnneeAcademique.Statut == StatutsAnnee.Active)
        });
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<ActionResult<EnseignantResponse>> Update(int id, EnseignantRequest req)
    {
        var t = await db.TeacherProfiles
            .Include(x => x.User)
            .Include(x => x.Affectations).ThenInclude(a => a.Enseignement).ThenInclude(e => e.AnneeAcademique)
            .FirstOrDefaultAsync(x => x.UserId == id);
        if (t is null) return NotFound();

        var statut = req.Statut?.Trim();
        if (statut is not null && statut != "Permanent" && statut != "Vacataire")
            return BadRequest(new { message = "Le statut doit être « Permanent » ou « Vacataire »." });

        var avant = $"{t.Speciality ?? "sans spécialité"} / {t.Statut ?? "statut non défini"}";
        t.Speciality = string.IsNullOrWhiteSpace(req.Specialites) ? null : req.Specialites.Trim();
        t.Statut = statut;
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Modification", nameof(TeacherProfile), id,
            $"Enseignant {t.User.FullName} modifié : {avant} → " +
            $"{t.Speciality ?? "sans spécialité"} / {t.Statut ?? "statut non défini"}");

        return Ok(EnseignantResponse.From(t) with
        {
            NbEnseignements = t.Affectations
                .Count(a => a.IsActive && a.Enseignement.AnneeAcademique.Statut == StatutsAnnee.Active)
        });
    }

    // Surcharges horaires d'un enseignant (PC-05)
    [HttpGet("{id:int}/surcharges")]
    public async Task<ActionResult<object>> GetSurcharges(int id, [FromQuery] int? annee)
    {
        var t = await db.TeacherProfiles.AsNoTracking()
            .Include(x => x.User)
            .FirstOrDefaultAsync(x => x.UserId == id);
        if (t is null) return NotFound();

        var q = db.Affectations.AsNoTracking()
            .Where(a => a.EnseignantId == id && a.IsActive)
            .Include(a => a.Enseignement).ThenInclude(e => e.Matiere)
            .Include(a => a.Enseignement).ThenInclude(e => e.Classe)
            .Include(a => a.Enseignement).ThenInclude(e => e.AnneeAcademique)
            .AsQueryable();

        if (annee.HasValue) q = q.Where(a => a.Enseignement.AnneeAcademiqueId == annee);

        var affectations = await q.ToListAsync();
        const int SeuilHeures = 24;   // volume hebdomadaire maximal raisonnable

        var total = affectations.Sum(a =>
            a.Enseignement.VolumeHoraireCM + a.Enseignement.VolumeHoraireTD + a.Enseignement.VolumeHoraireTP);

        return Ok(new
        {
            enseignant = EnseignantResponse.From(t),
            heuresAffectees = total,
            heuresDisponibles = Math.Max(0, SeuilHeures * 10),   // ordre de grandeur annuel
            enSurcharge = total > SeuilHeures * 10,
            detail = affectations.Select(a => new
            {
                enseignementId = a.EnseignementId,
                matiere = a.Enseignement.Matiere.Intitule,
                classe = a.Enseignement.Classe.Libelle,
                annee = a.Enseignement.AnneeAcademique.Libelle,
                heures = a.Enseignement.VolumeHoraireCM
                       + a.Enseignement.VolumeHoraireTD
                       + a.Enseignement.VolumeHoraireTP
            })
        });
    }
}
