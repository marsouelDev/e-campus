using Backend.Data;
using Backend.Models;
using Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Backend.Controllers;

// ET-01 à ET-08 : emplois du temps hebdomadaires, détection de conflits
// (RG-04 à RG-07), publication et ajustements tracés (RG-08).
[ApiController]
[Route("api/v1/emplois-du-temps")]
[Authorize]
public class EmploisDuTempsController(ApplicationDbContext db, JournalService journal) : ControllerBase
{
    private static IQueryable<Creneau> Full(ApplicationDbContext context, bool tracking = false)
    {
        var q = context.Creneaux
            .Include(c => c.Enseignement).ThenInclude(e => e.Matiere)
            .Include(c => c.Enseignement).ThenInclude(e => e.AnneeAcademique)
            .Include(c => c.Enseignement).ThenInclude(e => e.Affectations).ThenInclude(a => a.Enseignant).ThenInclude(t => t.User)
            .Include(c => c.Classe)
            .Include(c => c.Salle);

        return tracking ? q : q.AsNoTracking();
    }

    // ---------- Consultation (ET-07 : par classe, enseignant ou salle) ----------

    [HttpGet]
    public async Task<ActionResult<IEnumerable<CreneauResponse>>> GetAll(
        [FromQuery] int? classe, [FromQuery] int? enseignant, [FromQuery] int? salle,
        [FromQuery] int? annee, [FromQuery] string? jour)
    {
        var q = Full(db).AsQueryable();

        if (classe.HasValue) q = q.Where(c => c.ClasseId == classe);
        if (salle.HasValue) q = q.Where(c => c.SalleId == salle);
        if (annee.HasValue) q = q.Where(c => c.Enseignement.AnneeAcademiqueId == annee);
        if (enseignant.HasValue)
            q = q.Where(c => db.Affectations.Any(a =>
                a.EnseignementId == c.EnseignementId && a.IsActive && a.EnseignantId == enseignant));
        if (!string.IsNullOrWhiteSpace(jour))
        {
            var j = jour.Trim();
            q = q.Where(c => c.Jour == j);
        }

        var ordre = JoursSemaine.All;
        var list = await q.ToListAsync();

        return Ok(list
            .OrderBy(c => Array.IndexOf(ordre, c.Jour))
            .ThenBy(c => c.HeureDebut)
            .Select(CreneauResponse.From));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<CreneauResponse>> GetOne(int id)
    {
        var c = await Full(db).FirstOrDefaultAsync(x => x.Id == id);
        return c is null ? NotFound() : Ok(CreneauResponse.From(c));
    }

    // Historique des ajustements (RG-08)
    [HttpGet("ajustements")]
    public async Task<ActionResult<IEnumerable<AjustementResponse>>> GetAjustements(
        [FromQuery] int? classe, [FromQuery] int? annee, [FromQuery] int? take = 100)
    {
        var q = db.Ajustements.AsNoTracking()
            .Include(a => a.Creneau).ThenInclude(c => c.Classe)
            .Include(a => a.Creneau).ThenInclude(c => c.Enseignement).ThenInclude(e => e.AnneeAcademique)
            .Include(a => a.Auteur)
            .Include(a => a.AncienneSalle)
            .Include(a => a.NouvelleSalle)
            .Include(a => a.AncienEnseignant).ThenInclude(t => t.User)
            .Include(a => a.NouvelEnseignant).ThenInclude(t => t.User)
            .AsQueryable();

        if (classe.HasValue) q = q.Where(a => a.Creneau.ClasseId == classe);
        if (annee.HasValue) q = q.Where(a => a.Creneau.Enseignement.AnneeAcademiqueId == annee);

        var list = await q.OrderByDescending(a => a.Date)
            .Take(Math.Clamp(take ?? 100, 1, 500))
            .ToListAsync();

        return Ok(list.Select(AjustementResponse.From));
    }

    // ---------- Création d'un créneau (ET-01, ET-02) ----------

    [HttpPost]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<ActionResult<CreneauResponse>> Create(CreneauRequest req)
    {
        var ens = await ChargerEnseignement(req.EnseignementId);
        if (ens is null) return NotFound(new { message = "Enseignement introuvable." });

        if (ens.AnneeAcademique.Statut == StatutsAnnee.Cloturee)
            return BadRequest(new { message = "Une année clôturée est en lecture seule." });

        if (!JoursSemaine.Valide(req.Jour ?? ""))
            return BadRequest(new { message = "Jour invalide (Lundi à Samedi)." });

        if (req.HeureFin <= req.HeureDebut)
            return BadRequest(new { message = "L'heure de fin doit être après l'heure de début." });

        var salle = req.SalleId.HasValue
            ? await db.Salles.AsNoTracking().FirstOrDefaultAsync(s => s.Id == req.SalleId)
            : null;
        if (req.SalleId.HasValue && salle is null)
            return BadRequest(new { message = "Salle introuvable." });

        if (await VerifierConflits(req, ens, null, salle) is { } conflit)
            return Conflict(new { message = conflit });

        var creneau = new Creneau
        {
            EnseignementId = ens.Id,
            ClasseId = ens.ClasseId,
            Jour = JoursSemaine.Normaliser(req.Jour),
            HeureDebut = req.HeureDebut,
            HeureFin = req.HeureFin,
            SalleId = req.SalleId,
            Statut = StatutsCreneau.Brouillon
        };
        db.Creneaux.Add(creneau);
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Création", nameof(Creneau), creneau.Id,
            $"Créneau « {ens.Matiere.Intitule} » ({ens.Classe.Libelle}) — {creneau.Jour} " +
            $"{creneau.HeureDebut:HH\\:mm}→{creneau.HeureFin:HH\\:mm}" +
            (salle is null ? "" : $" en salle {salle.Code}"));

        var created = await Full(db, tracking: true).FirstAsync(c => c.Id == creneau.Id);
        return Ok(CreneauResponse.From(created));
    }

