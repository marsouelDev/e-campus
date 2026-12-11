using System.ComponentModel.DataAnnotations;

namespace Frontend.Models;

// ---------- Programmation et affectations (PC-01 à PC-07) ----------

public sealed record Affectation(
    int Id, int EnseignementId, int EnseignantId, string Enseignant, string? Matricule,
    string Role, DateTime DateDebut, DateTime? DateFin, bool IsActive);

public sealed record Enseignement(
    int Id, int MatiereId, string MatiereCode, string Matiere,
    int ClasseId, string Classe, int AnneeAcademiqueId, string Annee,
    int? PeriodeId, string? Periode,
    int VolumeHoraireCM, int VolumeHoraireTD, int VolumeHoraireTP,
    int? EnseignantResponsableId, string? EnseignantResponsable,
    bool IsActive, DateTime CreeLe,
    List<Affectation> Affectations, int NbCreneaux, int NbRessources)
{
    public int VolumeTotal => VolumeHoraireCM + VolumeHoraireTD + VolumeHoraireTP;
}

// ---------- Emplois du temps (ET-01 à ET-08) ----------

public static class Jours
{
    public static readonly string[] All = ["Lundi", "Mardi", "Mercredi", "Jeudi", "Vendredi", "Samedi"];
}

public sealed record Creneau(
    int Id, int EnseignementId, string Matiere, int ClasseId, string Classe,
    string Jour, TimeOnly HeureDebut, TimeOnly HeureFin, double Duree,
    int? SalleId, string? Salle, string Statut, List<string> Enseignants);

public sealed record Indisponibilite(
    int Id, int EnseignantId, string Enseignant, DateOnly DateDebut, DateOnly DateFin,
    string Motif, string Statut, DateTime CreeLe, int NbCreneauxImpactes);

public sealed record Ajustement(
    int Id, int CreneauId, string Type, string? AncienEtat, string? NouvelEtat,
    string Motif, string? Auteur, DateTime Date);

// ---------- Ressources pédagogiques (RP-01 à RP-06) ----------

public sealed record Ressource(
    int Id, int EnseignementId, string Titre, string? Description, string Type,
    string? Chapitre, string? FichierNom, long? FichierTaille, string? LienExterne,
    int AuteurId, string Auteur, DateTime DatePublication, bool Visible);

// ---------- Tableau de bord (CO-03) ----------

public sealed record TableauDeBord(
    Annee? AnneeActive,
    Compteurs Compteurs,
    List<AlerteItem> NonAffectes,
    List<AlerteItem> SansCreneau,
    List<VolumeDepasse> VolumesDepasses,
    List<Indisponibilite> Indisponibilites);

public sealed record Compteurs(
    int Enseignements, int NonAffectes, int SansCreneau, int VolumesDepasses,
    int Classes, int Etudiants, int Enseignants, int Salles,
    int Creneaux, int CreneauxPublies, int IndisponibilitesOuvertes);

public sealed record AlerteItem(int Id, string Matiere, string Classe);

public sealed record VolumeDepasse(int Id, string Matiere, string Classe, int Prevu, double Planifie);

// ---------- Formulaires ----------

public sealed class EnseignementForm
{
    public int? Id { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Matière requise.")]
    public int MatiereId { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Classe requise.")]
    public int ClasseId { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Année requise.")]
    public int AnneeAcademiqueId { get; set; }
    public int? PeriodeId { get; set; }
    [Range(0, 400)] public int VolumeHoraireCM { get; set; }
    [Range(0, 400)] public int VolumeHoraireTD { get; set; }
    [Range(0, 400)] public int VolumeHoraireTP { get; set; }
    public bool IsEdit => Id.HasValue;
}

public sealed class CreneauForm
{
    public int? Id { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Enseignement requis.")]
    public int EnseignementId { get; set; }
    [Required(ErrorMessage = "Jour requis.")]
    public string Jour { get; set; } = "Lundi";
    [Required] public TimeOnly HeureDebut { get; set; } = new(8, 0);
    [Required] public TimeOnly HeureFin { get; set; } = new(10, 0);
    public int? SalleId { get; set; }
}

public sealed class IndisponibiliteForm
{
    [Range(1, int.MaxValue)] public int EnseignantId { get; set; }
    [Required(ErrorMessage = "Date de début requise.")] public DateOnly? DateDebut { get; set; }
    [Required(ErrorMessage = "Date de fin requise.")] public DateOnly? DateFin { get; set; }
    [Required(ErrorMessage = "Motif requis."), StringLength(500)]
    public string Motif { get; set; } = "";
}

public sealed class AjustementForm
{
    [Required] public string Type { get; set; } = "Report";
    [Required(ErrorMessage = "Motif requis."), StringLength(500)]
    public string Motif { get; set; } = "";
    public string? NouveauJour { get; set; }
    public TimeOnly? NouvelleHeureDebut { get; set; }
    public TimeOnly? NouvelleHeureFin { get; set; }
    public int? NouvelleSalleId { get; set; }
    public int? NouvelEnseignantId { get; set; }
}

// Variantes « texte » pour les champs horaires des formulaires Blazor
public sealed class CreneauFormEdt
{
    public int? Id { get; set; }
    public int EnseignementId { get; set; }
    public string Jour { get; set; } = "Lundi";
    public string HeureDebutText { get; set; } = "08:00";
    public string HeureFinText { get; set; } = "10:00";
    public int? SalleId { get; set; }
}

public sealed class AjustementFormEdt
{
    public string Type { get; set; } = "Report";
    public string Motif { get; set; } = "";
    public string? NouveauJour { get; set; }
    public string? NouvelleHeureDebutText { get; set; }
    public string? NouvelleHeureFinText { get; set; }
    public int? NouvelleSalleId { get; set; }
    public int? NouvelEnseignantId { get; set; }
}
