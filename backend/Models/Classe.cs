using System.ComponentModel.DataAnnotations;

namespace Backend.Models;

public class Classe
{
    public int Id { get; set; }

    [Required, MaxLength(50)]
    public string Code { get; set; } = string.Empty;   

    [Required, MaxLength(150)]
    public string Libelle { get; set; } = string.Empty; 

    [MaxLength(100)]
    public string? Niveau { get; set; }  

    [MaxLength(100)]
    public string? Filiere { get; set; } 

    public bool IsActive { get; set; } = true;
    public DateTime CreeLe { get; set; } = DateTime.UtcNow;

    // --- Rattachement pédagogique (SP-02, additif e-Académie) ---
    // Les chaînes Niveau/Filiere ci-dessus restent pour e-Babillard ;
    // ces FK servent au module e-Académie (RG-02 : classe ↔ filière/niveau/année).
    public int? FiliereId { get; set; }
    public Filiere? FiliereRef { get; set; }

    public int? NiveauId { get; set; }
    public Niveau? NiveauRef { get; set; }

    public int? AnneeAcademiqueId { get; set; }
    public AnneeAcademique? AnneeAcademique { get; set; }

    // Navigation
    public ICollection<StudentProfile> Etudiants { get; set; } = [];
    public List<Inscription> Inscriptions { get; set; } = [];
}