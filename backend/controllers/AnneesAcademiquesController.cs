using Backend.Data;
using Backend.Models;
using Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Backend.Controllers;

// API v1 des années académiques — contrat exposé aux modules e-TextBook,
// e-Présence et e-Babillard (CDC §9.1). L'authentification vient de e-Babillard (JWT).
[ApiController]
[Route("api/v1/annees-academiques")]
[Authorize]
public class AnneesAcademiquesController(
    ApplicationDbContext db,
    JournalService journal) : ControllerBase
{

    private static bool EstCloturee(AnneeAcademique a) => a.Statut == StatutsAnnee.Cloturee;

    private string? CheckDates(DateOnly debut, DateOnly fin) =>
        debut > fin
            ? "La date de début doit précéder la date de fin."
            : null;

    // ---------- Consultation ----------

    [HttpGet]
    public async Task<ActionResult<IEnumerable<AnneeResponse>>> GetAll()
    {
        var annees = await db.AnneesAcademiques
            .AsNoTracking()
            .Include(a => a.Periodes)
            .OrderByDescending(a => a.DateDebut)
            .ToListAsync();

        return Ok(annees.Select(AnneeResponse.From));
    }

    [HttpGet("active")]
    public async Task<ActionResult<AnneeResponse>> GetActive()
    {
        var annee = await db.AnneesAcademiques
            .AsNoTracking()
            .Include(a => a.Periodes)
            .FirstOrDefaultAsync(a => a.Statut == StatutsAnnee.Active);

        return annee is null ? NotFound(new { message = "Aucune année académique n'est active." })
                             : Ok(AnneeResponse.From(annee));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<AnneeResponse>> GetOne(int id)
    {
        var annee = await db.AnneesAcademiques
            .AsNoTracking()
            .Include(a => a.Periodes)
            .FirstOrDefaultAsync(a => a.Id == id);

        return annee is null ? NotFound() : Ok(AnneeResponse.From(annee));
    }

    // ---------- Création / modification ----------

    [HttpPost]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<ActionResult<AnneeResponse>> Create(AnneeRequest req)
    {

        var libelle = req.Libelle?.Trim() ?? "";
        if (libelle.Length == 0)
            return BadRequest(new { message = "Le libellé est requis." });

        if (CheckDates(req.DateDebut, req.DateFin) is { } err)
            return BadRequest(new { message = err });

        var exists = await db.AnneesAcademiques
            .AnyAsync(a => a.Libelle.ToLower() == libelle.ToLower());
        if (exists)
            return Conflict(new { message = $"Une année « {libelle} » existe déjà." });

        var annee = new AnneeAcademique
        {
            Libelle = libelle,
            DateDebut = req.DateDebut,
            DateFin = req.DateFin
        };
        db.AnneesAcademiques.Add(annee);
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Création", nameof(AnneeAcademique), annee.Id,
            $"Année « {annee.Libelle} » créée ({annee.DateDebut:dd/MM/yyyy} → {annee.DateFin:dd/MM/yyyy})");

        return CreatedAtAction(nameof(GetOne), new { id = annee.Id }, AnneeResponse.From(annee));
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<ActionResult<AnneeResponse>> Update(int id, AnneeRequest req)
    {

        var annee = await db.AnneesAcademiques
            .Include(a => a.Periodes)
            .FirstOrDefaultAsync(a => a.Id == id);
        if (annee is null) return NotFound();

        // RG-10 : une année clôturée est en lecture seule (EA-02)
        if (EstCloturee(annee))
            return BadRequest(new { message = "Une année académique clôturée est en lecture seule." });

        var libelle = req.Libelle?.Trim() ?? "";
        if (libelle.Length == 0)
            return BadRequest(new { message = "Le libellé est requis." });

        if (CheckDates(req.DateDebut, req.DateFin) is { } err)
            return BadRequest(new { message = err });

        var duplicate = await db.AnneesAcademiques
            .AnyAsync(a => a.Id != id && a.Libelle.ToLower() == libelle.ToLower());
        if (duplicate)
            return Conflict(new { message = $"Une année « {libelle} » existe déjà." });

        // Les périodes existantes doivent rester dans la nouvelle plage de dates
        if (annee.Periodes.Any(p => p.DateDebut < req.DateDebut || p.DateFin > req.DateFin))
            return BadRequest(new { message =
                "Impossible : des périodes sortiraient de la nouvelle plage de dates. Modifiez d'abord les périodes." });

        var avant = $"{annee.Libelle} ({annee.DateDebut:dd/MM/yyyy} → {annee.DateFin:dd/MM/yyyy})";
        annee.Libelle = libelle;
        annee.DateDebut = req.DateDebut;
        annee.DateFin = req.DateFin;
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Modification", nameof(AnneeAcademique), annee.Id,
            $"Année modifiée : {avant} → {annee.Libelle} ({annee.DateDebut:dd/MM/yyyy} → {annee.DateFin:dd/MM/yyyy})");

        return Ok(AnneeResponse.From(annee));
    }

    // ---------- Cycle de vie ----------

    [HttpPost("{id:int}/activer")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<ActionResult<AnneeResponse>> Activer(int id)
    {

        var annee = await db.AnneesAcademiques
            .Include(a => a.Periodes)
            .FirstOrDefaultAsync(a => a.Id == id);
        if (annee is null) return NotFound();

        if (EstCloturee(annee))
            return BadRequest(new { message = "Une année clôturée ne peut plus être activée." });

        if (annee.Statut == StatutsAnnee.Active)
            return Ok(AnneeResponse.From(annee));   // déjà active : sans effet

        // RG-01 : une seule année active à la fois
        var actives = await db.AnneesAcademiques
            .Where(a => a.Statut == StatutsAnnee.Active && a.Id != id)
            .ToListAsync();
        foreach (var a in actives)
            a.Statut = StatutsAnnee.Brouillon;

        annee.Statut = StatutsAnnee.Active;
        await db.SaveChangesAsync();

        var details = actives.Count > 0
            ? $"Année « {annee.Libelle} » activée (ancienne année active : « {actives[0].Libelle} » replacée en brouillon)"
            : $"Année « {annee.Libelle} » activée";
        await journal.LogAsync(User, "Activation", nameof(AnneeAcademique), annee.Id, details);

        return Ok(AnneeResponse.From(annee));
    }

    [HttpPost("{id:int}/cloturer")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<ActionResult<AnneeResponse>> Cloturer(int id)
    {

        var annee = await db.AnneesAcademiques
            .Include(a => a.Periodes)
            .FirstOrDefaultAsync(a => a.Id == id);
        if (annee is null) return NotFound();

        if (EstCloturee(annee))
            return BadRequest(new { message = "Cette année académique est déjà clôturée." });

        annee.Statut = StatutsAnnee.Cloturee;
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Clôture", nameof(AnneeAcademique), annee.Id,
            $"Année « {annee.Libelle} » clôturée : passage en lecture seule");

        return Ok(AnneeResponse.From(annee));
    }

    // ---------- Périodes (semestres / trimestres) ----------

    [HttpPost("{id:int}/periodes")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<ActionResult<AnneeResponse>> AddPeriode(int id, PeriodeRequest req)
    {

        var annee = await db.AnneesAcademiques
            .Include(a => a.Periodes)
            .FirstOrDefaultAsync(a => a.Id == id);
        if (annee is null) return NotFound();

        if (EstCloturee(annee))
            return BadRequest(new { message = "Une année clôturée est en lecture seule." });

        if (CheckDates(req.DateDebut, req.DateFin) is { } err)
            return BadRequest(new { message = err });

        var libelle = req.Libelle?.Trim() ?? "";
        if (libelle.Length == 0)
            return BadRequest(new { message = "Le libellé de la période est requis." });

        if (req.DateDebut < annee.DateDebut || req.DateFin > annee.DateFin)
            return BadRequest(new { message =
                $"La période doit être comprise dans l'année ({annee.DateDebut:dd/MM/yyyy} → {annee.DateFin:dd/MM/yyyy})." });

        if (annee.Periodes.Any(p => p.Libelle.ToLower() == libelle.ToLower()))
            return Conflict(new { message = $"La période « {libelle} » existe déjà pour cette année." });

        annee.Periodes.Add(new Periode
        {
            Libelle = libelle,
            DateDebut = req.DateDebut,
            DateFin = req.DateFin
        });
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Ajout de période", nameof(Periode), annee.Id,
            $"Période « {libelle} » ajoutée à l'année « {annee.Libelle} »");

        return Ok(AnneeResponse.From(annee));
    }

    [HttpPut("periodes/{id:int}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<ActionResult<AnneeResponse>> UpdatePeriode(int id, PeriodeRequest req)
    {

        var periode = await db.Periodes
            .Include(p => p.AnneeAcademique)
            .ThenInclude(a => a.Periodes)
            .FirstOrDefaultAsync(p => p.Id == id);
        if (periode is null) return NotFound();

        var annee = periode.AnneeAcademique;
        if (EstCloturee(annee))
            return BadRequest(new { message = "Une année clôturée est en lecture seule." });

        if (CheckDates(req.DateDebut, req.DateFin) is { } err)
            return BadRequest(new { message = err });

        var libelle = req.Libelle?.Trim() ?? "";
        if (libelle.Length == 0)
            return BadRequest(new { message = "Le libellé de la période est requis." });

        if (req.DateDebut < annee.DateDebut || req.DateFin > annee.DateFin)
            return BadRequest(new { message =
                $"La période doit être comprise dans l'année ({annee.DateDebut:dd/MM/yyyy} → {annee.DateFin:dd/MM/yyyy})." });

        if (annee.Periodes.Any(p => p.Id != id && p.Libelle.ToLower() == libelle.ToLower()))
            return Conflict(new { message = $"La période « {libelle} » existe déjà pour cette année." });

        var avant = $"{periode.Libelle} ({periode.DateDebut:dd/MM/yyyy} → {periode.DateFin:dd/MM/yyyy})";
        periode.Libelle = libelle;
        periode.DateDebut = req.DateDebut;
        periode.DateFin = req.DateFin;
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Modification de période", nameof(Periode), periode.Id,
            $"Période de l'année « {annee.Libelle} » modifiée : {avant} → {libelle} ({req.DateDebut:dd/MM/yyyy} → {req.DateFin:dd/MM/yyyy})");

        return Ok(AnneeResponse.From(annee));
    }

    [HttpDelete("periodes/{id:int}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<ActionResult<AnneeResponse>> DeletePeriode(int id)
    {

        var periode = await db.Periodes
            .Include(p => p.AnneeAcademique)
            .ThenInclude(a => a.Periodes)
            .FirstOrDefaultAsync(p => p.Id == id);
        if (periode is null) return NotFound();

        var annee = periode.AnneeAcademique;
        if (EstCloturee(annee))
            return BadRequest(new { message = "Une année clôturée est en lecture seule." });

        var libelle = periode.Libelle;
        db.Periodes.Remove(periode);
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Suppression de période", nameof(Periode), id,
            $"Période « {libelle} » supprimée de l'année « {annee.Libelle} »");

        return Ok(AnneeResponse.From(annee));
    }
}
