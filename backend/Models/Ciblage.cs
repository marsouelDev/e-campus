using System.ComponentModel.DataAnnotations;
using Backend.Models.Enums;

namespace Backend.Models;

public class Ciblage
{
    public int Id { get; set; }
    public int PublicationId { get; set; }
    public Publication Publication { get; set; } = null!;

    public TypeCible Type { get; set; }

    [Required, MaxLength(64)]
    public string CibleId { get; set; } = string.Empty;  // Id e-Académie ou code rôle

    [MaxLength(150)]
    public string? Libelle { get; set; }
}