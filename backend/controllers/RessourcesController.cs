using System.Security.Claims;
using Backend.Data;
using Backend.Models;
using Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Backend.Controllers;

// RP-01 à RP-06 : espaces d'enseignement et ressources pédagogiques.
// RG-09 : seuls l'enseignant affecté (ou le responsable/Admin) peuvent publier.
// RP-05 : téléchargement réservé aux étudiants de la classe.
[ApiController]
[Route("api/v1")]
[Authorize]
public class RessourcesController(
    ApplicationDbContext db,
    JournalService journal,
    IWebHostEnvironment env) : ControllerBase
{
    // RP-06 : types et taille limités
    private static readonly string[] ExtensionsAutorisees =
        [".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt", ".zip", ".rar", ".png", ".jpg", ".jpeg"];
    private const long TailleMaxOctets = 20 * 1024 * 1024;   // 20 Mo

    private static readonly string DossierRessources =
        Path.Combine(AppContext.BaseDirectory, "uploads", "ressources");

    // ---------- Consultation (RP-01 : l'espace suit l'enseignement) ----------

    [HttpGet("enseignements/{enseignementId:int}/ressources")]
    public async Task<ActionResult<IEnumerable<RessourceResponse>>> GetAll(int enseignementId)
    {
        var ens = await db.Enseignements.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == enseignementId);
        if (ens is null) return NotFound(new { message = "Enseignement introuvable." });

        var role = Role();
        var uid = UserId();

        // RP-05 / RG-09 : un étudiant ne voit que les ressources visibles de sa classe
        IQueryable<RessourcePedagogique> q = db.RessourcesPedagogiques.AsNoTracking()
            .Include(r => r.Auteur)
            .Where(r => r.EnseignementId == enseignementId);

        if (role == Roles.Etudiant)
        {
            if (!await PeutConsulterEtudiant(uid, ens))
                return Forbid();
            q = q.Where(r => r.Visible);
        }
        else if (role == Roles.Enseignant)
        {
            if (!await EstAffecte(uid, enseignementId))
                return Forbid();
        }

        var list = await q.OrderByDescending(r => r.DatePublication).ToListAsync();
        return Ok(list.Select(RessourceResponse.From));
    }

    [HttpGet("ressources/{id:int}")]
    public async Task<ActionResult<RessourceResponse>> GetOne(int id)
    {
        var r = await db.RessourcesPedagogiques.AsNoTracking()
            .Include(x => x.Auteur)
            .Include(x => x.Enseignement)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (r is null) return NotFound();

        var role = Role();
        if (role == Roles.Etudiant)
        {
            if (!r.Visible || !await PeutConsulterEtudiant(UserId(), r.Enseignement))
                return Forbid();
        }
        else if (role == Roles.Enseignant && !await EstAffecte(UserId(), r.EnseignementId))
            return Forbid();

        return Ok(RessourceResponse.From(r));
    }

    // ---------- Publication (RP-02, RP-03) ----------

    [HttpPost("enseignements/{enseignementId:int}/ressources")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable},{Roles.Enseignant}")]
    public async Task<ActionResult<RessourceResponse>> Create(
        int enseignementId, [FromForm] RessourceForm form)
    {
        var ens = await db.Enseignements.AsNoTracking()
            .Include(e => e.AnneeAcademique)
            .FirstOrDefaultAsync(e => e.Id == enseignementId);
        if (ens is null) return NotFound(new { message = "Enseignement introuvable." });

        if (ens.AnneeAcademique.Statut == StatutsAnnee.Cloturee)
            return BadRequest(new { message = "Une année clôturée est en lecture seule." });

        if (await PeutPublier(enseignementId) is { } interdit)
            return StatusCode(StatusCodes.Status403Forbidden, new { message = interdit });

        if (string.IsNullOrWhiteSpace(form.Titre))
            return BadRequest(new { message = "Le titre est requis." });

        var type = string.IsNullOrWhiteSpace(form.Type) ? TypesRessource.Support : form.Type.Trim();
        if (!TypesRessource.All.Contains(type))
            return BadRequest(new { message = $"Type invalide : {string.Join(", ", TypesRessource.All)}." });

        string? fichierNom = null, fichierChemin = null;
        long? fichierTaille = null;

        if (form.Fichier is { Length: > 0 })
        {
            // RP-06 : limite de taille
            if (form.Fichier.Length > TailleMaxOctets)
                return BadRequest(new { message = "Fichier trop volumineux (20 Mo maximum)." });

            var ext = Path.GetExtension(form.Fichier.FileName).ToLowerInvariant();
            if (!ExtensionsAutorisees.Contains(ext))
                return BadRequest(new { message =
                    $"Type de fichier refusé ({ext}). Autorisés : {string.Join(", ", ExtensionsAutorisees)}." });

            Directory.CreateDirectory(DossierRessources);
            fichierNom = Path.GetFileName(form.Fichier.FileName);
            fichierChemin = $"{Guid.NewGuid():N}{ext}";
            fichierTaille = form.Fichier.Length;

            await using var stream = System.IO.File.Create(Path.Combine(DossierRessources, fichierChemin));
            await form.Fichier.CopyToAsync(stream);
        }
        else if (string.IsNullOrWhiteSpace(form.Lien))
        {
            return BadRequest(new { message = "Déposez un fichier ou indiquez un lien." });
        }

        var ressource = new RessourcePedagogique
        {
            EnseignementId = enseignementId,
            Titre = form.Titre.Trim(),
            Description = form.Description?.Trim(),
            Type = type,
            Chapitre = string.IsNullOrWhiteSpace(form.Chapitre) ? null : form.Chapitre.Trim(),
            FichierNom = fichierNom,
            FichierChemin = fichierChemin,
            FichierTaille = fichierTaille,
            LienExterne = string.IsNullOrWhiteSpace(form.Lien) ? null : form.Lien.Trim(),
            AuteurId = UserId()
        };
        db.RessourcesPedagogiques.Add(ressource);
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Publication", nameof(RessourcePedagogique), ressource.Id,
            $"Ressource « {ressource.Titre} » ({type}) publiée dans l'espace de l'enseignement #{enseignementId}");

        var created = await db.RessourcesPedagogiques.AsNoTracking()
            .Include(r => r.Auteur).FirstAsync(r => r.Id == ressource.Id);

        return Ok(RessourceResponse.From(created));
    }

    // ---------- Modification / masquage (RP-04) ----------

    [HttpPut("ressources/{id:int}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable},{Roles.Enseignant}")]
    public async Task<ActionResult<RessourceResponse>> Update(int id, RessourceUpdateForm form)
    {
        var ressource = await db.RessourcesPedagogiques
            .Include(r => r.Auteur)
            .Include(r => r.Enseignement).ThenInclude(e => e.AnneeAcademique)
            .FirstOrDefaultAsync(r => r.Id == id);
        if (ressource is null) return NotFound();

        if (ressource.Enseignement.AnneeAcademique.Statut == StatutsAnnee.Cloturee)
            return BadRequest(new { message = "Une année clôturée est en lecture seule." });

        if (await PeutPublier(ressource.EnseignementId) is { } interdit)
            return StatusCode(StatusCodes.Status403Forbidden, new { message = interdit });

        if (string.IsNullOrWhiteSpace(form.Titre))
            return BadRequest(new { message = "Le titre est requis." });

        ressource.Titre = form.Titre.Trim();
        ressource.Description = form.Description?.Trim();
        ressource.Chapitre = string.IsNullOrWhiteSpace(form.Chapitre) ? null : form.Chapitre.Trim();
        if (form.Visible.HasValue) ressource.Visible = form.Visible.Value;
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Modification", nameof(RessourcePedagogique), id,
            $"Ressource « {ressource.Titre} » modifiée{(ressource.Visible ? "" : " (masquée)")}");

        return Ok(RessourceResponse.From(ressource));
    }

    [HttpDelete("ressources/{id:int}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable},{Roles.Enseignant}")]
    public async Task<IActionResult> Delete(int id)
    {
        var ressource = await db.RessourcesPedagogiques
            .Include(r => r.Enseignement).ThenInclude(e => e.AnneeAcademique)
            .FirstOrDefaultAsync(r => r.Id == id);
        if (ressource is null) return NotFound();

        if (ressource.Enseignement.AnneeAcademique.Statut == StatutsAnnee.Cloturee)
            return BadRequest(new { message = "Une année clôturée est en lecture seule." });

        if (await PeutPublier(ressource.EnseignementId) is { } interdit)
            return StatusCode(StatusCodes.Status403Forbidden, new { message = interdit });

        var titre = ressource.Titre;
        if (ressource.FichierChemin is not null)
        {
            var chemin = Path.Combine(DossierRessources, ressource.FichierChemin);
            if (System.IO.File.Exists(chemin)) System.IO.File.Delete(chemin);
        }

        db.RessourcesPedagogiques.Remove(ressource);
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Suppression", nameof(RessourcePedagogique), id,
            $"Ressource « {titre} » supprimée");

        return NoContent();
    }

    // ---------- Téléchargement (RP-05) ----------

    [HttpGet("ressources/{id:int}/telecharger")]
    public async Task<IActionResult> Download(int id)
    {
        var ressource = await db.RessourcesPedagogiques.AsNoTracking()
            .Include(r => r.Enseignement)
            .FirstOrDefaultAsync(r => r.Id == id);
        if (ressource is null) return NotFound();
        if (ressource.FichierChemin is null)
            return BadRequest(new { message = "Cette ressource n'a pas de fichier (lien externe)." });

        var role = Role();
        var uid = UserId();

        if (role == Roles.Etudiant)
        {
            if (!ressource.Visible || !await PeutConsulterEtudiant(uid, ressource.Enseignement))
                return Forbid();
        }
        else if (role == Roles.Enseignant && !await EstAffecte(uid, ressource.EnseignementId))
            return Forbid();

        var chemin = Path.Combine(DossierRessources, ressource.FichierChemin);
        if (!System.IO.File.Exists(chemin))
            return NotFound(new { message = "Fichier introuvable sur le serveur." });

        var stream = System.IO.File.OpenRead(chemin);
        return File(stream, "application/octet-stream",
            ressource.FichierNom ?? ressource.FichierChemin);
    }

    // ---------- Outils d'autorisation ----------

    private string Role() => User.FindFirstValue(ClaimTypes.Role) ?? "";
    private int UserId() =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    private async Task<string?> PeutPublier(int enseignementId)
    {
        var role = Role();
        if (role is Roles.Admin or Roles.Responsable) return null;
        if (role != Roles.Enseignant)
            return "Seuls les enseignants affectés, le responsable pédagogique et l'administrateur peuvent publier (RG-09).";

        return await EstAffecte(UserId(), enseignementId)
            ? null
            : "Vous n'êtes pas affecté à cet enseignement (RG-09).";
    }

    private async Task<bool> EstAffecte(int userId, int enseignementId) =>
        await db.Affectations.AnyAsync(a =>
            a.EnseignementId == enseignementId && a.EnseignantId == userId && a.IsActive);

    private async Task<bool> PeutConsulterEtudiant(int userId, Enseignement ens)
    {
        // Étudiant de la classe pour l'année de l'enseignement (RP-05)
        if (await db.Inscriptions.AnyAsync(i =>
                i.EtudiantId == userId && i.ClasseId == ens.ClasseId &&
                i.AnneeAcademiqueId == ens.AnneeAcademiqueId))
            return true;

        // Repli : classe courante de l'étudiant (compatibilité e-Babillard)
        var profile = await db.StudentProfiles.AsNoTracking()
            .FirstOrDefaultAsync(s => s.UserId == userId);
        return profile?.ClasseId == ens.ClasseId;
    }
}

// ---------- Formulaires multipart ----------

public class RessourceForm
{
    public string Titre { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Type { get; set; }
    public string? Chapitre { get; set; }
    public string? Lien { get; set; }
    public IFormFile? Fichier { get; set; }
}

public class RessourceUpdateForm
{
    public string Titre { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Chapitre { get; set; }
    public bool? Visible { get; set; }
}

public record RessourceResponse(
    int Id,
    int EnseignementId,
    string Titre,
    string? Description,
    string Type,
    string? Chapitre,
    string? FichierNom,
    long? FichierTaille,
    string? LienExterne,
    int AuteurId,
    string Auteur,
    DateTime DatePublication,
    bool Visible)
{
    public static RessourceResponse From(RessourcePedagogique r) => new(
        r.Id, r.EnseignementId, r.Titre, r.Description, r.Type, r.Chapitre,
        r.FichierNom, r.FichierTaille, r.LienExterne,
        r.AuteurId, r.Auteur.FullName, r.DatePublication, r.Visible);
}
