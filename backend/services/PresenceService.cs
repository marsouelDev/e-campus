using Backend.Data;
using Backend.Models;
using Backend.Models.DTOs;
using Backend.Models.Enums;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Backend.Services;

public class PresenceService(ApplicationDbContext db, IHttpContextAccessor httpContext)
{
    private ClaimsPrincipal User => httpContext.HttpContext!.User;
    private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private bool IsManager => User.IsInRole(Roles.Admin) || User.IsInRole(Roles.Responsable);

    /// <summary>
    /// Récupère les présences d'une séance. 
    /// Si aucune présence n'existe, crée automatiquement une ligne "NonMarque" pour chaque étudiant de la classe.
    /// </summary>
    public async Task<List<PresenceDto>> GetPresencesSeanceAsync(int seanceId, CancellationToken ct)
    {
        var seance = await db.Seances
            .Include(s => s.Classe)
            .FirstOrDefaultAsync(s => s.Id == seanceId, ct)
            ?? throw new KeyNotFoundException("Séance introuvable.");

        if (User.IsInRole(Roles.Etudiant) || User.IsInRole(Roles.Parent))
            throw new UnauthorizedAccessException("Accès refusé.");

        var presencesEnregistrees = await db.Presences
            .Where(p => p.SeanceId == seanceId)
            .ToDictionaryAsync(p => p.EtudiantId, p => p, ct);

        // 🪄 LAZY INITIALIZATION : Si aucune présence, on génère la liste pour tous les étudiants actifs
        if (presencesEnregistrees.Count == 0)
        {
            var etudiantsClasse = await db.StudentProfiles
                .Where(s => s.ClasseId == seance.ClasseId && s.User.IsActive)
                .Select(s => new { s.UserId, s.User.FullName })
                .ToListAsync(ct);

            var nouvellesPresences = etudiantsClasse.Select(etu => new Presence
            {
                SeanceId = seanceId,
                EtudiantId = etu.UserId,
                Statut = StatutPresence.NonMarque,
                HeureMarquage = null,
                MarqueParId = CurrentUserId
            }).ToList();

            db.Presences.AddRange(nouvellesPresences);
            await db.SaveChangesAsync(ct);

            return nouvellesPresences.Select(p => new PresenceDto(
                p.EtudiantId,
                etudiantsClasse.First(e => e.UserId == p.EtudiantId).FullName,
                p.Statut,
                p.Motif
            )).ToList();
        }

        // Sinon, on retourne les données existantes avec les noms
        var etudiantsPourMapping = await db.StudentProfiles
            .Where(s => presencesEnregistrees.ContainsKey(s.UserId))
            .Select(s => new { s.UserId, s.User.FullName })
            .ToDictionaryAsync(s => s.UserId, s => s.FullName, ct);

        return presencesEnregistrees.Values.Select(p => new PresenceDto(
            p.EtudiantId,
            etudiantsPourMapping[p.EtudiantId],
            p.Statut,
            p.Motif
        )).ToList();
    }

    /// <summary>
    /// Enregistre ou met à jour les présences en masse pour une séance.
    /// </summary>
    public async Task MarquerPresencesAsync(MarquagePresenceRequest req, CancellationToken ct)
    {
        var seance = await db.Seances.FirstOrDefaultAsync(s => s.Id == req.SeanceId, ct)
            ?? throw new KeyNotFoundException("Séance introuvable.");

        if (!IsManager && seance.EnseignantId != CurrentUserId)
            throw new UnauthorizedAccessException("Vous n'êtes pas autorisé à marquer la présence pour cette séance.");

        if (seance.Statut == StatutSeance.Annulee)
            throw new InvalidOperationException("Impossible de marquer la présence d'une séance annulée.");

        var now = DateTime.UtcNow;

        foreach (var dto in req.Presences)
        {
            var existing = await db.Presences
                .FirstOrDefaultAsync(p => p.SeanceId == req.SeanceId && p.EtudiantId == dto.EtudiantId, ct);

            if (existing != null)
            {
                existing.Statut = dto.Statut;
                existing.Motif = dto.Motif;
                existing.HeureMarquage = now;
            }
            else
            {
                db.Presences.Add(new Presence
                {
                    SeanceId = req.SeanceId,
                    EtudiantId = dto.EtudiantId,
                    Statut = dto.Statut,
                    Motif = dto.Motif,
                    HeureMarquage = now,
                    MarqueParId = CurrentUserId
                });
            }
        }

        await db.SaveChangesAsync(ct);
    }
}