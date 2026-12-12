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

    // Navigation
    public ICollection<StudentProfile> Etudiants { get; set; } = [];
}