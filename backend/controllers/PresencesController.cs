using Backend.Models;
using Backend.Models.DTOs;
using Backend.Models.Enums; 
using Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Backend.Controllers;

[ApiController]
[Route("api/presences")]
[Authorize]
public class PresencesController(PresenceService presenceService) : ControllerBase
{
    [HttpGet("seance/{seanceId:int}")]
    public async Task<ActionResult<List<PresenceDto>>> GetSeancePresences(int seanceId, CancellationToken ct)
    {
        try
        {
            var presences = await presenceService.GetPresencesSeanceAsync(seanceId, ct);
            return Ok(presences);
        }
        catch (KeyNotFoundException) 
        { 
            return NotFound(); 
        }
        catch (UnauthorizedAccessException) 
        { 
            return Forbid(); 
        }
    }

    [HttpPost("marquer")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable},{Roles.Enseignant}")]
    public async Task<IActionResult> MarquerPresences([FromBody] MarquagePresenceRequest req, CancellationToken ct)
    {
        try
        {
            await presenceService.MarquerPresencesAsync(req, ct);
            return Ok(new { message = "Présences enregistrées avec succès." });
        }
        catch (KeyNotFoundException) 
        { 
            return NotFound(); 
        }
        catch (UnauthorizedAccessException) 
        { 
            return Forbid(); 
        }
        catch (InvalidOperationException ex) 
        { 
            return BadRequest(new { message = ex.Message }); 
        }
    }
}