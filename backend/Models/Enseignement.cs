using System.ComponentModel.DataAnnotations;

namespace Backend.Models;

// Rôles d'une affectation (RG-03, RG-12)
public static class RolesAffectation
{
    public const string Principal = "Principal";
    public const string Remplacant = "Remplacant";

    public static readonly string[] All = [Principal, Remplacant];
}

// PC-01 : un enseignement associe une matière, une classe, une année et une
// période (RG-03) et porte les volumes horaires prévus CM/TD/TP (PC-02).
public class Enseignement
{
    public int Id { get; set; }

    public int MatiereId { get; set; }
    public Matiere Matiere { get; set; } = null!;

    public int ClasseId { get; set; }
    public Classe Classe { get; set; } = null!;

    public int AnneeAcademiqueId { get; set; }
    public AnneeAcademique AnneeAcademique { get; set; } = null!;

    public int? PeriodeId { get; set; }
    public Periode? Periode { get; set; }

    // Volumes horaires prévus en heures (PC-02, RG-07)
    public int VolumeHoraireCM { get; set; }
    public int VolumeHoraireTD { get; set; }
    public int VolumeHoraireTP { get; set; }

    public int? EnseignantResponsableId { get; set; }
    public TeacherProfile? EnseignantResponsable { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime CreeLe { get; set; } = DateTime.UtcNow;

    public List<Affectation> Affectations { get; set; } = [];
    public List<Creneau> Creneaux { get; set; } = [];
    public List<RessourcePedagogique> Ressources { get; set; } = [];

    public int VolumeTotal => VolumeHoraireCM + VolumeHoraireTD + VolumeHoraireTP;
}

// PC-03 / PC-04 : lien enseignant → enseignement, avec historique
// (DateFin + IsActive = affectation clôturée, jamais supprimée).
public class Affectation
{
    public int Id { get; set; }

    public int EnseignementId { get; set; }
    public Enseignement Enseignement { get; set; } = null!;

    public int EnseignantId { get; set; }
    public TeacherProfile Enseignant { get; set; } = null!;

    [Required, MaxLength(30)]
    public string Role { get; set; } = RolesAffectation.Principal;

    public DateTime DateDebut { get; set; } = DateTime.UtcNow;
    public DateTime? DateFin { get; set; }

    public bool IsActive { get; set; } = true;
}
