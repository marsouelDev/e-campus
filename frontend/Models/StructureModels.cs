using System.ComponentModel.DataAnnotations;

namespace Frontend.Models;

// ---------- Structure pédagogique (SP-01 à SP-06) ----------

public sealed record Niveau(int Id, string Code, string Intitule, int FiliereId, bool IsActive);

public sealed record Filiere(
    int Id, string Code, string Intitule, bool IsActive, List<Niveau> Niveaux);

public sealed record Matiere(
    int Id, string Code, string Intitule, int? UniteEnseignementId, string? Unite,
    int VolumeHoraireCM, int VolumeHoraireTD, int VolumeHoraireTP, bool IsActive)
{
    public int VolumeTotal => VolumeHoraireCM + VolumeHoraireTD + VolumeHoraireTP;
}

public sealed record Unite(
    int Id, string Code, string Intitule, int CreditsECTS, bool IsActive, List<Matiere> Matieres);

public sealed record Salle(
    int Id, string Code, int Capacite, string? Type, string? Localisation, bool IsActive);

public sealed record ClasseAcademique(
    int Id, string Code, string Libelle,
    int? FiliereId, string? Filiere,
    int? NiveauId, string? Niveau,
    int? AnneeAcademiqueId, string? Annee,
    bool IsActive, int NbEtudiants);

public sealed record Inscription(
    int Id, int EtudiantId, string Matricule, string Etudiant, string? Email,
    int ClasseId, string Classe, int AnneeAcademiqueId, string Annee, DateTime DateInscription);

public sealed record Enseignant(
    int UserId, string Matricule, string Nom, string? Email,
    string? Specialites, string? Statut, bool IsActive, int NbEnseignements);

// ---------- Formulaires ----------

public sealed class FiliereForm
{
    public int? Id { get; set; }
    [Required(ErrorMessage = "Le code est requis."), StringLength(50)]
    public string Code { get; set; } = "";
    [Required(ErrorMessage = "L'intitulé est requis."), StringLength(150)]
    public string Intitule { get; set; } = "";
    public bool IsEdit => Id.HasValue;
    public static FiliereForm From(Filiere f) => new() { Id = f.Id, Code = f.Code, Intitule = f.Intitule };
}

public sealed class NiveauForm
{
    public int? Id { get; set; }
    public int FiliereId { get; set; }
    [Required(ErrorMessage = "Le code est requis."), StringLength(50)]
    public string Code { get; set; } = "";
    [Required(ErrorMessage = "L'intitulé est requis."), StringLength(150)]
    public string Intitule { get; set; } = "";
    public static NiveauForm Create(int filiereId) => new() { FiliereId = filiereId };
    public static NiveauForm From(Niveau n) => new()
    { Id = n.Id, FiliereId = n.FiliereId, Code = n.Code, Intitule = n.Intitule };
}

public sealed class UniteForm
{
    public int? Id { get; set; }
    [Required(ErrorMessage = "Le code est requis."), StringLength(50)]
    public string Code { get; set; } = "";
    [Required(ErrorMessage = "L'intitulé est requis."), StringLength(200)]
    public string Intitule { get; set; } = "";
    [Range(0, 60, ErrorMessage = "0 à 60 ECTS.")]
    public int CreditsECTS { get; set; }
    public bool IsEdit => Id.HasValue;
    public static UniteForm From(Unite u) => new()
    { Id = u.Id, Code = u.Code, Intitule = u.Intitule, CreditsECTS = u.CreditsECTS };
}

public sealed class MatiereForm
{
    public int? Id { get; set; }
    [Required(ErrorMessage = "Le code est requis."), StringLength(50)]
    public string Code { get; set; } = "";
    [Required(ErrorMessage = "L'intitulé est requis."), StringLength(200)]
    public string Intitule { get; set; } = "";
    public int? UniteEnseignementId { get; set; }
    [Range(0, 400)] public int VolumeHoraireCM { get; set; }
    [Range(0, 400)] public int VolumeHoraireTD { get; set; }
    [Range(0, 400)] public int VolumeHoraireTP { get; set; }
    public bool IsEdit => Id.HasValue;
    public static MatiereForm From(Matiere m) => new()
    {
        Id = m.Id, Code = m.Code, Intitule = m.Intitule, UniteEnseignementId = m.UniteEnseignementId,
        VolumeHoraireCM = m.VolumeHoraireCM, VolumeHoraireTD = m.VolumeHoraireTD,
        VolumeHoraireTP = m.VolumeHoraireTP
    };
}

public sealed class SalleForm
{
    public int? Id { get; set; }
    [Required(ErrorMessage = "Le code est requis."), StringLength(50)]
    public string Code { get; set; } = "";
    [Range(1, 5000, ErrorMessage = "Capacité entre 1 et 5000.")]
    public int Capacite { get; set; } = 30;
    [StringLength(50)] public string? Type { get; set; }
    [StringLength(150)] public string? Localisation { get; set; }
    public bool IsEdit => Id.HasValue;
    public static SalleForm From(Salle s) => new()
    { Id = s.Id, Code = s.Code, Capacite = s.Capacite, Type = s.Type, Localisation = s.Localisation };
}

public sealed class ClasseAcademiqueForm
{
    public int? Id { get; set; }
    [Required(ErrorMessage = "Le code est requis."), StringLength(50)]
    public string Code { get; set; } = "";
    [Required(ErrorMessage = "Le libellé est requis."), StringLength(150)]
    public string Libelle { get; set; } = "";
    public int? FiliereId { get; set; }
    public int? NiveauId { get; set; }
    public int? AnneeAcademiqueId { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsEdit => Id.HasValue;
    public static ClasseAcademiqueForm From(ClasseAcademique c) => new()
    {
        Id = c.Id, Code = c.Code, Libelle = c.Libelle,
        FiliereId = c.FiliereId, NiveauId = c.NiveauId, AnneeAcademiqueId = c.AnneeAcademiqueId,
        IsActive = c.IsActive
    };
}

public sealed class InscriptionForm
{
    [Range(1, int.MaxValue, ErrorMessage = "Choisissez un étudiant.")]
    public int EtudiantId { get; set; }
}

public sealed class EnseignantForm
{
    [StringLength(150)] public string? Specialites { get; set; }
    [StringLength(30)] public string? Statut { get; set; }
}

// Réponse de GET /api/v1/enseignants/{id}/surcharges (PC-05)
public sealed record ChargeView(
    Enseignant enseignant,
    int heuresAffectees,
    int heuresDisponibles,
    bool enSurcharge,
    List<ChargeDetail> detail);

public sealed record ChargeDetail(
    int enseignementId,
    string matiere,
    string classe,
    string annee,
    int heures);
