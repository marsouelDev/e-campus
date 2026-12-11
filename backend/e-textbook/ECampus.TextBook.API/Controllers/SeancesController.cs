using ECampus.TextBook.API.DTOs;
using ECampus.TextBook.API.Filters;
using ECampus.TextBook.Domain.Entities;
using ECampus.TextBook.Domain.Enums;
using ECampus.TextBook.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ECampus.TextBook.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SeancesController : ControllerBase
{
    private readonly ECampusTextBookDbContext _context;

    public SeancesController(ECampusTextBookDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Seance>>> GetAllSeances()
    {
        var seances = await _context.Seances
            .Include(s => s.Commentaires)
            .OrderByDescending(s => s.Date)
            .ToListAsync();
        return Ok(seances);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<Seance>> GetSeanceById(Guid id)
    {
        var seance = await _context.Seances
            .Include(s => s.Commentaires)
            .FirstOrDefaultAsync(s => s.Id == id);

        if (seance == null)
            return NotFound(new { message = $"Séance avec l'ID {id} non trouvée." });

        return Ok(seance);
    }

    [HttpPost]
    [AuthorizeRole("Enseignant", "ResponsableAcademique")]
    public async Task<ActionResult<Seance>> CreateSeance([FromBody] CreateSeanceDto dto)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var seance = new Seance
        {
            Date = dto.Date,
            HeureDebut = dto.HeureDebut,
            HeureFin = dto.HeureFin,
            Contenu = dto.Contenu,
            TravailDonne = dto.TravailDonne,
            MatiereId = dto.MatiereId,
            ClasseId = dto.ClasseId,
            EnseignantId = dto.EnseignantId,
            Statut = StatutSeance.Programmee
        };

        _context.Seances.Add(seance);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetSeanceById), new { id = seance.Id }, seance);
    }

    [HttpPut("{id}")]
    [AuthorizeRole("Enseignant", "ResponsableAcademique")]
    public async Task<IActionResult> UpdateSeance(Guid id, [FromBody] UpdateSeanceDto dto)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var seance = await _context.Seances.FindAsync(id);

        if (seance == null)
            return NotFound(new { message = $"Séance avec l'ID {id} non trouvée." });

        if (seance.Statut == StatutSeance.Cloturee || seance.Statut == StatutSeance.Validee)
            return BadRequest(new { message = "Une séance clôturée ou validée ne peut plus être modifiée." });

        seance.Date = dto.Date;
        seance.HeureDebut = dto.HeureDebut;
        seance.HeureFin = dto.HeureFin;
        seance.Contenu = dto.Contenu;
        seance.TravailDonne = dto.TravailDonne;
        seance.MatiereId = dto.MatiereId;
        seance.ClasseId = dto.ClasseId;
        seance.EnseignantId = dto.EnseignantId;

        seance.MarquerCommeModifiee();

        await _context.SaveChangesAsync();

        return Ok(seance);
    }

    [HttpDelete("{id}")]
    [AuthorizeRole("ResponsableAcademique")]
    public async Task<IActionResult> DeleteSeance(Guid id)
    {
        var seance = await _context.Seances.FindAsync(id);

        if (seance == null)
            return NotFound(new { message = $"Séance avec l'ID {id} non trouvée." });

        _context.Seances.Remove(seance);
        await _context.SaveChangesAsync();

        return Ok(new { message = "Séance supprimée avec succès." });
    }

    [HttpPost("{id}/commentaires")]
    public async Task<ActionResult<Commentaire>> AjouterCommentaire(Guid id, [FromBody] CommentaireDto dto)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var seance = await _context.Seances
            .Include(s => s.Commentaires)
            .FirstOrDefaultAsync(s => s.Id == id);

        if (seance == null)
            return NotFound(new { message = $"Séance avec l'ID {id} non trouvée." });

        if (seance.Statut == StatutSeance.Cloturee)
            return BadRequest(new { message = "Cette séance est déjà clôturée." });

        var commentaire = new Commentaire
        {
            Contenu = dto.Contenu,
            SeanceId = id,
            AuteurId = dto.AuteurId,
            DatePublication = DateTime.UtcNow
        };

        _context.Commentaires.Add(commentaire);
        seance.Statut = StatutSeance.Cloturee;

        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetSeanceById), new { id }, commentaire);
    }

    [HttpPut("{id}/valider")]
    [AuthorizeRole("ResponsableAcademique")]
    public async Task<IActionResult> ValiderSeance(Guid id)
    {
        var seance = await _context.Seances.FindAsync(id);

        if (seance == null)
            return NotFound(new { message = $"Séance avec l'ID {id} non trouvée." });

        if (seance.Statut != StatutSeance.Cloturee)
            return BadRequest(new { message = "Seules les séances clôturées peuvent être validées." });

        seance.Statut = StatutSeance.Validee;
        seance.MarquerCommeModifiee();

        await _context.SaveChangesAsync();

        return Ok(seance);
    }

    [HttpPut("{id}/rejeter")]
    [AuthorizeRole("ResponsableAcademique")]
    public async Task<IActionResult> RejeterSeance(Guid id, [FromBody] RejectionDto dto)
    {
        var seance = await _context.Seances.FindAsync(id);

        if (seance == null)
            return NotFound(new { message = $"Séance avec l'ID {id} non trouvée." });

        if (seance.Statut != StatutSeance.Cloturee)
            return BadRequest(new { message = "Seules les séances clôturées peuvent être rejetées." });

        seance.Statut = StatutSeance.Rejetee;
        seance.TravailDonne += $" [Rejetée: {dto.Motif}]";
        seance.MarquerCommeModifiee();

        await _context.SaveChangesAsync();

        return Ok(seance);
    }

    [HttpPut("{id}/reporter")]
    [AuthorizeRole("ResponsableAcademique")]
    public async Task<IActionResult> ReporterSeance(Guid id, [FromBody] ReportSeanceDto dto)
    {
        var seance = await _context.Seances.FindAsync(id);

        if (seance == null)
            return NotFound(new { message = $"Séance avec l'ID {id} non trouvée." });

        if (seance.Statut == StatutSeance.Validee)
            return BadRequest(new { message = "Une séance validée ne peut pas être reportée." });

        seance.Date = dto.NouvelleDate;
        seance.HeureDebut = dto.NouvelleHeureDebut;
        seance.HeureFin = dto.NouvelleHeureFin;
        seance.Statut = StatutSeance.Reportee;
        seance.MarquerCommeModifiee();

        await _context.SaveChangesAsync();

        return Ok(seance);
    }

    [HttpPut("{id}/annuler")]
    [AuthorizeRole("ResponsableAcademique")]
    public async Task<IActionResult> AnnulerSeance(Guid id)
    {
        var seance = await _context.Seances.FindAsync(id);

        if (seance == null)
            return NotFound(new { message = $"Séance avec l'ID {id} non trouvée." });

        if (seance.Statut == StatutSeance.Validee)
            return BadRequest(new { message = "Une séance validée ne peut pas être annulée." });

        seance.Statut = StatutSeance.Annulee;
        seance.MarquerCommeModifiee();

        await _context.SaveChangesAsync();

        return Ok(seance);
    }
}