    // ---------- Modification (RG-08 : tracée si l'EDT est publié) ----------

    [HttpPut("{id:int}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<ActionResult<CreneauResponse>> Update(int id, CreneauRequest req)
    {
        var creneau = await Full(db, tracking: true).FirstOrDefaultAsync(c => c.Id == id);
        if (creneau is null) return NotFound();

        var ens = creneau.Enseignement;
        if (ens.AnneeAcademique.Statut == StatutsAnnee.Cloturee)
            return BadRequest(new { message = "Une année clôturée est en lecture seule." });

        if (!JoursSemaine.Valide(req.Jour ?? ""))
            return BadRequest(new { message = "Jour invalide (Lundi à Samedi)." });
        if (req.HeureFin <= req.HeureDebut)
            return BadRequest(new { message = "L'heure de fin doit être après l'heure de début." });

        if (req.EnseignementId != ens.Id)
            return BadRequest(new { message = "Impossible de changer l'enseignement d'un créneau : supprimez-le et recréez-le." });

        var salle = req.SalleId.HasValue
            ? await db.Salles.AsNoTracking().FirstOrDefaultAsync(s => s.Id == req.SalleId)
            : null;
        if (req.SalleId.HasValue && salle is null)
            return BadRequest(new { message = "Salle introuvable." });

        if (await VerifierConflits(req, ens, id, salle) is { } conflit)
            return Conflict(new { message = conflit });

        var ancienJour = creneau.Jour;
        var ancienDebut = creneau.HeureDebut;
        var ancienFin = creneau.HeureFin;
        var ancienneSalleId = creneau.SalleId;

        var modifie = ancienJour != JoursSemaine.Normaliser(req.Jour) ||
                      ancienDebut != req.HeureDebut || ancienFin != req.HeureFin ||
                      ancienneSalleId != req.SalleId;

        creneau.Jour = JoursSemaine.Normaliser(req.Jour);
        creneau.HeureDebut = req.HeureDebut;
        creneau.HeureFin = req.HeureFin;
        creneau.SalleId = req.SalleId;

        // RG-08 : toute modification d'un emploi du temps publié est tracée
        if (modifie && creneau.Statut == StatutsCreneau.Publie)
            db.Ajustements.Add(new Ajustement
            {
                CreneauId = id,
                Type = ancienneSalleId != req.SalleId ? "Changement de salle" : "Modification",
                AncienJour = ancienJour,
                AncienneHeureDebut = ancienDebut,
                AncienneHeureFin = ancienFin,
                AncienneSalleId = ancienneSalleId,
                NouveauJour = creneau.Jour,
                NouvelleHeureDebut = creneau.HeureDebut,
                NouvelleHeureFin = creneau.HeureFin,
                NouvelleSalleId = creneau.SalleId,
                Motif = "Modification manuelle d'un emploi du temps publié",
                AuteurId = int.TryParse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out var uid) ? uid : null
            });

        await db.SaveChangesAsync();

        if (modifie)
            await journal.LogAsync(User, "Modification", nameof(Creneau), id,
                $"Créneau modifié ({ens.Matiere.Intitule} / {ens.Classe.Libelle}) : " +
                $"{ancienJour} {ancienDebut:HH\\:mm}→{ancienFin:HH\\:mm} → " +
                $"{creneau.Jour} {creneau.HeureDebut:HH\\:mm}→{creneau.HeureFin:HH\\:mm}");

        var updated = await Full(db, tracking: true).FirstAsync(c => c.Id == id);
        return Ok(CreneauResponse.From(updated));
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<IActionResult> Delete(int id)
    {
        var creneau = await Full(db, tracking: true).FirstOrDefaultAsync(c => c.Id == id);
        if (creneau is null) return NotFound();

        if (creneau.Enseignement.AnneeAcademique.Statut == StatutsAnnee.Cloturee)
            return BadRequest(new { message = "Une année clôturée est en lecture seule." });

        if (creneau.Statut == StatutsCreneau.Publie)
            return BadRequest(new { message =
                "Ce créneau fait partie d'un emploi du temps publié : retirez d'abord la publication ou passez par un ajustement." });

        db.Creneaux.Remove(creneau);
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Suppression", nameof(Creneau), id,
            $"Créneau « {creneau.Enseignement.Matiere.Intitule} » ({creneau.Classe.Libelle}) — " +
            $"{creneau.Jour} {creneau.HeureDebut:HH\\:mm}→{creneau.HeureFin:HH\\:mm} supprimé");

        return NoContent();
    }

    // ---------- Publication (ET-03) ----------

    [HttpPost("publier")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<ActionResult<object>> Publier([FromQuery] int classe, [FromQuery] int annee)
    {
        var liste = await db.Creneaux
            .Include(c => c.Enseignement).ThenInclude(e => e.AnneeAcademique)
            .Include(c => c.Classe)
            .Where(c => c.ClasseId == classe && c.Enseignement.AnneeAcademiqueId == annee)
            .ToListAsync();

        if (liste.Count == 0)
            return BadRequest(new { message = "Aucun créneau à publier pour cette classe." });

        var publies = liste.Count(c => c.Statut == StatutsCreneau.Publie);
        if (publies == liste.Count)
            return Ok(new { publies, message = "L'emploi du temps est déjà publié." });

        foreach (var c in liste)
            c.Statut = StatutsCreneau.Publie;
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Publication", nameof(Creneau), classe,
            $"Emploi du temps publié pour « {liste[0].Classe.Libelle} » " +
            $"({liste[0].Enseignement.AnneeAcademique.Libelle}) — {liste.Count} créneau(x)");

        return Ok(new { publies = liste.Count, message = "Emploi du temps publié." });
    }

    [HttpPost("depublier")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<ActionResult<object>> Depublier([FromQuery] int classe, [FromQuery] int annee)
    {
        var liste = await db.Creneaux
            .Include(c => c.Enseignement).ThenInclude(e => e.AnneeAcademique)
            .Include(c => c.Classe)
            .Where(c => c.ClasseId == classe && c.Enseignement.AnneeAcademiqueId == annee &&
                        c.Statut == StatutsCreneau.Publie)
            .ToListAsync();

        if (liste.Count == 0)
            return BadRequest(new { message = "Aucun créneau publié pour cette classe." });

        foreach (var c in liste)
            c.Statut = StatutsCreneau.Brouillon;
        await db.SaveChangesAsync();

        await journal.LogAsync(User, "Dépublication", nameof(Creneau), classe,
            $"Emploi du temps retiré de la publication pour « {liste[0].Classe.Libelle} »");

        return Ok(new { depublies = liste.Count, message = "Publication retirée." });
    }

    // ---------- Ajustements : report, remplacement, changement de salle (ET-05) ----------

    [HttpPost("{id:int}/ajuster")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Responsable}")]
    public async Task<ActionResult<AjustementResponse>> Ajuster(int id, AjustementRequest req)
    {
        var creneau = await Full(db, tracking: true).FirstOrDefaultAsync(c => c.Id == id);
        if (creneau is null) return NotFound();

        var ens = creneau.Enseignement;
        if (ens.AnneeAcademique.Statut == StatutsAnnee.Cloturee)
            return BadRequest(new { message = "Une année clôturée est en lecture seule." });

        var type = req.Type?.Trim() ?? "";
        var types = new[] { "Report", "Remplacement", "Changement de salle" };
        if (!types.Contains(type, StringComparer.OrdinalIgnoreCase))
            return BadRequest(new { message = "Type d'ajustement invalide : Report, Remplacement ou Changement de salle." });

        if (string.IsNullOrWhiteSpace(req.Motif))
            return BadRequest(new { message = "Le motif de l'ajustement est requis (RG-08)." });

        var nouveauJour = string.IsNullOrWhiteSpace(req.NouveauJour) ? creneau.Jour : req.NouveauJour;
        if (!JoursSemaine.Valide(nouveauJour))
            return BadRequest(new { message = "Jour invalide (Lundi à Samedi)." });
        nouveauJour = JoursSemaine.Normaliser(nouveauJour);

        var nouveauDebut = req.NouvelleHeureDebut ?? creneau.HeureDebut;
        var nouveauFin = req.NouvelleHeureFin ?? creneau.HeureFin;
        if (nouveauFin <= nouveauDebut)
            return BadRequest(new { message = "L'heure de fin doit être après l'heure de début." });

        var nouvelleSalleId = req.NouvelleSalleId ?? creneau.SalleId;
        Salle? salle = null;
        if (nouvelleSalleId.HasValue)
        {
            salle = await db.Salles.AsNoTracking().FirstOrDefaultAsync(s => s.Id == nouvelleSalleId);
            if (salle is null) return BadRequest(new { message = "Salle introuvable." });
        }

        // Contrôle des conflits sur le nouvel état (H4 : blocage si conflit)
        var virtualReq = new CreneauRequest(ens.Id, nouveauJour, nouveauDebut, nouveauFin, nouvelleSalleId);
        if (await VerifierConflits(virtualReq, ens, id, salle) is { } conflit)
            return Conflict(new { message = conflit });

        // RG-12 : le remplaçant est explicitement désigné par le responsable
        if (type.Equals("Remplacement", StringComparison.OrdinalIgnoreCase))
        {
            if (req.NouvelEnseignantId is null)
                return BadRequest(new { message = "Un remplaçant doit être désigné explicitement (RG-12)." });

            var remplaçant = await db.TeacherProfiles.AsNoTracking()
                .Include(t => t.User)
                .FirstOrDefaultAsync(t => t.UserId == req.NouvelEnseignantId);
            if (remplaçant is null || !remplaçant.User.IsActive)
                return BadRequest(new { message = "Enseignant remplaçant introuvable ou inactif." });

            if (!await db.Affectations.AnyAsync(a =>
                    a.EnseignementId == ens.Id && a.EnseignantId == req.NouvelEnseignantId && a.IsActive))
            {
                db.Affectations.Add(new Affectation
                {
                    EnseignementId = ens.Id,
                    EnseignantId = req.NouvelEnseignantId.Value,
                    Role = RolesAffectation.Remplacant
                });
            }
        }
        else if (req.NouvelEnseignantId.HasValue)
        {
            return BadRequest(new { message = "Un remplaçant ne s'applique qu'au type « Remplacement »." });
        }

        var ancienJour = creneau.Jour;
        var ancienDebut = creneau.HeureDebut;
        var ancienFin = creneau.HeureFin;
        var ancienneSalleId = creneau.SalleId;
        var ancienEnseignantId = ens.EnseignantResponsableId;

        creneau.Jour = nouveauJour;
        creneau.HeureDebut = nouveauDebut;
        creneau.HeureFin = nouveauFin;
        creneau.SalleId = nouvelleSalleId;

        var ajustement = new Ajustement
        {
            CreneauId = id,
            Type = type,
            AncienJour = ancienJour,
            AncienneHeureDebut = ancienDebut,
            AncienneHeureFin = ancienFin,
            AncienneSalleId = ancienneSalleId,
            AncienEnseignantId = ancienEnseignantId,
            NouveauJour = nouveauJour,
            NouvelleHeureDebut = nouveauDebut,
            NouvelleHeureFin = nouveauFin,
            NouvelleSalleId = nouvelleSalleId,
            NouvelEnseignantId = req.NouvelEnseignantId,
            Motif = req.Motif.Trim(),
            AuteurId = int.TryParse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out var uid) ? uid : null
        };
        db.Ajustements.Add(ajustement);

        await db.SaveChangesAsync();

        var details = type switch
        {
            "Report" => $"Séance reportée : {ancienJour} {ancienDebut:HH\\:mm}→{ancienFin:HH\\:mm} " +
                        $"→ {nouveauJour} {nouveauDebut:HH\\:mm}→{nouveauFin:HH\\:mm}",
            "Changement de salle" => $"Salle changée : {(ancienneSalleId is null ? "aucune" : "salle #" + ancienneSalleId)} " +
                                     $"→ {salle?.Code} ({nouveauJour} {nouveauDebut:HH\\:mm}→{nouveauFin:HH\\:mm})",
            _ => $"Remplacement de l'enseignant (RG-12) : enseignant #{ancienEnseignantId} → #{req.NouvelEnseignantId}"
        };
        await journal.LogAsync(User, "Ajustement", nameof(Ajustement), ajustement.Id,
            $"{details} — « {ens.Matiere.Intitule} » ({ens.Classe.Libelle}) — motif : {req.Motif.Trim()}");

        var created = await db.Ajustements.AsNoTracking()
            .Include(a => a.Creneau).ThenInclude(c => c.Classe)
            .Include(a => a.Creneau).ThenInclude(c => c.Enseignement).ThenInclude(e => e.Matiere)
            .Include(a => a.Auteur)
            .Include(a => a.AncienneSalle)
            .Include(a => a.NouvelleSalle)
            .Include(a => a.AncienEnseignant).ThenInclude(t => t.User)
            .Include(a => a.NouvelEnseignant).ThenInclude(t => t.User)
            .FirstAsync(a => a.Id == ajustement.Id);

        return Ok(AjustementResponse.From(created));
    }

    // ---------- Outils ----------

    private async Task<Enseignement?> ChargerEnseignement(int id) =>
        await db.Enseignements
            .Include(e => e.Matiere)
            .Include(e => e.Classe)
            .Include(e => e.AnneeAcademique)
            .Include(e => e.Affectations).ThenInclude(a => a.Enseignant).ThenInclude(t => t.User)
            .FirstOrDefaultAsync(e => e.Id == id);

    // RG-04 (enseignant), RG-05 (salle + capacité), RG-06 (classe), RG-07 (volume)
    private async Task<string?> VerifierConflits(CreneauRequest req, Enseignement ens, int? excludeId, Salle? salle)
    {
        var jour = JoursSemaine.Normaliser(req.Jour);

        // RG-06 : une classe ne peut avoir deux cours simultanés
        var conflitClasse = await db.Creneaux.AsNoTracking()
            .Where(c => c.ClasseId == ens.ClasseId && c.Jour == jour && c.Id != (excludeId ?? -1)
                        && c.HeureDebut < req.HeureFin && req.HeureDebut < c.HeureFin)
            .Include(c => c.Enseignement).ThenInclude(e => e.Matiere)
            .FirstOrDefaultAsync();
        if (conflitClasse is not null)
            return $"Conflit classe : « {conflitClasse.Enseignement.Matiere.Intitule} » est déjà programmé le " +
                   $"{jour} de {conflitClasse.HeureDebut:HH\\:mm} à {conflitClasse.HeureFin:HH\\:mm}.";

        // RG-04 : un enseignant ne peut pas avoir deux créneaux qui se chevauchent
        var ensIds = await db.Affectations.AsNoTracking()
            .Where(a => a.EnseignementId == ens.Id && a.IsActive)
            .Select(a => a.EnseignantId)
            .ToListAsync();

        if (ensIds.Count > 0)
        {
            var conflitEns = await db.Creneaux.AsNoTracking()
                .Where(c => c.Jour == jour && c.Id != (excludeId ?? -1)
                            && c.HeureDebut < req.HeureFin && req.HeureDebut < c.HeureFin
                            && db.Affectations.Any(a =>
                                a.EnseignementId == c.EnseignementId && a.IsActive &&
                                ensIds.Contains(a.EnseignantId)))
                .Include(c => c.Enseignement).ThenInclude(e => e.Matiere)
                .Include(c => c.Salle)
                .Include(c => c.Enseignement).ThenInclude(e => e.Affectations)
                    .ThenInclude(a => a.Enseignant).ThenInclude(t => t.User)
                .FirstOrDefaultAsync();

            if (conflitEns is not null)
            {
                var concernes = conflitEns.Enseignement.Affectations
                    .Where(a => a.IsActive && ensIds.Contains(a.EnseignantId))
                    .Select(a => a.Enseignant.User.FullName)
                    .Distinct();
                var ou = conflitEns.Salle?.Code is { } sc ? $"en salle {sc}" : "sur le même créneau";
                return $"Conflit enseignant : {string.Join(", ", concernes)} déjà occupé(e) {ou} le " +
                       $"{jour} de {conflitEns.HeureDebut:HH\\:mm} à {conflitEns.HeureFin:HH\\:mm} " +
                       $"(« {conflitEns.Enseignement.Matiere.Intitule} »).";
            }
        }

        if (req.SalleId.HasValue && salle is not null)
        {
            // RG-05a : une salle ne peut accueillir qu'un seul cours à un instant donné
            var conflitSalle = await db.Creneaux.AsNoTracking()
                .Where(c => c.SalleId == req.SalleId && c.Jour == jour && c.Id != (excludeId ?? -1)
                            && c.HeureDebut < req.HeureFin && req.HeureDebut < c.HeureFin)
                .Include(c => c.Enseignement).ThenInclude(e => e.Matiere)
                .Include(c => c.Classe)
                .FirstOrDefaultAsync();
            if (conflitSalle is not null)
                return $"Conflit salle : la salle {salle.Code} est déjà occupée par « " +
                       $"{conflitSalle.Enseignement.Matiere.Intitule} » ({conflitSalle.Classe.Libelle}) le " +
                       $"{jour} de {conflitSalle.HeureDebut:HH\\:mm} à {conflitSalle.HeureFin:HH\\:mm}.";

            // RG-05b : capacité de la salle ≥ effectif de la classe
            var effectif = await db.Inscriptions.AsNoTracking()
                .CountAsync(i => i.ClasseId == ens.ClasseId && i.AnneeAcademiqueId == ens.AnneeAcademiqueId);
            if (effectif == 0)
                effectif = await db.StudentProfiles.AsNoTracking()
                    .CountAsync(s => s.ClasseId == ens.ClasseId && s.User.IsActive);

            if (effectif > 0 && salle.Capacite < effectif)
                return $"Capacité insuffisante : la salle {salle.Code} accueille {salle.Capacite} places " +
                       $"pour un effectif de {effectif} étudiants (RG-05).";
        }

        // RG-07 : les heures planifiées ne doivent pas dépasser le volume prévu
        var existants = await db.Creneaux.AsNoTracking()
            .Where(c => c.EnseignementId == ens.Id && c.Id != (excludeId ?? -1))
            .ToListAsync();
        var dejaPlanifiees = existants.Sum(c => c.DureeHeures);
        var nouvelle = (req.HeureFin - req.HeureDebut).TotalHours;
        if (dejaPlanifiees + nouvelle > ens.VolumeTotal + 0.0001)
            return $"Volume dépassé (RG-07) : {dejaPlanifiees:0.#}h déjà planifiées + {nouvelle:0.#}h " +
                   $"dépassent le volume prévu de {ens.VolumeTotal}h.";

        return null;
    }
}
