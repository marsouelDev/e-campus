using Backend.Models;
using Backend.Models.DTOs;
using Backend.Models.Enums;
using Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;

namespace Backend.Controllers;


[ApiController]
[Route("api/publications")]
[Authorize]
[Produces("application/json")]
public class PublicationsController(PublicationService service) : ControllerBase
{

    [HttpGet]
    [ProducesResponseType(typeof(ResultatPagine<PublicationListeDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ResultatPagine<PublicationListeDto>>> Lister(
        [FromQuery] FiltrePublications filtre, CancellationToken ct)
    {
        var resultat = await service.ListerAsync(filtre, ct);
        return Ok(resultat);
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(PublicationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PublicationDto>> Detail(int id, CancellationToken ct)
    {
        try
        {
            var publication = await service.GetAsync(id, ct);
            return Ok(publication);
        }
        catch (KeyNotFoundException)
        {
            return NotFound(new { message = "Publication introuvable." });
        }
    }


    [HttpPost]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Enseignant},{Roles.Responsable}")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(12 * 1024 * 1024)]
    [ProducesResponseType(typeof(PublicationDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PublicationDto>> Creer(
        [FromForm] string Titre,
        [FromForm] string Description,
        [FromForm] DateTime? DatePublication = null,
        [FromForm] DateTime? DateExpiration = null,
        [FromForm] string? CiblageJson = null,
        [FromForm] bool EnBrouillon = false,
        [FromForm] List<IFormFile>? fichiers = null,
        CancellationToken ct = default)
    {
        //  Validation des champs obligatoires 
        if (string.IsNullOrWhiteSpace(Titre))
            return BadRequest(new { message = "Le titre est requis." });

        if (string.IsNullOrWhiteSpace(Description))
            return BadRequest(new { message = "La description est requise." });

        //  Parsing des ciblages (3 formats supportés) 
        List<CiblageDto> ciblages;
        try
        {
            ciblages = ExtraireCiblages(CiblageJson);
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = "Ciblages invalides.", detail = ex.Message });
        }

        if (ciblages.Count == 0)
            return BadRequest(new { message = "Au moins un ciblage est requis (RG-B06)." });

        //  Construire le DTO 
        var dto = new PublicationCreateDto(
            Titre.Trim(),
            Description.Trim(),
            DatePublication,
            DateExpiration,
            ciblages,
            EnBrouillon);

        //  Convertir les fichiers uploadés
        var uploads = new List<FichierUpload>();
        if (fichiers != null)
        {
            foreach (var fichier in fichiers)
            {
                if (fichier.Length > 0)
                {
                    uploads.Add(new FichierUpload(
                        fichier.OpenReadStream(),
                        fichier.FileName,
                        fichier.ContentType ?? "application/octet-stream",
                        fichier.Length));
                }
            }
        }

        //  Appeler le service métier 
        try
        {
            var publication = await service.CreerAsync(dto, uploads, ct);
            return CreatedAtAction(nameof(Detail), new { id = publication.Id }, publication);
        }
        catch (ArgumentException ex)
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
        catch (Exception ex)
        {
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { message = "Erreur interne lors de la création.", detail = ex.Message });
        }
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Enseignant},{Roles.Responsable}")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Modifier(
        int id,
        [FromBody] PublicationUpdateDto dto,
        CancellationToken ct)
    {
        try
        {
            await service.ModifierAsync(id, dto, ct);
            return NoContent();
        }
        catch (KeyNotFoundException)
        {
            return NotFound(new { message = "Publication introuvable." });
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }


    [HttpDelete("{id:int}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Enseignant},{Roles.Responsable}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Supprimer(int id, CancellationToken ct)
    {
        try
        {
            await service.SupprimerAsync(id, ct);
            return NoContent();
        }
        catch (KeyNotFoundException)
        {
            return NotFound(new { message = "Publication introuvable." });
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = ex.Message });
        }
    }


    [HttpGet("{id:int}/pieces-jointes/{pieceId:int}/telecharger")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Telecharger(
        int id, int pieceId, CancellationToken ct)
    {
        try
        {
            var (contenu, typeMime, nomFichier) = await service.TelechargerAsync(id, pieceId, ct);
            return File(contenu, typeMime, nomFichier);
        }
        catch (KeyNotFoundException)
        {
            return NotFound(new { message = "Publication ou pièce jointe introuvable." });
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { message = ex.Message });
        }
    }

    private static List<CiblageDto> ExtraireCiblages(string? ciblageJson)
    {
        if (string.IsNullOrWhiteSpace(ciblageJson))
            return new List<CiblageDto>();

        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var trimmed = ciblageJson.Trim();

        // Tableau JSON
        if (trimmed.StartsWith("["))
        {
            return JsonSerializer.Deserialize<List<CiblageDto>>(trimmed, options)
                   ?? new List<CiblageDto>();
        }

        //  Objet JSON unique
        if (trimmed.StartsWith("{"))
        {
            var single = JsonSerializer.Deserialize<CiblageDto>(trimmed, options);
            return single is null ? new List<CiblageDto>() : new List<CiblageDto> { single };
        }

        throw new ArgumentException($"Format JSON invalide : {ciblageJson}");
    }
}