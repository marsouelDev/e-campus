using System.ComponentModel.DataAnnotations;

namespace Backend.Models;

// Jours de la semaine (ET-01)
public static class JoursSemaine
{
    public static readonly string[] All =
        ["Lundi", "Mardi", "Mercredi", "Jeudi", "Vendredi", "Samedi"];

    public static bool Valide(string jour) => All.Contains(jour, StringComparer.OrdinalIgnoreCase);

    public static string Normaliser(string jour) =>
        All.First(j => j.Equals(jour, StringComparison.OrdinalIgnoreCase));
}

public static class StatutsCreneau
{
    public const string Brouillon = "Brouillon";
    public const string Publie = "Publie";

    public static readonly string[] All = [Brouillon, Publie];
}

// ET-01 : créneau hebdomadaire (jour, heure début/fin, salle, enseignement).
public class Creneau
{
    public int Id { get; set; }

    public int EnseignementId { get; set; }
    public Enseignement Enseignement { get; set; } = null!;

    // Copie de commodité pour les contrôles de conflit et la consultation
    public int ClasseId { get; set; }
    public Classe Classe { get; set; } = null!;

    [Required, MaxLength(20)]
    public string Jour { get; set; } = string.Empty;   // Lundi … Samedi

    public TimeOnly HeureDebut { get; set; }
    public TimeOnly HeureFin { get; set; }

    public int? SalleId { get; set; }
    public Salle? Salle { get; set; }

    [Required, MaxLength(30)]
    public string Statut { get; set; } = StatutsCreneau.Brouillon;

    public DateTime CreeLe { get; set; } = DateTime.UtcNow;

    public double DureeHeures => (double)(HeureFin - HeureDebut).Ticks / TimeSpan.TicksPerHour;
}

// ET-04 : indisponibilité signalée par un enseignant.
public class Indisponibilite
{
    public int Id { get; set; }

    public int EnseignantId { get; set; }
    public TeacherProfile Enseignant { get; set; } = null!;

    public DateOnly DateDebut { get; set; }
    public DateOnly DateFin { get; set; }

    [Required, MaxLength(500)]
    public string Motif { get; set; } = string.Empty;

    [Required, MaxLength(30)]
    public string Statut { get; set; } = "Ouverte";   // Ouverte / Traitee

    public DateTime CreeLe { get; set; } = DateTime.UtcNow;
}

// ET-05 / RG-08 : trace immuable d'un ajustement d'emploi du temps
// (ancien créneau, nouveau créneau, motif, auteur, date).
public class Ajustement
{
    public int Id { get; set; }

    public int CreneauId { get; set; }
    public Creneau Creneau { get; set; } = null!;

    [Required, MaxLength(20)]
    public string Type { get; set; } = string.Empty;   // Report / Remplacement / Changement de salle / Modification

    // Ancien état
    [MaxLength(20)] public string? AncienJour { get; set; }
    public TimeOnly? AncienneHeureDebut { get; set; }
    public TimeOnly? AncienneHeureFin { get; set; }
    public int? AncienneSalleId { get; set; }
    public Salle? AncienneSalle { get; set; }
    public int? AncienEnseignantId { get; set; }
    public TeacherProfile? AncienEnseignant { get; set; }

    // Nouvel état
    [MaxLength(20)] public string? NouveauJour { get; set; }
    public TimeOnly? NouvelleHeureDebut { get; set; }
    public TimeOnly? NouvelleHeureFin { get; set; }
    public int? NouvelleSalleId { get; set; }
    public Salle? NouvelleSalle { get; set; }
    public int? NouvelEnseignantId { get; set; }
    public TeacherProfile? NouvelEnseignant { get; set; }

    [Required, MaxLength(500)]
    public string Motif { get; set; } = string.Empty;

    public int? AuteurId { get; set; }
    public User? Auteur { get; set; }

    public DateTime Date { get; set; } = DateTime.UtcNow;
}
