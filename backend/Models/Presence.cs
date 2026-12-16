using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Backend.Models.Enums;

namespace Backend.Models;

public class Presence
{
    [Key]
    public int Id { get; set; }

    [Required]
    public int SeanceId { get; set; }
    [ForeignKey(nameof(SeanceId))]
    public Seance Seance { get; set; } = null!;

    [Required]
    public int EtudiantId { get; set; }
    [ForeignKey(nameof(EtudiantId))]
    public User Etudiant { get; set; } = null!;

    [Required]
    public StatutPresence Statut { get; set; } = StatutPresence.NonMarque;

    public DateTime? HeureMarquage { get; set; }

    [StringLength(255)]
    public string? Motif { get; set; }

    [Required]
    public int MarqueParId { get; set; }
    [ForeignKey(nameof(MarqueParId))]
    public User MarquePar { get; set; } = null!;
}