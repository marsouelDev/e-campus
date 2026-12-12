using System.ComponentModel.DataAnnotations;

namespace Backend.Models;

// Trace d'une action sensible. Écrit par JournalService, jamais modifié ni supprimé.
public class Journal
{
    public int Id { get; set; }

    public int? UtilisateurId { get; set; }

    [MaxLength(150)]
    public string? Utilisateur { get; set; }   // email de l'auteur

    [Required, MaxLength(100)]
    public string Action { get; set; } = string.Empty;   // ex. « Activation »

    [Required, MaxLength(100)]
    public string Entite { get; set; } = string.Empty;   // ex. « AnneeAcademique »

    public int? EntiteId { get; set; }

    [MaxLength(1000)]
    public string? Details { get; set; }

    public DateTime Date { get; set; } = DateTime.UtcNow;
}
