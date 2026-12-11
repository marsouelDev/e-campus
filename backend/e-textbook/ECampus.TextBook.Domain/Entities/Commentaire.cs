using ECampus.TextBook.Domain.Common;

namespace ECampus.TextBook.Domain.Entities;

public class Commentaire : BaseEntity
{
    public string Contenu { get; set; } = string.Empty;
    public Guid SeanceId { get; set; }
    public Guid AuteurId { get; set; }
    public DateTime DatePublication { get; set; } = DateTime.UtcNow;
}