using Backend.Data;
using Backend.Models;
using Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Backend.Controllers;

// PC-01 à PC-07 : programmation des cours, volumes horaires et affectations.
// Contrat §9.1 : /api/v1/enseignements et /{id}/affectations (e-TextBook, e-Présence).
[ApiController]
[Route("api/v1/enseignements")]
[Authorize]
public class EnseignementsController(ApplicationDbContext db, JournalService journal) : ControllerBase
{
    private const int SeuilHeuresEnseignant = 24;   // PC-05 : alerte de surcharge

    private static IQueryable<Enseignement> Full(ApplicationDbContext context, bool tracking = false)
    {
        var q = context.Enseignements
            .Include(e => e.Matiere)
            .Include(e => e.Classe).ThenInclude(c => c.FiliereRef)
            .Include(e => e.AnneeAcademique)
            .Include(e => e.Periode)
            .Include(e => e.EnseignantResponsable).ThenInclude(t => t.User)
            .Include(e => e.Affectations).ThenInclude(a => a.Enseignant).ThenInclude(t => t.User)
            .Include(e => e.Creneaux)
            .Include(e => e.Ressources);

        return tracking ? q : q.AsNoTracking();
    }

    // ---------- Consultation (CO-01, CO-02) ----------

    [HttpGet]
    public async Task<ActionResult<IEnumerable<EnseignementResponse>>> GetAll(
        [FromQuery] int? annee, [FromQuery] int? classe, [FromQuery] int? filiere,
        [FromQuery] int? enseignant, [FromQuery] int? matiere, [FromQuery] string? q,
        [FromQuery] bool sansAffectation = false, [FromQuery] bool actives = true)
    {
        var query = Full(db).AsQueryable();

        if (actives) query = query.Where(e => e.IsActive);
        if (annee.HasValue) query = query.Where(e => e.AnneeAcademiqueId == annee);
        if (classe.HasValue) query = query.Where(e => e.ClasseId == classe);
        if (filiere.HasValue) query = query.Where(e => e.Classe.FiliereId == filiere);
        if (enseignant.HasValue)
            query = query.Where(e => e.Affectations.Any(a => a.EnseignantId == enseignant && a.IsActive));
        if (matiere.HasValue) query = query.Where(e => e.MatiereId == matiere);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var t = q.Trim();
            query = query.Where(e =>
                e.Matiere.Intitule.Contains(t) || e.Matiere.Code.Contains(t) ||
                e.Classe.Libelle.Contains(t) || e.Classe.Code.Contains(t));
        }
        if (sansAffectation)
            query = query.Where(e => !e.Affectations.Any(a => a.IsActive));

        var list = await query
            .OrderBy(e => e.Classe.Code)
            .ThenBy(e => e.Matiere.Code)
            .ToListAsync();

        return Ok(list.Select(EnseignementResponse.From));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<EnseignementResponse>> GetOne(int id)
    {
        var e = await Full(db).FirstOrDefaultAsync(x => x.Id == id);
        return e is null ? NotFound() : Ok(EnseignementResponse.From(e));
    }

    // Contrat §9.1 : enseignants affectés
    [HttpGet("{id:int}/affectations")]
    public async Task<ActionResult<IEnumerable<AffectationResponse>>> GetAffectations(
        int id, [FromQuery] bool historique = false)
    {
        var e = await db.Enseignements.AsNoTracking()
            .Include(x => x.Affectations).ThenInclude(a => a.Enseignant).ThenInclude(t => t.User)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (e is null) return NotFound();

        var q = e.Affectations.AsQueryable();
        if (!historique) q = q.Where(a => a.IsActive);

        return Ok(q.OrderByDescending(a => a.IsActive)
            .ThenByDescending(a => a.Role == RolesAffectation.Principal)
            .Select(AffectationResponse.From));
    }

    // ---------- Création / modification (PC-01, PC-02) ----------

