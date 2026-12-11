using ECampus.TextBook.Domain.Common;
using ECampus.TextBook.Domain.Enums;

namespace ECampus.TextBook.Domain.Entities;

public class Seance : BaseEntity
{
    public DateTime Date { get; set; }
    public TimeSpan HeureDebut { get; set; }
    public TimeSpan HeureFin { get; set; }
    public string Contenu { get; set; } = string.Empty;
    public string TravailDonne { get; set; } = string.Empty;
    public StatutSeance Statut { get; set; } = StatutSeance.Programmee;
    public Guid MatiereId { get; set; }
    public Guid ClasseId { get; set; }
    public Guid EnseignantId { get; set; }

    public ICollection<Commentaire> Commentaires { get; set; } = new List<Commentaire>();
}