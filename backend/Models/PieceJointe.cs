using System.ComponentModel.DataAnnotations;

namespace Backend.Models;

public class PieceJointe
{
    public int Id { get; set; }
    public int PublicationId { get; set; }
    public Publication Publication { get; set; } = null!;

    [Required, MaxLength(255)]
    public string NomFichier { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    public string NomStockage { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    public string TypeMime { get; set; } = string.Empty;

    public long Taille { get; set; }
}