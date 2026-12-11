using Backend.Data;
using Backend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Backend.Controllers;

// CO-01 (fiche d'enseignement), CO-02 (recherche/filtres déjà sur
// /api/v1/enseignements) et CO-03 (tableau de bord du responsable).
[ApiController]
[Route("api/v1/consultation")]
[Authorize]
public class ConsultationController(ApplicationDbContext db) : ControllerBase
{
    // ---------- CO-01 : fiche complète d'un enseignement ----------

    [HttpGet("fiche/{enseignementId:int}")]
    public async Task<ActionResult<object>> Fiche(int enseignementId)
    {
        var e = await db.Enseignements.AsNoTracking()
            .Include(x => x.Matiere).ThenInclude(m => m.UniteEnseignement)
            .Include(x => x.Classe).ThenInclude(c => c.FiliereRef)
            .Include(x => x.Classe).ThenInclude(c => c.NiveauRef)
            .Include(x => x.AnneeAcademique)
            .Include(x => x.Periode)
            .Include(x => x.EnseignantResponsable).ThenInclude(t => t.User)
            .Include(x => x.Affectations).ThenInclude(a => a.Enseignant).ThenInclude(t => t.User)
            .Include(x => x.Creneaux).ThenInclude(c => c.Salle)
            .Include(x => x.Ressources).ThenInclude(r => r.Auteur)
            .FirstOrDefaultAsync(x => x.Id == enseignementId);

        if (e is null) return NotFound(new { message = "Enseignement introuvable." });

        var heuresPlanifiees = e.Creneaux.Sum(c => c.DureeHeures);

        return Ok(new
        {
            enseignement = EnseignementDto(e),
            ue = e.Matiere.UniteEnseignement is null ? null : new
            {
                e.Matiere.UniteEnseignement.Id,
                e.Matiere.UniteEnseignement.Code,
                e.Matiere.UniteEnseignement.Intitule,
                e.Matiere.UniteEnseignement.CreditsECTS
            },
            filiere = e.Classe.FiliereRef?.Intitule,
            niveau = e.Classe.NiveauRef?.Intitule,
            volumes = new
            {
                prevu = new { cm = e.VolumeHoraireCM, td = e.VolumeHoraireTD, tp = e.VolumeHoraireTP, total = e.VolumeTotal },
                planifie = new { heures = Math.Round(heuresPlanifiees, 2), reste = Math.Round(e.VolumeTotal - heuresPlanifiees, 2) }
            },
            affectations = e.Affectations
                .Where(a => a.IsActive)
                .Select(a => new
                {
                    a.Id,
                    enseignantId = a.EnseignantId,
                    enseignant = a.Enseignant.User.FullName,
                    matricule = a.Enseignant.Matricule,
                    specialites = a.Enseignant.Speciality,
                    statutEnseignant = a.Enseignant.Statut,
                    a.Role,
                    a.DateDebut
                }),
            creneaux = e.Creneaux
                .OrderBy(c => Array.IndexOf(JoursSemaine.All, c.Jour))
                .ThenBy(c => c.HeureDebut)
                .Select(c => new
                {
                    c.Id, c.Jour, c.HeureDebut, c.HeureFin,
                    salle = c.Salle?.Code, c.Statut
                }),
            ressources = e.Ressources
                .Where(r => r.Visible)
                .OrderByDescending(r => r.DatePublication)
                .Select(r => new
                {
                    r.Id, r.Titre, r.Type, r.Chapitre, r.FichierNom, r.DatePublication,
                    auteur = r.Auteur.FullName
                })
        });
    }

    // ---------- CO-03 : tableau de bord du responsable pédagogique ----------

