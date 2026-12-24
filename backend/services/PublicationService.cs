using Backend.Data;
using Backend.Models;
using Backend.Models.DTOs;
using Backend.Models.Enums;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Backend.Services;

public class PublicationService
{
    private readonly ApplicationDbContext _db;
    private readonly IStockageFichiers _stockage;
    private readonly EmailService _emailService;
    private readonly IHttpContextAccessor _httpContext;
    private readonly IConfiguration _config;

    private static readonly string[] TypesAutorises =
    [
        "application/pdf", "image/jpeg", "image/png",
        "application/msword",
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document"
    ];
    private const long TailleMax = 10 * 1024 * 1024; // 10 Mo

    private static readonly string[] RolesAuteurAutorises =
    [
        Roles.Admin, Roles.Enseignant, Roles.Responsable
    ];

    public PublicationService(
        ApplicationDbContext db,
        IStockageFichiers stockage,
        EmailService emailService,
        IHttpContextAccessor httpContext,
        IConfiguration config)
    {
        _db = db;
        _stockage = stockage;
        _emailService = emailService;
        _httpContext = httpContext;
        _config = config;
    }

    private int CurrentUserId =>
        int.Parse(_httpContext.HttpContext!.User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private string CurrentUserRole =>
        _httpContext.HttpContext!.User.FindFirstValue(ClaimTypes.Role)!;

    private bool EstAdmin => CurrentUserRole == Roles.Admin;
    private bool EstEnseignant => CurrentUserRole == Roles.Enseignant;
    private bool EstResponsable => CurrentUserRole == Roles.Responsable;
    private bool EstEtudiant => CurrentUserRole == Roles.Etudiant;
    private bool EstParent => CurrentUserRole == Roles.Parent;

    private bool PeutPublier => RolesAuteurAutorises.Contains(CurrentUserRole);

    private IQueryable<Publication> FiltrerSelonProfil(IQueryable<Publication> query)
    {
        var userId = CurrentUserId;

        if (EstAdmin || EstResponsable)
            return query.Where(p => p.Statut == StatutPublication.Publiee);

        if (EstEnseignant)
            return query.Where(p => p.Statut == StatutPublication.Publiee
                && p.Ciblages.Any(c =>
                    (c.Type == TypeCible.Profil && c.CibleId == Roles.Enseignant) ||
                    (c.Type == TypeCible.Classe) ||
                    (c.Type == TypeCible.Enseignement) ||
                    (c.Type == TypeCible.Matiere)));

        if (EstEtudiant)
        {
            var etudiantClasseId = _db.StudentProfiles
                .Where(s => s.UserId == userId)
                .Select(s => (int?)s.ClasseId)
                .FirstOrDefault();
            
            var classeIdStr = etudiantClasseId?.ToString() ?? "0";

            return query.Where(p => p.Statut == StatutPublication.Publiee
                && p.Ciblages.Any(c =>
                    (c.Type == TypeCible.Profil && c.CibleId == Roles.Etudiant) ||
                    (c.Type == TypeCible.Classe && c.CibleId == classeIdStr)));
        }

        if (EstParent)
            return query.Where(p => p.Statut == StatutPublication.Publiee
                && p.Ciblages.Any(c => c.Type == TypeCible.Profil && c.CibleId == Roles.Parent));

        return query.Where(p => false);
    }

    private async Task<bool> PeutCiblerAsync(TypeCible type, string cibleId, CancellationToken ct)
    {
        if (EstAdmin || EstResponsable) return true;

        if (EstEnseignant)
        {
            if (type == TypeCible.Classe)
            {
                if (int.TryParse(cibleId, out int classeId))
                {
                    return await _db.Affectations
                        .AnyAsync(a => a.EnseignantId == CurrentUserId 
                                    && a.IsActive 
                                    && a.Enseignement.ClasseId == classeId, ct);
                }
                return false;
            }

            if (type == TypeCible.Enseignement)
            {
                if (int.TryParse(cibleId, out int enseignementId))
                {
                    return await _db.Affectations
                        .AnyAsync(a => a.EnseignantId == CurrentUserId 
                                    && a.IsActive 
                                    && a.EnseignementId == enseignementId, ct);
                }
                return false;
            }

            if (type == TypeCible.Profil)
            {
                return cibleId == Roles.Enseignant || cibleId == Roles.Etudiant || cibleId == Roles.Parent;
            }

            if (type == TypeCible.Salle)
            {
                if (int.TryParse(cibleId, out int salleId))
                {
                    // L'enseignant peut cibler une salle s'il a une affectation active
                    // sur un enseignement qui a un créneau dans cette salle.
                    return await _db.Creneaux
                        .AnyAsync(c => c.SalleId == salleId
                                    && _db.Affectations.Any(a =>
                                        a.EnseignantId == CurrentUserId
                                        && a.IsActive
                                        && a.EnseignementId == c.EnseignementId), ct);
                }
                return false;
            }

            return false;
        }

        return false;
    }

    public async Task<PublicationDto> CreerAsync(
        PublicationCreateDto dto,
        IReadOnlyList<FichierUpload> fichiers,
        CancellationToken ct)
    {
        if (!PeutPublier)
            throw new UnauthorizedAccessException(
                $"Seuls les rôles [{string.Join(", ", RolesAuteurAutorises)}] peuvent publier.");

        ValiderFichiers(fichiers);

        foreach (var ciblage in dto.Ciblages)
        {
            if (!await PeutCiblerAsync(ciblage.Type, ciblage.CibleId, ct))
                throw new UnauthorizedAccessException(
                    $"Vous ne pouvez pas cibler {ciblage.Type} '{ciblage.Libelle ?? ciblage.CibleId}' car vous n'y êtes pas affecté.");
        }

        var publication = new Publication
        {
            Titre = dto.Titre.Trim(),
            Description = dto.Description.Trim(),
            AuteurId = CurrentUserId,
            DatePublication = dto.DatePublication ?? DateTime.UtcNow,
            DateExpiration = dto.DateExpiration,
            Statut = dto.EnBrouillon ? StatutPublication.Brouillon : StatutPublication.Publiee,
            Ciblages = dto.Ciblages
                .GroupBy(c => (c.Type, c.CibleId))
                .Select(g => g.First())
                .Select(c => new Ciblage
                {
                    Type = c.Type,
                    CibleId = c.CibleId,
                    Libelle = c.Libelle
                })
                .ToList()
        };

        var uploadTasks = fichiers.Select(async f =>
        {
            var nomStockage = await _stockage.EnregistrerAsync(f, ct);
            return new PieceJointe
            {
                NomFichier = Path.GetFileName(f.NomFichier),
                NomStockage = nomStockage,
                TypeMime = f.TypeMime,
                Taille = f.Taille
            };
        });

        publication.PiecesJointes = (await Task.WhenAll(uploadTasks)).ToList();

        _db.Publications.Add(publication);
        await _db.SaveChangesAsync(ct);

        if (publication.Statut == StatutPublication.Publiee)
        {
            _ = Task.Run(async () =>
            {
                try { await NotifierDestinatairesAsync(publication, ct); }
                catch (Exception ex) { Console.Error.WriteLine($"Échec notification: {ex.Message}"); }
            });
        }

        return Mapper(publication, true);
    }

    public async Task<ResultatPagine<PublicationListeDto>> ListerAsync(
        FiltrePublications f, CancellationToken ct)
    {
        var userId = CurrentUserId;
        var estAdmin = EstAdmin;

        var query = _db.Publications.AsNoTracking()
            .Where(p => !p.EstSupprime)
            .Where(p => p.Statut == StatutPublication.Publiee)
            .AsQueryable();

        query = FiltrerSelonProfil(query);

        if (f.Du.HasValue)
            query = query.Where(p => p.DatePublication >= f.Du);
        if (f.Au.HasValue)
            query = query.Where(p => p.DatePublication <= f.Au);
        if (!string.IsNullOrWhiteSpace(f.ClasseId))
            query = query.Where(p => p.Ciblages.Any(c => c.Type == TypeCible.Classe && c.CibleId == f.ClasseId));
        if (!string.IsNullOrWhiteSpace(f.EnseignementId))
            query = query.Where(p => p.Ciblages.Any(c => c.Type == TypeCible.Enseignement && c.CibleId == f.EnseignementId));
        if (!string.IsNullOrWhiteSpace(f.MatiereId))
            query = query.Where(p => p.Ciblages.Any(c => c.Type == TypeCible.Matiere && c.CibleId == f.MatiereId));

        if (!string.IsNullOrWhiteSpace(f.Recherche))
        {
            var recherche = $"%{f.Recherche.Trim()}%";
            query = query.Where(p => EF.Functions.Like(p.Titre, recherche)
                                  || EF.Functions.Like(p.Description, recherche));
        }

        var total = await query.CountAsync(ct);

        var items = await query
            .Include(p => p.Ciblages)
            .OrderByDescending(p => p.DatePublication)
            .Skip((Math.Max(f.Page, 1) - 1) * f.Taille)
            .Take(Math.Clamp(f.Taille, 1, 100))
            .Select(p => new PublicationListeDto(
                p.Id,
                p.Titre,
                p.Description.Length > 160 ? p.Description.Substring(0, 160) + "…" : p.Description,
                p.Auteur.FullName,
                p.DatePublication,
                p.DateExpiration,
                p.PiecesJointes.Count,
                p.Ciblages.Select(c => c.Libelle ?? c.CibleId).ToList(),
                estAdmin || p.AuteurId == userId))
            .ToListAsync(ct);

        return new(total, f.Page, f.Taille, items);
    }

    public async Task<PublicationDto> GetAsync(int id, CancellationToken ct)
    {
        var publication = await _db.Publications
            .Include(p => p.Auteur)
            .Include(p => p.Ciblages)
            .Include(p => p.PiecesJointes)
            .FirstOrDefaultAsync(p => p.Id == id && !p.EstSupprime, ct)
            ?? throw new KeyNotFoundException("Publication introuvable.");

        return Mapper(publication, publication.PeutEtreModifieePar(CurrentUserId, EstAdmin));
    }

    public async Task ModifierAsync(int id, PublicationUpdateDto dto, CancellationToken ct)
    {
        var publication = await _db.Publications
            .Include(p => p.Ciblages)
            .FirstOrDefaultAsync(p => p.Id == id && !p.EstSupprime, ct)
            ?? throw new KeyNotFoundException("Publication introuvable.");

        if (!publication.PeutEtreModifieePar(CurrentUserId, EstAdmin))
            throw new UnauthorizedAccessException("Vous ne pouvez pas modifier cette publication.");

        foreach (var ciblage in dto.Ciblages)
        {
            if (!await PeutCiblerAsync(ciblage.Type, ciblage.CibleId, ct))
                throw new UnauthorizedAccessException(
                    $"Vous ne pouvez pas cibler {ciblage.Type} '{ciblage.Libelle ?? ciblage.CibleId}'.");
        }

        publication.Titre = dto.Titre.Trim();
        publication.Description = dto.Description.Trim();
        publication.DateExpiration = dto.DateExpiration;
        publication.ModifieLe = DateTime.UtcNow;

        _db.Ciblages.RemoveRange(publication.Ciblages);
        publication.Ciblages = dto.Ciblages.Select(c => new Ciblage
        {
            Type = c.Type,
            CibleId = c.CibleId,
            Libelle = c.Libelle
        }).ToList();

        await _db.SaveChangesAsync(ct);
    }

    public async Task SupprimerAsync(int id, CancellationToken ct)
    {
        var publication = await _db.Publications
            .FirstOrDefaultAsync(p => p.Id == id && !p.EstSupprime, ct)
            ?? throw new KeyNotFoundException("Publication introuvable.");

        if (!publication.PeutEtreModifieePar(CurrentUserId, EstAdmin))
            throw new UnauthorizedAccessException("Vous ne pouvez pas supprimer cette publication.");

        publication.EstSupprime = true;
        publication.SupprimeLe = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
    }

    public async Task<(Stream Contenu, string TypeMime, string NomFichier)> TelechargerAsync(
        int publicationId, int pieceId, CancellationToken ct)
    {
        _ = await GetAsync(publicationId, ct);

        var piece = await _db.PiecesJointes
            .FirstOrDefaultAsync(pj => pj.Id == pieceId && pj.PublicationId == publicationId, ct)
            ?? throw new KeyNotFoundException("Pièce jointe introuvable.");

        var (contenu, typeMime, _) = await _stockage.OuvrirAsync(piece.NomStockage, ct);
        return (contenu, piece.TypeMime, piece.NomFichier);
    }

    /// <summary>
    /// ✅ NOTIFICATION AMÉLIORÉE : Envoie l'annonce aux étudiants et parents des classes ciblées.
    /// </summary>
    private async Task NotifierDestinatairesAsync(Publication publication, CancellationToken ct)
    {
        var classesCibleesIds = publication.Ciblages
            .Where(c => c.Type == TypeCible.Classe)
            .Select(c => int.TryParse(c.CibleId, out int id) ? (int?)id : null)
            .Where(id => id.HasValue)
            .Select(id => id.Value)
            .ToList();

        if (!classesCibleesIds.Any()) return;

        // 1. Emails des étudiants actifs de ces classes
        var emailsEtudiants = await _db.StudentProfiles
            .Where(s => s.ClasseId.HasValue 
                     && classesCibleesIds.Contains(s.ClasseId.Value) 
                     && s.User.IsActive)
            .Select(s => s.User.Email)
            .Distinct()
            .ToListAsync(ct);

        // 2. Emails des parents liés à ces étudiants
        // ✅ CORRECTION FINALE : On passe par .Parent.User.Email car Parent est un ParentProfile
        var emailsParents = await _db.ParentStudents
            .Where(ps => ps.Student.ClasseId.HasValue 
                      && classesCibleesIds.Contains(ps.Student.ClasseId.Value))
            .Select(ps => ps.Parent.User.Email) 
            .Distinct()
            .ToListAsync(ct);

        var tousLesDestinataires = emailsEtudiants.Union(emailsParents).Distinct().ToList();

        // 3. Envoi des emails
        if (tousLesDestinataires.Any())
        {
            var sujet = $"[E-Campus] Nouvelle annonce : {publication.Titre}";
            var corps = $"<p>Bonjour,</p>" +
                        $"<p>Une nouvelle annonce a été publiée pour votre classe : <b>{publication.Titre}</b></p>" +
                        $"<p>{publication.Description.Replace("\n", "<br>")}</p>" +
                        $"<p>Cordialement,<br>L'équipe E-Campus</p>";

            foreach (var email in tousLesDestinataires.Take(50)) // Limite à 50 pour les tests
            {
                try
                {
                    await _emailService.SendAsync(email, "E-Campus", sujet, corps);
                }
                catch 
                { 
                    // Ignore les échecs individuels pour ne pas bloquer la boucle
                }
            }
        }
    }

    private static void ValiderFichiers(IReadOnlyList<FichierUpload> fichiers)
    {
        foreach (var f in fichiers)
        {
            if (f.Taille <= 0 || f.Taille > TailleMax)
                throw new ArgumentException($"Fichier '{f.NomFichier}' : taille max 10 Mo.");
            if (!TypesAutorises.Contains(f.TypeMime))
                throw new ArgumentException($"Type de fichier non autorisé : {f.TypeMime}.");
        }
    }

    private static PublicationDto Mapper(Publication p, bool estModifiable)
    {
        return new PublicationDto(
            p.Id,
            p.Titre,
            p.Description,
            p.AuteurId,
            p.Auteur?.FullName ?? "Inconnu",
            p.DatePublication,
            p.DateExpiration,
            p.Statut,
            estModifiable,
            p.Ciblages.Select(c => new CiblageDto(c.Type, c.CibleId, c.Libelle)).ToList(),
            p.PiecesJointes.Select(pj => new PieceJointeDto(pj.Id, pj.NomFichier, pj.TypeMime, pj.Taille)).ToList());
    }
}