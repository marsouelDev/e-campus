using System.ComponentModel.DataAnnotations;

namespace Backend.Models;

public record AnneeRequest(
    [Required, MaxLength(100)] string Libelle,
    DateOnly DateDebut,
    DateOnly DateFin);

public record PeriodeRequest(
    [Required, MaxLength(100)] string Libelle,
    DateOnly DateDebut,
    DateOnly DateFin);

public record PeriodeResponse(int Id, string Libelle, DateOnly DateDebut, DateOnly DateFin)
{
    public static PeriodeResponse From(Periode p) => new(p.Id, p.Libelle, p.DateDebut, p.DateFin);
}

public record AnneeResponse(
    int Id,
    string Libelle,
    DateOnly DateDebut,
    DateOnly DateFin,
    string Statut,
    DateTime CreatedAt,
    List<PeriodeResponse> Periodes)
{
    public static AnneeResponse From(AnneeAcademique a) => new(
        a.Id,
        a.Libelle,
        a.DateDebut,
        a.DateFin,
        a.Statut,
        a.CreatedAt,
        a.Periodes
            .OrderBy(p => p.DateDebut)
            .ThenBy(p => p.Id)
            .Select(PeriodeResponse.From)
            .ToList());
}

public record JournalResponse(
    int Id,
    int? UtilisateurId,
    string? Utilisateur,
    string Action,
    string Entite,
    int? EntiteId,
    string? Details,
    DateTime Date)
{
    public static JournalResponse From(Journal j) => new(
        j.Id, j.UtilisateurId, j.Utilisateur, j.Action, j.Entite, j.EntiteId, j.Details, j.Date);
}
