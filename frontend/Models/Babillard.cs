using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components.Forms;  // ✅ AJOUTÉ

namespace Frontend.Models;

// ✅ Correspond à PublicationListeDto du backend
public sealed record PublicationListeDto(
    int Id,
    string Titre,
    string Extrait,
    string AuteurNom,
    DateTime DatePublication,
    DateTime? DateExpiration,
    int NbPiecesJointes,
    List<string> CiblesLibelles);

// ✅ Correspond à PublicationDto du backend
public sealed record PublicationDto(
    int Id,
    string Titre,
    string Description,
    int AuteurId,
    string AuteurNom,
    DateTime DatePublication,
    DateTime? DateExpiration,
    string Statut,
    bool EstModifiable,
    List<CiblageDto> Ciblages,
    List<PieceJointeDto> PiecesJointes);

// ✅ Correspond à CiblageDto du backend
public sealed record CiblageDto(string Type, string CibleId, string? Libelle);

// ✅ Correspond à PieceJointeDto du backend
public sealed record PieceJointeDto(int Id, string NomFichier, string TypeMime, long Taille);

// ✅ Correspond à ResultatPagine<T>
public sealed record ResultatPagine<T>(int Total, int Page, int Taille, IReadOnlyList<T> Items);

// ✅ Formulaire de création (multipart/form-data)
public sealed class PublicationForm
{
    [Required(ErrorMessage = "Le titre est obligatoire")]
    [StringLength(200, MinimumLength = 5, ErrorMessage = "Entre 5 et 200 caractères")]
    public string Titre { get; set; } = "";

    [Required(ErrorMessage = "La description est obligatoire")]
    [StringLength(4000, MinimumLength = 10, ErrorMessage = "Entre 10 et 4000 caractères")]
    public string Description { get; set; } = "";

    public DateTime? DatePublication { get; set; }
    public DateTime? DateExpiration { get; set; }
    public bool EnBrouillon { get; set; }

    // ✅ Ciblage : liste de (Type, CibleId, Libelle)
    public List<CiblageDto> Ciblages { get; set; } = [];

    // ✅ Fichiers uploadés (pour le formulaire multipart)
    public List<IBrowserFile> Fichiers { get; set; } = [];
}

// ✅ Formulaire de réponse (si tu ajoutes les réponses plus tard)
public sealed class ReponseForm
{
    [Required(ErrorMessage = "La réponse est obligatoire")]
    [StringLength(3000, MinimumLength = 5, ErrorMessage = "Entre 5 et 3000 caractères")]
    public string Contenu { get; set; } = "";
}

// ✅ Catégories pour le ciblage
public static class TypeCible
{
    public const string Classe = "Classe";
    public const string Enseignement = "Enseignement";
    public const string Matiere = "Matiere";
    public const string Profil = "Profil";

    public static readonly string[] All = [Classe, Enseignement, Matiere, Profil];

    public static string Label(string type) => type switch
    {
        Classe => "Classe",
        Enseignement => "Enseignement",
        Matiere => "Matière",
        Profil => "Profil",
        _ => type,
    };
}

public static class StatutPublication
{
    public const string Brouillon = "Brouillon";
    public const string Publiee = "Publiee";
    public const string Archivee = "Archivee";

    public static string Label(string statut) => statut switch
    {
        Brouillon => "Brouillon",
        Publiee => "Publiée",
        Archivee => "Archivée",
        _ => statut,
    };

    public static string BadgeClass(string statut) => statut switch
    {
        Brouillon => "text-bg-secondary",
        Publiee => "text-bg-success",
        Archivee => "text-bg-warning",
        _ => "text-bg-secondary"
    };
}