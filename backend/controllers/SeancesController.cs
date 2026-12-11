using Backend.Models;
using Backend.Models.DTOs;
using Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Backend.Controllers;

/// <summary>
/// Module e-TextBook : gestion des séances de cours et de leurs commentaires.
/// Toutes les routes sont protégées par le JWT de l'application principale.
/// La logique métier est portée par <see cref="SeanceService"/>.
/// </summary>
[ApiController]
[Route("api/seances")]
[Authorize]
[Produces("application/json")]
public class SeancesController(SeanceService service) : ControllerBase
{
    /// <summary>Liste les séances visibles par l'utilisateur connecté.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<SeanceResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<SeanceResponse>>> GetAll(
        [FromQuery] FiltreSeances filtre, CancellationToken ct)
    {
        var seances = await service.ListerAsync(filtre, ct);
        return Ok(seances);
    }

    /// <summary>Détail d'une séance avec ses commentaires.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(SeanceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<SeanceResponse>> GetOne(int id, CancellationToken ct)
    {
        try
        {
            return Ok(await service.GetAsync(id, ct));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = ex.Message });
        }
    }

    /// <summary>Crée une séance (Admin, Responsable ou Enseignant).</summary>
    [HttpPost]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Enseignant},{Roles.Responsable}")]
    [ProducesResponseType(typeof(SeanceResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<SeanceResponse>> Create(CreateSeanceDto dto, CancellationToken ct)
    {
        try
        {
            var seance = await service.CreerAsync(dto, ct);
            return CreatedAtAction(nameof(GetOne), new { id = seance.Id }, seance);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }

    /// <summary>Modifie une séance non clôturée et non validée.</summary>
    [HttpPut("{id:int}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Enseignant},{Roles.Responsable}")]
    [ProducesResponseType(typeof(SeanceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SeanceResponse>> Update(int id, UpdateSeanceDto dto, CancellationToken ct)
    {
        try
        {
            return Ok(await service.ModifierAsync(id, dto, ct));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = ex.Message });
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>Supprime une séance (Admin ou Responsable).</summary>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        try
        {
            await service.SupprimerAsync(id, ct);
            return NoContent();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }

    /// <summary>Ajoute un commentaire ; l'auteur est l'utilisateur connecté.</summary>
    [HttpPost("{id:int}/commentaires")]
    [ProducesResponseType(typeof(CommentaireResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CommentaireResponse>> AjouterCommentaire(
        int id, CommentaireDto dto, CancellationToken ct)
    {
        try
        {
            return Ok(await service.AjouterCommentaireAsync(id, dto, ct));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>Clôture une séance (enseignant titulaire, Admin ou Responsable).</summary>
    [HttpPut("{id:int}/cloturer")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Enseignant},{Roles.Responsable}")]
    [ProducesResponseType(typeof(SeanceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<ActionResult<SeanceResponse>> Cloturer(int id, CancellationToken ct) =>
        ExecuterAsync(() => service.CloturerAsync(id, ct));

    /// <summary>Valide une séance clôturée (Admin ou Responsable).</summary>
    [HttpPut("{id:int}/valider")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    [ProducesResponseType(typeof(SeanceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<ActionResult<SeanceResponse>> Valider(int id, CancellationToken ct) =>
        ExecuterAsync(() => service.ValiderAsync(id, ct));

    /// <summary>Rejette une séance clôturée (Admin ou Responsable).</summary>
    [HttpPut("{id:int}/rejeter")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    [ProducesResponseType(typeof(SeanceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<ActionResult<SeanceResponse>> Rejeter(int id, RejectionDto dto, CancellationToken ct) =>
        ExecuterAsync(() => service.RejeterAsync(id, dto, ct));

    /// <summary>Reporte une séance à une autre date/heure (Admin ou Responsable).</summary>
    [HttpPut("{id:int}/reporter")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    [ProducesResponseType(typeof(SeanceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<ActionResult<SeanceResponse>> Reporter(int id, ReportSeanceDto dto, CancellationToken ct) =>
        ExecuterAsync(() => service.ReporterAsync(id, dto, ct));

    /// <summary>Annule une séance (Admin ou Responsable).</summary>
    [HttpPut("{id:int}/annuler")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    [ProducesResponseType(typeof(SeanceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<ActionResult<SeanceResponse>> Annuler(int id, CancellationToken ct) =>
        ExecuterAsync(() => service.AnnulerAsync(id, ct));

    /// <summary>Exécute une action du service qui renvoie une séance et traduit les erreurs en codes HTTP.</summary>
    private async Task<ActionResult<SeanceResponse>> ExecuterAsync(Func<Task<SeanceResponse>> action)
    {
        try
        {
            return Ok(await action());
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = ex.Message });
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
