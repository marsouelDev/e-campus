using System.ComponentModel.DataAnnotations;

namespace Backend.Models;

public record CreneauRequest(
    int EnseignementId,
    [Required, MaxLength(20)] string Jour,
    TimeOnly HeureDebut,
    TimeOnly HeureFin,
    int? SalleId);

public record CreneauResponse(
    int Id,
    int EnseignementId,
    string Matiere,
    int ClasseId,
    string Classe,
    string Jour,
    TimeOnly HeureDebut,
    TimeOnly HeureFin,
    double Duree,
    int? SalleId,
    string? Salle,
    string Statut,
    List<string> Enseignants)
{
    public static CreneauResponse From(Creneau c) => new(
        c.Id, c.EnseignementId, c.Enseignement.Matiere.Intitule,
        c.ClasseId, c.Classe.Libelle,
        c.Jour, c.HeureDebut, c.HeureFin, Math.Round(c.DureeHeures, 2),
        c.SalleId, c.Salle?.Code, c.Statut,
        c.Enseignement.Affectations
            .Where(a => a.IsActive)
            .Select(a => a.Enseignant.User.FullName)
            .Distinct()
            .ToList());
}

public record IndisponibiliteRequest(
    int EnseignantId,
    DateOnly DateDebut,
    DateOnly DateFin,
    [Required, MaxLength(500)] string Motif);

public record IndisponibiliteResponse(
    int Id,
    int EnseignantId,
    string Enseignant,
    DateOnly DateDebut,
    DateOnly DateFin,
    string Motif,
    string Statut,
    DateTime CreeLe,
    int NbCreneauxImpactes)
{
    public static IndisponibiliteResponse From(Indisponibilite i, int nb = 0) => new(
        i.Id, i.EnseignantId, i.Enseignant.User.FullName,
        i.DateDebut, i.DateFin, i.Motif, i.Statut, i.CreeLe, nb);
}

// ET-05 : report, remplacement par un autre enseignant ou changement de salle
public record AjustementRequest(
    [Required, MaxLength(30)] string Type,
    [Required, MaxLength(500)] string Motif,
    string? NouveauJour,
    TimeOnly? NouvelleHeureDebut,
    TimeOnly? NouvelleHeureFin,
    int? NouvelleSalleId,
    int? NouvelEnseignantId);

public record AjustementResponse(
    int Id,
    int CreneauId,
    string Type,
    string? AncienEtat,
    string? NouvelEtat,
    string Motif,
    string? Auteur,
    DateTime Date)
{
    public static AjustementResponse From(Ajustement a) => new(
        a.Id, a.CreneauId, a.Type,
        $"{a.AncienJour ?? a.Creneau.Jour} {a.AncienneHeureDebut ?? a.Creneau.HeureDebut:HH\\:mm}" +
        $"→{a.AncienneHeureFin ?? a.Creneau.HeureFin:HH\\:mm}" +
        (a.AncienneSalleId is null ? "" : $" en {a.AncienneSalle?.Code}") +
        (a.AncienEnseignantId is null ? "" : $" par {a.AncienEnseignant?.User.FullName}"),
        $"{a.NouveauJour ?? a.Creneau.Jour} {a.NouvelleHeureDebut ?? a.Creneau.HeureDebut:HH\\:mm}" +
        $"→{a.NouvelleHeureFin ?? a.Creneau.HeureFin:HH\\:mm}" +
        (a.NouvelleSalleId is null ? "" : $" en {a.NouvelleSalle?.Code}") +
        (a.NouvelEnseignantId is null ? "" : $" par {a.NouvelEnseignant?.User.FullName}"),
        a.Motif, a.Auteur?.FullName, a.Date);
}
