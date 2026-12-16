using System.ComponentModel.DataAnnotations;

namespace Backend.Models;

//  Structure pédagogique 

public class Filiere
{
    public int Id { get; set; }

    [Required, MaxLength(50)]
    public string Code { get; set; } = string.Empty;

    [Required, MaxLength(150)]
    public string Intitule { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public List<Niveau> Niveaux { get; set; } = [];
    public List<Classe> Classes { get; set; } = [];
}

public class Niveau
{
    public int Id { get; set; }

    [Required, MaxLength(50)]
    public string Code { get; set; } = string.Empty;

    [Required, MaxLength(150)]
    public string Intitule { get; set; } = string.Empty;

    public int FiliereId { get; set; }
    public Filiere Filiere { get; set; } = null!;

    public bool IsActive { get; set; } = true;
}

public class UniteEnseignement
{
    public int Id { get; set; }

    [Required, MaxLength(50)]
    public string Code { get; set; } = string.Empty;

    [Required, MaxLength(200)]
    public string Intitule { get; set; } = string.Empty;

    public int CreditsECTS { get; set; }

    public bool IsActive { get; set; } = true;

    public List<Matiere> Matieres { get; set; } = [];
}

public class Matiere
{
    public int Id { get; set; }

    [Required, MaxLength(50)]
    public string Code { get; set; } = string.Empty;

    [Required, MaxLength(200)]
    public string Intitule { get; set; } = string.Empty;

    // Une matière peut être rattachée à une UE
    public int? UniteEnseignementId { get; set; }
    public UniteEnseignement? UniteEnseignement { get; set; }

    // Volumes horaires prévus en heures 
    public int VolumeHoraireCM { get; set; }
    public int VolumeHoraireTD { get; set; }
    public int VolumeHoraireTP { get; set; }

    public bool IsActive { get; set; } = true;
}

public class Salle
{
    public int Id { get; set; }

    [Required, MaxLength(50)]
    public string Code { get; set; } = string.Empty;

    public int Capacite { get; set; }

    [MaxLength(50)]
    public string? Type { get; set; } 

    [MaxLength(150)]
    public string? Localisation { get; set; }

    public bool IsActive { get; set; } = true;
}

// Inscription d'un étudiant à une classe pour une année (SP-06).
//  un étudiant appartient à une seule classe par année académique.
public class Inscription
{
    public int Id { get; set; }

    public int EtudiantId { get; set; }
    public StudentProfile Etudiant { get; set; } = null!;

    public int ClasseId { get; set; }
    public Classe Classe { get; set; } = null!;

    public int AnneeAcademiqueId { get; set; }
    public AnneeAcademique AnneeAcademique { get; set; } = null!;

    public DateTime DateInscription { get; set; } = DateTime.UtcNow;
}
