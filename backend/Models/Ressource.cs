using System.ComponentModel.DataAnnotations;

namespace Backend.Models;

// Types de ressources autorisés (RP-02, RP-06)
public static class TypesRessource
{
    public const string Support = "Support de cours";
    public const string TD = "TD";
    public const string TP = "TP";
    public const string Lien = "Lien";
    public const string Video = "Vidéo";
    public const string Autre = "Autre";

    public static readonly string[] All = [Support, TD, TP, Lien, Video, Autre];
}

// RP-01 : un espace existe automatiquement pour chaque enseignement programmé ;
// RP-02 à RP-06 : publications de ressources par l'enseignant affecté (RG-09).
public class RessourcePedagogique
{
    public int Id { get; set; }

    public int EnseignementId { get; set; }
    public Enseignement Enseignement { get; set; } = null!;

    [Required, MaxLength(200)]
    public string Titre { get; set; } = string.Empty;

    [MaxLength(2000)]
    public string? Description { get; set; }

    [Required, MaxLength(50)]
    public string Type { get; set; } = TypesRessource.Support;

    // RP-03 : organisation par chapitre / thème
    [MaxLength(200)]
    public string? Chapitre { get; set; }

    // Fichier déposé (RP-06 : type et taille limités)
    [MaxLength(255)]
    public string? FichierNom { get; set; }

    [MaxLength(255)]
    public string? FichierChemin { get; set; }

    public long? FichierTaille { get; set; }

    [MaxLength(500)]
    public string? LienExterne { get; set; }

    public int AuteurId { get; set; }
    public User Auteur { get; set; } = null!;

    public DateTime DatePublication { get; set; } = DateTime.UtcNow;

    public bool Visible { get; set; } = true;   // RP-04 : masquer sans supprimer
}
