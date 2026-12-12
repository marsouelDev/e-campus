using Backend.Data;
using Backend.Models;
using Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Backend.Controllers;

// ET-04 : signalisation des indisponibilités des enseignants
// (période, motif) et consultation des créneaux impactés (CU-A07).
[ApiController]
[Route("api/v1/indisponibilites")]
[Authorize]
public class IndisponibilitesController(ApplicationDbContext db, JournalService journal) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IEnumerable<IndisponibiliteResponse>>> GetAll(
        [FromQuery] int? enseignant, [FromQuery] string? statut)
    {
        var q = db.Indisponibilites.AsNoTracking()
            .Include(i => i.Enseignant).ThenInclude(t => t.User)
            .AsQueryable();

        if (enseignant.HasValue) q = q.Where(i => i.EnseignantId == enseignant);
        if (!string.IsNullOrWhiteSpace(statut)) q = q.Where(i => i.Statut == statut);

        var list = await q.OrderByDescending(i => i.CreeLe).ToListAsync();

        // Nombre de créneaux hebdomadaires impactés
        var result = new List<IndisponibiliteResponse>();
        foreach (var i in list)
        {
            var nb = await db.Creneaux.AsNoTracking()
                .CountAsync(c => db.Affectations.Any(a =>
                    a.EnseignementId == c.EnseignementId &&
                    a.EnseignantId == i.EnseignantId && a.IsActive));
            result.Add(IndisponibiliteResponse.From(i, nb));
        }

        return Ok(result);
    }

    // Créneaux impactés par une indisponibilité (CU-A07, étape 2)
    [HttpGet("{id:int}/creneaux")]
    public async Task<ActionResult<IEnumerable<CreneauResponse>>> GetCreneauxImpactes(int id)
    {
        var indispo = await db.Indisponibilites.AsNoTracking()
            .Include(i => i.Enseignant).ThenInclude(t => t.User)
            .FirstOrDefaultAsync(i => i.Id == id);
        if (indispo is null) return NotFound();

        var enseignantIds = await db.Affectations.AsNoTracking()
            .Where(a => a.EnseignantId == indispo.EnseignantId && a.IsActive)
            .Select(a => a.EnseignementId)
            .ToListAsync();

        var creneaux = await db.Creneaux.AsNoTracking()
            .Include(c => c.Enseignement).ThenInclude(e => e.Matiere)
            .Include(c => c.Enseignement).ThenInclude(e => e.AnneeAcademique)
            .Include(c => c.Enseignement).ThenInclude(e => e.Affectations)
                .ThenInclude(a => a.Enseignant).ThenInclude(t => t.User)
            .Include(c => c.Classe)
            .Include(c => c.Salle)
            .Where(c => enseignantIds.Contains(c.EnseignementId))
            .ToListAsync();

        // Le créneau hebdomadaire est impacté si son jour tombe dans la période
        // de l'indisponibilité (on considère la semaine de l'année active).
        var impactes = creneaux.Where(c =>
        {
            var jourSemaine = DayOfWeek.Monday + Array.IndexOf(JoursSemaine.All, c.Jour);
            return PeriodeCouvreJour(indispo, jourSemaine);
        }).ToList();

        return Ok(impactes.Select(CreneauResponse.From));
    }

    [HttpPost]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable},{Roles.Enseignant}")]
    public async Task<ActionResult<IndisponibiliteResponse>> Create(IndisponibiliteRequest req)
    {
        if (req.DateFin < req.DateDebut)
            return BadRequest(new { message = "La date de fin doit être après la date de début." });
        if (string.IsNullOrWhiteSpace(req.Motif))
            return BadRequest(new { message = "Le motif est requis." });

        var enseignant = await db.TeacherProfiles.AsNoTracking()
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.UserId == req.EnseignantId);
        if (enseignant is null || !enseignant.User.IsActive)
            return BadRequest(new { message = "Enseignant introuvable ou inactif." });

        // Un enseignant ne signale que sa propre indisponibilité (ou un admin/responsable)
        var uid = int.TryParse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out var u) ? u : 0;
        var role = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
        if (role == Roles.Enseignant && uid != req.EnseignantId)
            return Forbid();

        var indispo = new Indisponibilite
        {
            EnseignantId = req.EnseignantId,
            DateDebut = req.DateDebut,
            DateFin = req.DateFin,
            Motif = req.Motif.Trim()
        };
        db.Indisponibilites.Add(indispo);
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Création", nameof(Indisponibilite), indispo.Id,
            $"Indisponibilité de {enseignant.User.FullName} du {req.DateDebut:dd/MM/yyyy} au " +
            $"{req.DateFin:dd/MM/yyyy} — motif : {req.Motif.Trim()}");

        var created = await db.Indisponibilites.AsNoTracking()
            .Include(i => i.Enseignant).ThenInclude(t => t.User)
            .FirstAsync(i => i.Id == indispo.Id);

        return Ok(IndisponibiliteResponse.From(created));
    }

    // Clôture d'une indisponibilité après traitement (CU-A07)
    [HttpPost("{id:int}/traiter")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<ActionResult<IndisponibiliteResponse>> Traiter(int id)
    {
        var indispo = await db.Indisponibilites
            .Include(i => i.Enseignant).ThenInclude(t => t.User)
            .FirstOrDefaultAsync(i => i.Id == id);
        if (indispo is null) return NotFound();

        if (indispo.Statut == "Traitee")
            return BadRequest(new { message = "Cette indisponibilité est déjà traitée." });

        indispo.Statut = "Traitee";
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Traitement", nameof(Indisponibilite), id,
            $"Indisponibilité de {indispo.Enseignant.User.FullName} traitée (ajustements effectués)");

        return Ok(IndisponibiliteResponse.From(indispo));
    }

    private static bool PeriodeCouvreJour(Indisponibilite i, DayOfWeek jour)
    {
        // Indisponibilité sur plusieurs jours : on considère qu'elle couvre
        // les jours de la semaine entre les deux dates (plage de 7 jours max).
        var span = i.DateFin.DayNumber - i.DateDebut.DayNumber;
        return span >= 6 || i.DateDebut.DayOfWeek <= jour && jour <= i.DateFin.DayOfWeek;
    }
}