    [HttpPost]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<ActionResult<EnseignementResponse>> Create(EnseignementRequest req)
    {
        if (Check(req) is { } err) return BadRequest(new { message = err });

        var annee = await db.AnneesAcademiques.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == req.AnneeAcademiqueId);
        if (annee is null) return BadRequest(new { message = "Année académique introuvable." });
        if (annee.Statut == StatutsAnnee.Cloturee)
            return BadRequest(new { message = "Une année clôturée est en lecture seule." });

        if (!await db.Matieres.AnyAsync(m => m.Id == req.MatiereId && m.IsActive))
            return BadRequest(new { message = "Matière introuvable ou inactive." });
        if (!await db.Classes.AnyAsync(c => c.Id == req.ClasseId && c.IsActive))
            return BadRequest(new { message = "Classe introuvable ou inactive." });
        if (req.PeriodeId.HasValue &&
            !await db.Periodes.AnyAsync(p => p.Id == req.PeriodeId && p.AnneeAcademiqueId == req.AnneeAcademiqueId))
            return BadRequest(new { message = "La période sélectionnée n'appartient pas à cette année." });

        var doublon = await db.Enseignements.AnyAsync(e =>
            e.MatiereId == req.MatiereId && e.ClasseId == req.ClasseId &&
            e.AnneeAcademiqueId == req.AnneeAcademiqueId && e.PeriodeId == req.PeriodeId);
        if (doublon)
            return Conflict(new { message = "Cette matière est déjà programmée dans cette classe pour cette période." });

        var enseignement = new Enseignement
        {
            MatiereId = req.MatiereId,
            ClasseId = req.ClasseId,
            AnneeAcademiqueId = req.AnneeAcademiqueId,
            PeriodeId = req.PeriodeId,
            VolumeHoraireCM = req.VolumeHoraireCM,
            VolumeHoraireTD = req.VolumeHoraireTD,
            VolumeHoraireTP = req.VolumeHoraireTP
        };
        db.Enseignements.Add(enseignement);
        await db.SaveChangesAsync();

        var matiere = await db.Matieres.AsNoTracking().FirstAsync(m => m.Id == req.MatiereId);
        var classe = await db.Classes.AsNoTracking().FirstAsync(c => c.Id == req.ClasseId);

        await journal.LogAsync(User, "Création", nameof(Enseignement), enseignement.Id,
            $"Enseignement « {matiere.Intitule} » programmé en « {classe.Libelle} » ({annee.Libelle}) — " +
            $"CM {req.VolumeHoraireCM}h, TD {req.VolumeHoraireTD}h, TP {req.VolumeHoraireTP}h");

        var created = await Full(db, tracking: true).FirstAsync(x => x.Id == enseignement.Id);
        return CreatedAtAction(nameof(GetOne), new { id = enseignement.Id }, EnseignementResponse.From(created));
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<ActionResult<EnseignementResponse>> Update(int id, EnseignementRequest req)
    {
        if (Check(req) is { } err) return BadRequest(new { message = err });

        var enseignement = await db.Enseignements
            .Include(e => e.Matiere)
            .Include(e => e.Classe)
            .Include(e => e.AnneeAcademique)
            .FirstOrDefaultAsync(e => e.Id == id);
        if (enseignement is null) return NotFound();

        if (enseignement.AnneeAcademique.Statut == StatutsAnnee.Cloturee)
            return BadRequest(new { message = "Une année clôturée est en lecture seule." });

        if (!await db.Matieres.AnyAsync(m => m.Id == req.MatiereId && m.IsActive))
            return BadRequest(new { message = "Matière introuvable ou inactive." });
        if (!await db.Classes.AnyAsync(c => c.Id == req.ClasseId && c.IsActive))
            return BadRequest(new { message = "Classe introuvable ou inactive." });
        if (req.PeriodeId.HasValue &&
            !await db.Periodes.AnyAsync(p => p.Id == req.PeriodeId && p.AnneeAcademiqueId == req.AnneeAcademiqueId))
            return BadRequest(new { message = "La période sélectionnée n'appartient pas à cette année." });

        var doublon = await db.Enseignements.AnyAsync(e =>
            e.Id != id && e.MatiereId == req.MatiereId && e.ClasseId == req.ClasseId &&
            e.AnneeAcademiqueId == req.AnneeAcademiqueId && e.PeriodeId == req.PeriodeId);
        if (doublon)
            return Conflict(new { message = "Cette matière est déjà programmée dans cette classe pour cette période." });

        var avant = $"CM {enseignement.VolumeHoraireCM}h, TD {enseignement.VolumeHoraireTD}h, TP {enseignement.VolumeHoraireTP}h";
        enseignement.MatiereId = req.MatiereId;
        enseignement.ClasseId = req.ClasseId;
        enseignement.AnneeAcademiqueId = req.AnneeAcademiqueId;
        enseignement.PeriodeId = req.PeriodeId;
        enseignement.VolumeHoraireCM = req.VolumeHoraireCM;
        enseignement.VolumeHoraireTD = req.VolumeHoraireTD;
        enseignement.VolumeHoraireTP = req.VolumeHoraireTP;
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Modification", nameof(Enseignement), id,
            $"Enseignement modifié ({enseignement.Matiere.Code} / {enseignement.Classe.Code}) : {avant} → " +
            $"CM {req.VolumeHoraireCM}h, TD {req.VolumeHoraireTD}h, TP {req.VolumeHoraireTP}h");