    [HttpGet("tableau-de-bord")]
    public async Task<ActionResult<object>> TableauDeBord([FromQuery] int? annee)
    {
        var anneeActive = await db.AnneesAcademiques.AsNoTracking()
            .Include(a => a.Periodes)
            .FirstOrDefaultAsync(a => a.Statut == StatutsAnnee.Active);

        var anneeId = annee ?? anneeActive?.Id;

        var enseignements = db.Enseignements.AsNoTracking()
            .Include(e => e.Matiere)
            .Include(e => e.Classe)
            .Include(e => e.Affectations)
            .Include(e => e.Creneaux)
            .Where(e => e.IsActive && (anneeId == null || e.AnneeAcademiqueId == anneeId))
            .AsQueryable();

        var liste = await enseignements.ToListAsync();

        // Enseignements sans enseignant affecté (PC-03)
        var nonAffectes = liste
            .Where(e => !e.Affectations.Any(a => a.IsActive))
            .Select(e => new { e.Id, matiere = e.Matiere.Intitule, classe = e.Classe.Libelle })
            .ToList();

        // Enseignements sans aucun créneau (ET-01)
        var sansCreneau = liste
            .Where(e => e.Creneaux.Count == 0)
            .Select(e => new { e.Id, matiere = e.Matiere.Intitule, classe = e.Classe.Libelle })
            .ToList();

        // Volumes planifiés supérieurs au volume prévu (RG-07)
        var volumesDepasses = liste
            .Where(e => e.Creneaux.Sum(c => c.DureeHeures) > e.VolumeTotal + 0.0001)
            .Select(e => new
            {
                e.Id,
                matiere = e.Matiere.Intitule,
                classe = e.Classe.Libelle,
                prevu = e.VolumeTotal,
                planifie = Math.Round(e.Creneaux.Sum(c => c.DureeHeures), 2)
            })
            .ToList();

        // Indisponibilités ouvertes à traiter (ET-04)
        var indisponibilites = await db.Indisponibilites.AsNoTracking()
            .Include(i => i.Enseignant).ThenInclude(t => t.User)
            .Where(i => i.Statut == "Ouverte")
            .OrderBy(i => i.DateDebut)
            .Select(i => new
            {
                i.Id, enseignant = i.Enseignant.User.FullName,
                i.DateDebut, i.DateFin, i.Motif
            })
            .ToListAsync();

        var totalCreneaux = await db.Creneaux.AsNoTracking()
            .CountAsync(c => anneeId == null || c.Enseignement.AnneeAcademiqueId == anneeId);
        var publies = await db.Creneaux.AsNoTracking()
            .CountAsync(c => c.Statut == StatutsCreneau.Publie &&
                             (anneeId == null || c.Enseignement.AnneeAcademiqueId == anneeId));

        return Ok(new
        {
            anneeActive = anneeActive is null ? null : new
            {
                anneeActive.Id, anneeActive.Libelle, anneeActive.DateDebut, anneeActive.DateFin,
                periodes = anneeActive.Periodes.Count
            },
            compteurs = new
            {
                enseignements = liste.Count,
                nonAffectes = nonAffectes.Count,
                sansCreneau = sansCreneau.Count,
                volumesDepasses = volumesDepasses.Count,
                classes = await db.Classes.CountAsync(c => c.IsActive),
                etudiants = await db.StudentProfiles.CountAsync(s => s.User.IsActive),
                enseignants = await db.TeacherProfiles.CountAsync(t => t.User.IsActive),
                salles = await db.Salles.CountAsync(s => s.IsActive),
                creneaux = totalCreneaux,
                creneauxPublies = publies,
                indisponibilitesOuvertes = indisponibilites.Count
            },
            nonAffectes,
            sansCreneau,
            volumesDepasses,
            indisponibilites
        });
    }

    private static object EnseignementDto(Enseignement e) => new
    {
        e.Id,
        matiere = new { e.Matiere.Id, e.Matiere.Code, intitule = e.Matiere.Intitule },
        classe = new { e.Classe.Id, e.Classe.Code, intitule = e.Classe.Libelle },
        annee = new { e.AnneeAcademique.Id, e.AnneeAcademique.Libelle, e.AnneeAcademique.Statut },
        periode = e.Periode is null ? null : new { e.Periode.Id, e.Periode.Libelle },
        responsable = e.EnseignantResponsable is null
            ? null
            : new { id = e.EnseignantResponsable.UserId, nom = e.EnseignantResponsable.User.FullName },
        e.VolumeHoraireCM, e.VolumeHoraireTD, e.VolumeHoraireTP,
        e.IsActive, e.CreeLe
    };
}
