using System.ComponentModel.DataAnnotations;

namespace Backend.Models;

// Types de ressources autorisés 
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

// un espace existe automatiquement pour chaque enseignement programmé ;
//  publications de ressources par l'enseignant affecté.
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

    //  organisation par chapitre / thème
    [MaxLength(200)]
    public string? Chapitre { get; set; }

    // Fichier déposé 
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

    public bool Visible { get; set; } = true;   //  masquer sans supprimer
}
