using System.ComponentModel.DataAnnotations;

namespace Backend.Models;


public class Commentaire
{
    public int Id { get; set; }

    [Required]
    public string Contenu { get; set; } = string.Empty;

    public int SeanceId { get; set; }

    public int AuteurId { get; set; }

    public DateTime DatePublication { get; set; } = DateTime.UtcNow;

    public Seance? Seance { get; set; }

    public User? Auteur { get; set; }
}
