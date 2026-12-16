using System.Security.Claims;
using Backend.Data;
using Backend.Models;
using Backend.Models.DTOs;
using Backend.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Backend.Services;

/// <summary>
/// Logique métier du module e-TextBook : séances et commentaires.
/// Toutes les règles d'accès et de cycle de vie sont centralisées ici.
/// Les erreurs sont signalées par exceptions :
/// <list type="bullet">
///   <item><see cref="KeyNotFoundException"/> : séance introuvable (404).</item>
///   <item><see cref="UnauthorizedAccessException"/> : action interdite (403).</item>
///   <item><see cref="ArgumentException"/> ou <see cref="InvalidOperationException"/> : requête invalide (400).</item>
/// </list>
/// </summary>
public class SeanceService(
    ApplicationDbContext db,
    IHttpContextAccessor httpContext)
{
    private ClaimsPrincipal User => httpContext.HttpContext!.User;

    private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private bool IsManager => User.IsInRole(Roles.Admin) || User.IsInRole(Roles.Responsable);

    private IQueryable<Seance> SeancesWithDetails() => db.Seances
        .AsNoTracking()
        .Include(s => s.Classe)
        .Include(s => s.Enseignant)
        .Include(s => s.Commentaires).ThenInclude(c => c.Auteur)
        .AsSplitQuery();

    /// <summary>Liste les séances visibles par l'utilisateur connecté.</summary>
    public async Task<IReadOnlyList<SeanceResponse>> ListerAsync(FiltreSeances filtre, CancellationToken ct)
    {
        IQueryable<Seance> query = SeancesWithDetails();

        // Un étudiant ne voit que les séances de sa classe.
        if (User.IsInRole(Roles.Etudiant))
        {
            var maClasseId = await db.StudentProfiles
                .Where(s => s.UserId == CurrentUserId)
                .Select(s => s.ClasseId)
                .FirstOrDefaultAsync(ct);

            query = query.Where(s => maClasseId != null && s.ClasseId == maClasseId);
        }
        // Un parent ne voit que les séances des classes de ses enfants.
        else if (User.IsInRole(Roles.Parent))
        {
            var classesEnfants = db.ParentStudents
                .Where(ps => ps.ParentUserId == CurrentUserId)
                .Select(ps => ps.Student.ClasseId);

            query = query.Where(s => classesEnfants.Contains(s.ClasseId));
        }

        if (filtre.ClasseId is > 0) query = query.Where(s => s.ClasseId == filtre.ClasseId);
        if (filtre.EnseignantId is > 0) query = query.Where(s => s.EnseignantId == filtre.EnseignantId);
        if (filtre.Statut is not null) query = query.Where(s => s.Statut == filtre.Statut);

        var seances = await query
            .OrderByDescending(s => s.Date)
            .ThenByDescending(s => s.HeureDebut)
            .ToListAsync(ct);

        return seances.Select(SeanceResponse.From).ToList();
    }

    /// <summary>Détail d'une séance avec ses commentaires.</summary>
    public async Task<SeanceResponse> GetAsync(int id, CancellationToken ct)
    {
        var seance = await SeancesWithDetails().FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new KeyNotFoundException("Séance introuvable.");

        if (!await PeutVoirAsync(seance.ClasseId, ct))
            throw new UnauthorizedAccessException("Vous n'avez pas accès à cette séance.");

        return SeanceResponse.From(seance);
    }

    /// <summary>Crée une séance (Admin, Responsable ou Enseignant).</summary>
    public async Task<SeanceResponse> CreerAsync(CreateSeanceDto dto, CancellationToken ct)
    {
        await ValiderAsync(dto.ClasseId, dto.EnseignantId, dto.HeureDebut, dto.HeureFin, ct);

        // Un enseignant ne peut créer une séance que pour lui-même.
        if (User.IsInRole(Roles.Enseignant) && !IsManager && dto.EnseignantId != CurrentUserId)
            throw new UnauthorizedAccessException("Un enseignant ne peut créer une séance que pour lui-même.");

        var seance = new Seance
        {
            Date = dto.Date,
            HeureDebut = dto.HeureDebut,
            HeureFin = dto.HeureFin,
            Contenu = dto.Contenu.Trim(),
            TravailDonne = dto.TravailDonne?.Trim() ?? string.Empty,
            MatiereId = dto.MatiereId,
            ClasseId = dto.ClasseId,
            EnseignantId = dto.EnseignantId,
            Statut = StatutSeance.Programmee
        };

        db.Seances.Add(seance);
        await db.SaveChangesAsync(ct);

        return await ChargerAsync(seance.Id, ct);
    }

    /// <summary>Modifie une séance non clôturée et non validée.</summary>
    public async Task<SeanceResponse> ModifierAsync(int id, UpdateSeanceDto dto, CancellationToken ct)
    {
        var seance = await db.Seances.FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new KeyNotFoundException("Séance introuvable.");

        if (seance.Statut is StatutSeance.Cloturee or StatutSeance.Validee)
            throw new InvalidOperationException("Une séance clôturée ou validée ne peut plus être modifiée.");

        if (User.IsInRole(Roles.Enseignant) && !IsManager && seance.EnseignantId != CurrentUserId)
            throw new UnauthorizedAccessException("Vous ne pouvez modifier que vos propres séances.");

        await ValiderAsync(dto.ClasseId, dto.EnseignantId, dto.HeureDebut, dto.HeureFin, ct);

        seance.Date = dto.Date;
        seance.HeureDebut = dto.HeureDebut;
        seance.HeureFin = dto.HeureFin;
        seance.Contenu = dto.Contenu.Trim();
        seance.TravailDonne = dto.TravailDonne?.Trim() ?? string.Empty;
        seance.MatiereId = dto.MatiereId;
        seance.ClasseId = dto.ClasseId;
        seance.EnseignantId = dto.EnseignantId;
        seance.MarquerCommeModifiee();

        await db.SaveChangesAsync(ct);
        return await ChargerAsync(id, ct);
    }

    /// <summary>Supprime une séance (Admin ou Responsable).</summary>
    public async Task SupprimerAsync(int id, CancellationToken ct)
    {
        var seance = await db.Seances.FindAsync([id], ct)
            ?? throw new KeyNotFoundException("Séance introuvable.");

        db.Seances.Remove(seance);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Ajoute un commentaire ; l'auteur est l'utilisateur connecté.</summary>
    public async Task<CommentaireResponse> AjouterCommentaireAsync(
        int id, CommentaireDto dto, CancellationToken ct)
    {
        var seance = await db.Seances.FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new KeyNotFoundException("Séance introuvable.");

        if (seance.Statut is StatutSeance.Validee or StatutSeance.Annulee)
            throw new InvalidOperationException(
                "Cette séance est validée ou annulée : les commentaires sont fermés.");

        if (!await PeutVoirAsync(seance.ClasseId, ct))
            throw new UnauthorizedAccessException("Vous n'avez pas accès à cette séance.");

        var commentaire = new Commentaire
        {
            Contenu = dto.Contenu.Trim(),
            SeanceId = id,
            AuteurId = CurrentUserId,
            DatePublication = DateTime.UtcNow
        };

        db.Commentaires.Add(commentaire);
        await db.SaveChangesAsync(ct);

        var auteurNom = await db.Users
            .Where(u => u.Id == CurrentUserId)
            .Select(u => u.FullName)
            .FirstAsync(ct);

        return new CommentaireResponse(
            commentaire.Id, commentaire.Contenu, commentaire.AuteurId,
            auteurNom, commentaire.DatePublication);
    }

    /// <summary>Clôture une séance (enseignant titulaire, Admin ou Responsable).</summary>
    public async Task<SeanceResponse> CloturerAsync(int id, CancellationToken ct)
    {
        var seance = await db.Seances.FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new KeyNotFoundException("Séance introuvable.");

        if (User.IsInRole(Roles.Enseignant) && !IsManager && seance.EnseignantId != CurrentUserId)
            throw new UnauthorizedAccessException("Vous ne pouvez clôturer que vos propres séances.");

        if (seance.Statut is StatutSeance.Cloturee or StatutSeance.Validee or StatutSeance.Annulee)
            throw new InvalidOperationException(
                "Cette séance ne peut pas être clôturée dans son état actuel.");

        seance.Statut = StatutSeance.Cloturee;
        seance.MarquerCommeModifiee();
        await db.SaveChangesAsync(ct);

        return await ChargerAsync(id, ct);
    }

    /// <summary>Valide une séance clôturée (Admin ou Responsable).</summary>
    public async Task<SeanceResponse> ValiderAsync(int id, CancellationToken ct)
    {
        var seance = await db.Seances.FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new KeyNotFoundException("Séance introuvable.");

        if (seance.Statut != StatutSeance.Cloturee)
            throw new InvalidOperationException("Seules les séances clôturées peuvent être validées.");

        seance.Statut = StatutSeance.Validee;
        seance.MarquerCommeModifiee();
        await db.SaveChangesAsync(ct);

        return await ChargerAsync(id, ct);
    }

    /// <summary>Rejette une séance clôturée (Admin ou Responsable).</summary>
    public async Task<SeanceResponse> RejeterAsync(int id, RejectionDto dto, CancellationToken ct)
    {
        var seance = await db.Seances.FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new KeyNotFoundException("Séance introuvable.");

        if (seance.Statut != StatutSeance.Cloturee)
            throw new InvalidOperationException("Seules les séances clôturées peuvent être rejetées.");

        seance.Statut = StatutSeance.Rejetee;
        seance.TravailDonne += $" [Rejetée : {dto.Motif.Trim()}]";
        seance.MarquerCommeModifiee();
        await db.SaveChangesAsync(ct);

        return await ChargerAsync(id, ct);
    }

    /// <summary>Reporte une séance à une autre date/heure (Admin ou Responsable).</summary>
    public async Task<SeanceResponse> ReporterAsync(int id, ReportSeanceDto dto, CancellationToken ct)
    {
        var seance = await db.Seances.FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new KeyNotFoundException("Séance introuvable.");

        if (seance.Statut is StatutSeance.Validee or StatutSeance.Annulee)
            throw new InvalidOperationException("Une séance validée ou annulée ne peut pas être reportée.");

        if (dto.NouvelleHeureFin <= dto.NouvelleHeureDebut)
            throw new ArgumentException("L'heure de fin doit être postérieure à l'heure de début.");

        seance.Date = dto.NouvelleDate;
        seance.HeureDebut = dto.NouvelleHeureDebut;
        seance.HeureFin = dto.NouvelleHeureFin;
        seance.Statut = StatutSeance.Reportee;
        seance.MarquerCommeModifiee();
        await db.SaveChangesAsync(ct);

        return await ChargerAsync(id, ct);
    }

    /// <summary>Annule une séance (Admin ou Responsable).</summary>
    public async Task<SeanceResponse> AnnulerAsync(int id, CancellationToken ct)
    {
        var seance = await db.Seances.FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new KeyNotFoundException("Séance introuvable.");

        if (seance.Statut == StatutSeance.Validee)
            throw new InvalidOperationException("Une séance validée ne peut pas être annulée.");

        seance.Statut = StatutSeance.Annulee;
        seance.MarquerCommeModifiee();
        await db.SaveChangesAsync(ct);

        return await ChargerAsync(id, ct);
    }

    private async Task<SeanceResponse> ChargerAsync(int id, CancellationToken ct) =>
        SeanceResponse.From(await SeancesWithDetails().FirstAsync(s => s.Id == id, ct));

    private async Task<bool> PeutVoirAsync(int classeId, CancellationToken ct)
    {
        if (User.IsInRole(Roles.Etudiant))
            return await db.StudentProfiles
                .AnyAsync(s => s.UserId == CurrentUserId && s.ClasseId == classeId, ct);

        if (User.IsInRole(Roles.Parent))
            return await db.ParentStudents
                .AnyAsync(ps => ps.ParentUserId == CurrentUserId && ps.Student.ClasseId == classeId, ct);

        return true;
    }

    private async Task ValiderAsync(
        int classeId, int enseignantId, TimeSpan heureDebut, TimeSpan heureFin, CancellationToken ct)
    {
        if (heureFin <= heureDebut)
            throw new ArgumentException("L'heure de fin doit être postérieure à l'heure de début.");

        if (!await db.Classes.AnyAsync(c => c.Id == classeId && c.IsActive, ct))
            throw new ArgumentException("La classe sélectionnée est invalide ou inactive.");

        if (!await db.Users.AnyAsync(u => u.Id == enseignantId && u.IsActive && u.Role == Roles.Enseignant, ct))
            throw new ArgumentException("L'enseignant sélectionné est invalide ou inactif.");
    }
}
