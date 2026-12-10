using System.ComponentModel.DataAnnotations;

namespace Backend.Models;

// Statuts du cycle de vie d'une année académique (RG-01, RG-10)
public static class StatutsAnnee
{
    public const string Brouillon = "Brouillon";
    public const string Active = "Active";
    public const string Cloturee = "Cloturee";

    public static readonly string[] All = [Brouillon, Active, Cloturee];
}

public class AnneeAcademique
{
    public int Id { get; set; }

    [Required, MaxLength(100)]
    public string Libelle { get; set; } = string.Empty;   // ex. « 2026-2027 »

    public DateOnly DateDebut { get; set; }
    public DateOnly DateFin { get; set; }

    // Brouillon / Active / Cloturee — une seule année active à la fois (RG-01)
    [Required, MaxLength(30)]
    public string Statut { get; set; } = StatutsAnnee.Brouillon;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<Periode> Periodes { get; set; } = [];
}

// Sous-découpage de l'année : semestres ou trimestres (EA-04)
public class Periode
{
    public int Id { get; set; }

    [Required, MaxLength(100)]
    public string Libelle { get; set; } = string.Empty;   // ex. « Semestre 1 »

    public DateOnly DateDebut { get; set; }
    public DateOnly DateFin { get; set; }

    public int AnneeAcademiqueId { get; set; }
    public AnneeAcademique AnneeAcademique { get; set; } = null!;
}
