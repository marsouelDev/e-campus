using System.ComponentModel.DataAnnotations;

namespace Frontend.Models;

// Valeurs réelles des rôles émises par le backend (backend/Models/Roles.cs).
// Attention : le « Responsable » du backend s'appelle « ResponsableAcademique ».
public static class AcademieRoles
{
    public const string Admin = "Admin";
    public const string Responsable = "ResponsableAcademique";
    public const string Enseignant = "Enseignant";
    public const string Etudiant = "Etudiant";

    // Lecture des pages du module e-Académie
    public const string ReadAll = "Admin,ResponsableAcademique,Enseignant,Etudiant";
    public const string ReadAdminResponsable = "Admin,ResponsableAcademique";

    // Actions (création / modification / suppression) : Responsable uniquement
    public const string Edit = "ResponsableAcademique";

    // Emploi du temps : le Responsable gère les créneaux, l'Enseignant peut
    // créer des ajustements et signaler des indisponibilités.
    public const string EdtActions = "ResponsableAcademique,Enseignant";

    // Ressources pédagogiques (RP-02, RG-09) : l'enseignant affecté publie
    // dans l'espace de son enseignement ; Responsable et Admin aussi.
    public const string PublishRessources = "Admin,ResponsableAcademique,Enseignant";

    // Conservé pour compatibilité
    public const string Manage = "Admin,ResponsableAcademique";
}

public static class StatutsAnnee
{
    public const string Brouillon = "Brouillon";
    public const string Active = "Active";
    public const string Cloturee = "Cloturee";

    public static string Label(string statut) => statut switch
    {
        Active => "Active",
        Cloturee => "Clôturée",
        _ => "Brouillon"
    };

    public static string Badge(string statut) => statut switch
    {
        Active => "text-bg-success",
        Cloturee => "text-bg-dark",
        _ => "text-bg-secondary"
    };
}

public sealed record Periode(int Id, string Libelle, DateOnly DateDebut, DateOnly DateFin);

public sealed record Annee(
    int Id,
    string Libelle,
    DateOnly DateDebut,
    DateOnly DateFin,
    string Statut,
    DateTime CreatedAt,
    List<Periode> Periodes)
{
    public bool EstActive => Statut == StatutsAnnee.Active;
    public bool EstCloturee => Statut == StatutsAnnee.Cloturee;
}

public sealed class AnneeForm
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Le libellé est requis.")]
    [StringLength(100, ErrorMessage = "100 caractères maximum.")]
    public string Libelle { get; set; } = "";

    [Required(ErrorMessage = "La date de début est requise.")]
    public DateOnly? DateDebut { get; set; }

    [Required(ErrorMessage = "La date de fin est requise.")]
    public DateOnly? DateFin { get; set; }

    public bool IsEdit => Id.HasValue;

    public static AnneeForm From(Annee a) => new()
    {
        Id = a.Id,
        Libelle = a.Libelle,
        DateDebut = a.DateDebut,
        DateFin = a.DateFin
    };
}

public sealed class PeriodeForm
{
    public int? Id { get; set; }
    public int AnneeId { get; set; }

    [Required(ErrorMessage = "Le libellé est requis.")]
    [StringLength(100, ErrorMessage = "100 caractères maximum.")]
    public string Libelle { get; set; } = "";

    [Required(ErrorMessage = "La date de début est requise.")]
    public DateOnly? DateDebut { get; set; }

    [Required(ErrorMessage = "La date de fin est requise.")]
    public DateOnly? DateFin { get; set; }

    public bool IsEdit => Id.HasValue;

    public static PeriodeForm From(int anneeId, Periode p) => new()
    {
        Id = p.Id,
        AnneeId = anneeId,
        Libelle = p.Libelle,
        DateDebut = p.DateDebut,
        DateFin = p.DateFin
    };
}

public sealed record JournalEntry(
    int Id,
    int? UtilisateurId,
    string? Utilisateur,
    string Action,
    string Entite,
    int? EntiteId,
    string? Details,
    DateTime Date);
