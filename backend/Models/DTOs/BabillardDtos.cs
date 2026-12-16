using System.ComponentModel.DataAnnotations;
using Backend.Models.Enums;

namespace Backend.Models.DTOs;

public record CiblageDto(
    TypeCible Type,
    string CibleId,
    string? Libelle);

public record PublicationCreateDto(
    [Required, MaxLength(200)] string Titre,
    [Required, MaxLength(4000)] string Description,
    DateTime? DatePublication,
    DateTime? DateExpiration,
    [Required] List<CiblageDto> Ciblages,
    bool EnBrouillon = false);

public record PublicationUpdateDto(
    [Required, MaxLength(200)] string Titre,
    [Required, MaxLength(4000)] string Description,
    DateTime? DateExpiration,
    [Required] List<CiblageDto> Ciblages);

public record PieceJointeDto(
    int Id,
    string NomFichier,
    string TypeMime,
    long Taille);

// ✅ PublicationDto : UN SEUL EstModifiable (à la bonne place)
public record PublicationDto(
    int Id,
    string Titre,
    string Description,
    int AuteurId,
    string AuteurNom,
    DateTime DatePublication,
    DateTime? DateExpiration,
    StatutPublication Statut,
    bool EstModifiable,
    List<CiblageDto> Ciblages,
    List<PieceJointeDto> PiecesJointes);

// ✅ PublicationListeDto : AJOUT de EstModifiable
public record PublicationListeDto(
    int Id,
    string Titre,
    string Extrait,
    string AuteurNom,
    DateTime DatePublication,
    DateTime? DateExpiration,
    int NbPiecesJointes,
    List<string> CiblesLibelles,
    bool EstModifiable);

public record FiltrePublications(
    DateTime? Du,
    DateTime? Au,
    string? ClasseId,
    string? EnseignementId,
    string? MatiereId,
    string? Recherche,
    bool InclureArchivees = false,
    int Page = 1,
    int Taille = 20);

public record ResultatPagine<T>(
    int Total,
    int Page,
    int Taille,
    IReadOnlyList<T> Items);