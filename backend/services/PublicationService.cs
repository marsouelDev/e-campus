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

    // Rôles autorisés à publier (CDC §5.1, CU-B04)
    private static readonly string[] RolesAuteurAutorises =
    [
        Roles.Admin,
        Roles.Enseignant,
        Roles.Responsable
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

    // --- Propriétés de rôle (CDC §3.1) ---
    private bool EstAdmin => CurrentUserRole == Roles.Admin;
    private bool EstEnseignant => CurrentUserRole == Roles.Enseignant;
    private bool EstResponsable => CurrentUserRole == Roles.Responsable;

    /// <summary>
    /// Vérifie si l'utilisateur actuel a le droit de publier.
    /// Seuls Admin, Enseignant et Responsable peuvent créer des publications (CDC §5.1).
    /// </summary>
    private bool PeutPublier => RolesAuteurAutorises.Contains(CurrentUserRole);

    /// <summary>
    /// Vérifie si l'utilisateur peut cibler une classe/enseignement/matière donnée.
    /// - Admin : tout cibler
    /// - Responsable : toutes les classes/matières/enseignements de l'établissement
    /// - Enseignant : uniquement ses propres classes/enseignements (RG-B08, BC-05)
    /// </summary>
    private async Task<bool> PeutCiblerAsync(TypeCible type, string cibleId, CancellationToken ct)
    {
        // Admin peut tout cibler
        if (EstAdmin) return true;

        // Responsable peut cibler toutes les classes/matières/enseignements de l'établissement
        // (pas de restriction de périmètre comme l'enseignant)
        if (EstResponsable)
        {
            return type switch
            {
                TypeCible.Classe => true,
                TypeCible.Enseignement => true,
                TypeCible.Matiere => true,
                TypeCible.Profil => true, // Le responsable peut aussi cibler par profil
                _ => false
            };
        }

        // Enseignant : ne peut cibler que ses propres classes/enseignements (RG-B08)
        // BC-05 - Intégrer e-Académie pour vérifier le périmètre de l'enseignant
        // Pour l'instant, on accepte tous les ciblages pour les enseignants
        if (EstEnseignant)
        {
            return type switch
            {
                TypeCible.Classe => true,       //  vérifier via e-Académie
                TypeCible.Enseignement => true, // vérifier via e-Académie
                TypeCible.Matiere => true,      // vérifier via e-Académie
                TypeCible.Profil => false,      // Un enseignant ne cible pas un profil entier
                _ => false
            };
        }

        return false;
    }

    public async Task<PublicationDto> CreerAsync(
        PublicationCreateDto dto,
        IReadOnlyList<FichierUpload> fichiers,
        CancellationToken ct)
    {
        // Vérification du droit de publier
        if (!PeutPublier)
            throw new UnauthorizedAccessException(
                $"Seuls les rôles [{string.Join(", ", RolesAuteurAutorises)}] peuvent publier.");

        ValiderFichiers(fichiers);

        // Vérification du périmètre de ciblage 
        foreach (var ciblage in dto.Ciblages)
        {
            if (!await PeutCiblerAsync(ciblage.Type, ciblage.CibleId, ct))
            {
                throw new UnauthorizedAccessException(
                    $"Vous ne pouvez pas cibler {ciblage.Type} '{ciblage.Libelle ?? ciblage.CibleId}'. " +
                    "Ce ciblage est hors de votre périmètre.");
            }
        }

        var auteur = await _db.Users.FindAsync(CurrentUserId)
            ?? throw new KeyNotFoundException("Auteur introuvable.");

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

        foreach (var f in fichiers)
        {
            var nomStockage = await _stockage.EnregistrerAsync(f, ct);
            publication.PiecesJointes.Add(new PieceJointe
            {
                NomFichier = Path.GetFileName(f.NomFichier),
                NomStockage = nomStockage,
                TypeMime = f.TypeMime,
                Taille = f.Taille
            });
        }

        _db.Publications.Add(publication);
        await _db.SaveChangesAsync(ct);

        // Notification email (non bloquant) - BN-01
        if (publication.Statut == StatutPublication.Publiee)
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await NotifierDestinatairesAsync(publication, ct);
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine($"Échec notification: {ex.Message}");
                }
            });
        }

        return Mapper(publication, true);
    }

    public async Task<ResultatPagine<PublicationListeDto>> ListerAsync(
        FiltrePublications f, CancellationToken ct)
    {
        var maintenant = DateTime.UtcNow;

        var query = _db.Publications.AsNoTracking()
            .Where(p => !p.EstSupprime)
            .Where(p => p.Statut == StatutPublication.Publiee
                     && p.DatePublication <= maintenant
                     && (p.DateExpiration == null || p.DateExpiration > maintenant));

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
                p.Ciblages.Select(c => c.Libelle ?? c.CibleId).ToList()))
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

        // RG-B10 : Seul l'auteur ou un administrateur peut modifier
        if (!publication.PeutEtreModifieePar(CurrentUserId, EstAdmin))
            throw new UnauthorizedAccessException("Vous ne pouvez pas modifier cette publication.");

        // Vérification du périmètre de ciblage (RG-B08, BC-05)
        foreach (var ciblage in dto.Ciblages)
        {
            if (!await PeutCiblerAsync(ciblage.Type, ciblage.CibleId, ct))
            {
                throw new UnauthorizedAccessException(
                    $"Vous ne pouvez pas cibler {ciblage.Type} '{ciblage.Libelle ?? ciblage.CibleId}'.");
            }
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

        // Seul l'auteur ou un administrateur peut supprimer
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

        var (contenu, typeMime, nomStockage) = await _stockage.OuvrirAsync(piece.NomStockage, ct);
        return (contenu, piece.TypeMime, piece.NomFichier);
    }

    private async Task NotifierDestinatairesAsync(Publication publication, CancellationToken ct)
    {
        var auteur = await _db.Users.FindAsync(publication.AuteurId);
        if (auteur is null) return;

        await _emailService.SendAsync(
            auteur.Email,
            auteur.FullName,
            $"[E-Campus] Nouvelle publication: {publication.Titre}",
            $"<p>Une nouvelle publication a été créée: <b>{publication.Titre}</b></p>" +
            $"<p>{publication.Description}</p>");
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