using System.ComponentModel.DataAnnotations;
using Backend.Models.Enums;

namespace Backend.Models.DTOs;

/// <summary>Formulaire de création d'une séance.</summary>
public record CreateSeanceDto(
    DateTime Date,
    TimeSpan HeureDebut,
    TimeSpan HeureFin,
    [Required] string Contenu,
    string? TravailDonne,
    Guid? MatiereId,
    [Range(1, int.MaxValue)] int ClasseId,
    [Range(1, int.MaxValue)] int EnseignantId);

/// <summary>Formulaire de modification d'une séance existante.</summary>
public record UpdateSeanceDto(
    DateTime Date,
    TimeSpan HeureDebut,
    TimeSpan HeureFin,
    [Required] string Contenu,
    string? TravailDonne,
    Guid? MatiereId,
    [Range(1, int.MaxValue)] int ClasseId,
    [Range(1, int.MaxValue)] int EnseignantId);

/// <summary>Filtres de la liste des séances (query string).</summary>
public record FiltreSeances(
    int? ClasseId,
    int? EnseignantId,
    StatutSeance? Statut);

/// <summary>Commentaire ajouté à une séance. L'auteur vient du token JWT.</summary>
public record CommentaireDto([Required] string Contenu);

/// <summary>Motif de rejet d'une séance.</summary>
public record RejectionDto([Required] string Motif);

/// <summary>Nouvelles date et heures d'une séance reportée.</summary>
public record ReportSeanceDto(
    DateTime NouvelleDate,
    TimeSpan NouvelleHeureDebut,
    TimeSpan NouvelleHeureFin);

public record CommentaireResponse(
    int Id,
    string Contenu,
    int AuteurId,
    string? AuteurNom,
    DateTime DatePublication);

public record SeanceResponse(
    int Id,
    DateTime Date,
    TimeSpan HeureDebut,
    TimeSpan HeureFin,
    string Contenu,
    string TravailDonne,
    StatutSeance Statut,
    Guid? MatiereId,
    int ClasseId,
    string? ClasseLibelle,
    int EnseignantId,
    string? EnseignantNom,
    DateTime CreeLe,
    DateTime? ModifieLe,
    IReadOnlyList<CommentaireResponse> Commentaires)
{
    public static SeanceResponse From(Seance s) => new(
        s.Id,
        s.Date,
        s.HeureDebut,
        s.HeureFin,
        s.Contenu,
        s.TravailDonne,
        s.Statut,
        s.MatiereId,
        s.ClasseId,
        s.Classe?.Libelle,
        s.EnseignantId,
        s.Enseignant?.FullName,
        s.CreeLe,
        s.ModifieLe,
        s.Commentaires
            .OrderBy(c => c.DatePublication)
            .Select(c => new CommentaireResponse(
                c.Id, c.Contenu, c.AuteurId, c.Auteur?.FullName, c.DatePublication))
            .ToList());
}