        var updated = await Full(db, tracking: true).FirstAsync(x => x.Id == id);
        return Ok(EnseignementResponse.From(updated));
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<IActionResult> Delete(int id)
    {
        var enseignement = await db.Enseignements
            .Include(e => e.Matiere)
            .Include(e => e.Classe)
            .Include(e => e.AnneeAcademique)
            .Include(e => e.Creneaux)
            .FirstOrDefaultAsync(e => e.Id == id);
        if (enseignement is null) return NotFound();

        if (enseignement.AnneeAcademique.Statut == StatutsAnnee.Cloturee)
            return BadRequest(new { message = "Une année clôturée est en lecture seule." });

        if (enseignement.Creneaux.Count > 0)
            return BadRequest(new { message =
                $"Impossible de supprimer : {enseignement.Creneaux.Count} créneau(x) d'emploi du temps y sont rattachés." });

        db.Enseignements.Remove(enseignement);
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Suppression", nameof(Enseignement), id,
            $"Enseignement « {enseignement.Matiere.Intitule} » / « {enseignement.Classe.Libelle} » supprimé");

        return NoContent();
    }

    // ---------- Affectations (PC-03 à PC-05, RG-12) ----------

    [HttpPost("{id:int}/affectations")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<ActionResult<object>> AddAffectation(int id, AffectationRequest req)
    {
        var enseignement = await db.Enseignements
            .Include(e => e.AnneeAcademique)
            .Include(e => e.Matiere)
            .Include(e => e.Classe)
            .FirstOrDefaultAsync(e => e.Id == id);
        if (enseignement is null) return NotFound();

        if (enseignement.AnneeAcademique.Statut == StatutsAnnee.Cloturee)
            return BadRequest(new { message = "Une année clôturée est en lecture seule." });

        var role = req.Role?.Trim();
        if (role != RolesAffectation.Principal && role != RolesAffectation.Remplacant)
            return BadRequest(new { message = "Le rôle doit être « Principal » ou « Remplacant »." });

        var enseignant = await db.TeacherProfiles.AsNoTracking()
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.UserId == req.EnseignantId);
        if (enseignant is null || !enseignant.User.IsActive)
            return BadRequest(new { message = "Enseignant introuvable ou inactif." });

        if (await db.Affectations.AnyAsync(a =>
                a.EnseignementId == id && a.EnseignantId == req.EnseignantId && a.IsActive))
            return Conflict(new { message = $"{enseignant.User.FullName} est déjà affecté à cet enseignement." });

        var affectation = new Affectation
        {
            EnseignementId = id,
            EnseignantId = req.EnseignantId,
            Role = role
        };
        db.Affectations.Add(affectation);

        if (role == RolesAffectation.Principal && enseignement.EnseignantResponsableId is null)
            enseignement.EnseignantResponsableId = req.EnseignantId;

        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Affectation", nameof(Affectation), affectation.Id,
            $"{enseignant.User.FullName} affecté en {role.ToLower()} à « {enseignement.Matiere.Intitule} » " +
            $"({enseignement.Classe.Libelle})");

        // PC-05 : détection de surcharge horaire
        var heures = await db.Affectations.AsNoTracking()
            .Where(a => a.EnseignantId == req.EnseignantId && a.IsActive)
            .Select(a => a.Enseignement.VolumeHoraireCM + a.Enseignement.VolumeHoraireTD + a.Enseignement.VolumeHoraireTP)
            .SumAsync();

        string? avertissement = null;
        if (heures > SeuilHeuresEnseignant * 10)
            avertissement = $"{enseignant.User.FullName} atteint {heures}h cumulées : surcharge horaire détectée (PC-05).";

        var created = await db.Affectations.AsNoTracking()
            .Include(a => a.Enseignant).ThenInclude(t => t.User)
            .FirstAsync(a => a.Id == affectation.Id);

        return Ok(new { affectation = AffectationResponse.From(created), avertissement });
    }

    [HttpPut("affectations/{affectationId:int}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<ActionResult<AffectationResponse>> UpdateAffectation(int affectationId, AffectationRequest req)
    {
        var affectation = await db.Affectations
            .Include(a => a.Enseignement).ThenInclude(e => e.AnneeAcademique)
            .Include(a => a.Enseignant).ThenInclude(t => t.User)
            .FirstOrDefaultAsync(a => a.Id == affectationId);
        if (affectation is null) return NotFound();

        if (affectation.Enseignement.AnneeAcademique.Statut == StatutsAnnee.Cloturee)
            return BadRequest(new { message = "Une année clôturée est en lecture seule." });

        if (!affectation.IsActive)
            return BadRequest(new { message = "Cette affectation est clôturée (historique)." });

        var role = req.Role?.Trim();
        if (role != RolesAffectation.Principal && role != RolesAffectation.Remplacant)
            return BadRequest(new { message = "Le rôle doit être « Principal » ou « Remplacant »." });

        var avant = affectation.Role;
        affectation.Role = role;

        if (role == RolesAffectation.Principal)
            affectation.Enseignement.EnseignantResponsableId = affectation.EnseignantId;
        else if (affectation.Enseignement.EnseignantResponsableId == affectation.EnseignantId)
            affectation.Enseignement.EnseignantResponsableId = null;

        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Modification d'affectation", nameof(Affectation), affectationId,
            $"Rôle de {affectation.Enseignant.User.FullName} modifié : {avant} → {role}");

        return Ok(AffectationResponse.From(affectation));
    }

    [HttpDelete("affectations/{affectationId:int}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<IActionResult> RemoveAffectation(int affectationId)
    {
        var affectation = await db.Affectations
            .Include(a => a.Enseignement).ThenInclude(e => e.AnneeAcademique)
            .Include(a => a.Enseignement).ThenInclude(e => e.Matiere)
            .Include(a => a.Enseignant).ThenInclude(t => t.User)
            .FirstOrDefaultAsync(a => a.Id == affectationId);
        if (affectation is null) return NotFound();

        if (affectation.Enseignement.AnneeAcademique.Statut == StatutsAnnee.Cloturee)
            return BadRequest(new { message = "Une année clôturée est en lecture seule." });

        if (!affectation.IsActive)
            return BadRequest(new { message = "Cette affectation est déjà clôturée." });

        // PC-04 : retrait avec historique (jamais de suppression physique)
        affectation.IsActive = false;
        affectation.DateFin = DateTime.UtcNow;

        if (affectation.Enseignement.EnseignantResponsableId == affectation.EnseignantId)
        {
            var remplaçant = await db.Affectations.AsNoTracking()
                .Where(a => a.EnseignementId == affectation.EnseignementId &&
                            a.IsActive && a.Id != affectationId)
                .OrderByDescending(a => a.Role == RolesAffectation.Principal)
                .Select(a => (int?)a.EnseignantId)
                .FirstOrDefaultAsync();
            affectation.Enseignement.EnseignantResponsableId = remplaçant;
        }

        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Retrait d'affectation", nameof(Affectation), affectationId,
            $"{affectation.Enseignant.User.FullName} retiré de « {affectation.Enseignement.Matiere.Intitule} » " +
            "(affectation clôturée, historique conservé)");

        return NoContent();
    }

    // ---------- Duplication d'année (PC-06) ----------

    [HttpPost("dupliquer")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<ActionResult<object>> Dupliquer([FromQuery] int source, [FromQuery] int cible)
    {
        if (source == cible)
            return BadRequest(new { message = "L'année source et l'année cible doivent être différentes." });

        var src = await db.AnneesAcademiques.AsNoTracking().Include(a => a.Periodes)
            .FirstOrDefaultAsync(a => a.Id == source);
        var dst = await db.AnneesAcademiques.AsNoTracking().Include(a => a.Periodes)
            .FirstOrDefaultAsync(a => a.Id == cible);
        if (src is null || dst is null) return NotFound(new { message = "Année introuvable." });
        if (dst.Statut == StatutsAnnee.Cloturee)
            return BadRequest(new { message = "L'année cible est clôturée (lecture seule)." });

        var sources = await db.Enseignements.AsNoTracking()
            .Where(e => e.AnneeAcademiqueId == source && e.IsActive)
            .Include(e => e.Matiere)
            .Include(e => e.Classe)
            .Include(e => e.Periode)
            .ToListAsync();

        var existants = await db.Enseignements.AsNoTracking()
            .Where(e => e.AnneeAcademiqueId == cible)
            .Select(e => new { e.MatiereId, e.ClasseId, e.PeriodeId })
            .ToListAsync();

        int copies = 0, sautes = 0;
        foreach (var e in sources)
        {
            // Correspondance des périodes par libellé dans l'année cible
            var periodeCible = e.Periode is null
                ? null
                : dst.Periodes.FirstOrDefault(p =>
                    p.Libelle.ToLower() == e.Periode.Libelle.ToLower());

            if (e.Periode is not null && periodeCible is null) { sautes++; continue; }

            var existe = existants.Any(x =>
                x.MatiereId == e.MatiereId && x.ClasseId == e.ClasseId &&
                (e.PeriodeId is null ? x.PeriodeId is null : x.PeriodeId == periodeCible!.Id));
            if (existe) { sautes++; continue; }

            db.Enseignements.Add(new Enseignement
            {
                MatiereId = e.MatiereId,
                ClasseId = e.ClasseId,
                AnneeAcademiqueId = cible,
                PeriodeId = periodeCible?.Id,
                VolumeHoraireCM = e.VolumeHoraireCM,
                VolumeHoraireTD = e.VolumeHoraireTD,
                VolumeHoraireTP = e.VolumeHoraireTP
            });
            copies++;
        }

        if (copies == 0)
            return Ok(new { copies = 0, sautes, message = "Rien à dupliquer : tout existe déjà dans l'année cible." });

        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Duplication", nameof(Enseignement), cible,
            $"Programmation dupliquée de « {src.Libelle} » vers « {dst.Libelle} » : {copies} enseignement(s) copié(s), {sautes} ignoré(s)");

        return Ok(new { copies, sautes });
    }

    private static string? Check(EnseignementRequest req)
    {
        if (req.VolumeHoraireCM < 0 || req.VolumeHoraireTD < 0 || req.VolumeHoraireTP < 0)
            return "Les volumes horaires ne peuvent pas être négatifs.";
        if (req.VolumeHoraireCM + req.VolumeHoraireTD + req.VolumeHoraireTP == 0)
            return "Au moins un volume horaire (CM, TD ou TP) doit être supérieur à 0.";
        return null;
    }
}
