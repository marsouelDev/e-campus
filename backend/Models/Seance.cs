using System.ComponentModel.DataAnnotations;
using Backend.Models.Enums;

namespace Backend.Models;

public class Seance
{
    public int Id { get; set; }

    public DateTime Date { get; set; }

    public TimeSpan HeureDebut { get; set; }

    public TimeSpan HeureFin { get; set; }

    [Required]
    public string Contenu { get; set; } = string.Empty;

    public string TravailDonne { get; set; } = string.Empty;

    public StatutSeance Statut { get; set; } = StatutSeance.Programmee;

    /// <summary>Référence externe vers une matière (module e-Académie, pas encore disponible).</summary>
    public Guid? MatiereId { get; set; }

    public int ClasseId { get; set; }

    public int EnseignantId { get; set; }

    public DateTime CreeLe { get; set; } = DateTime.UtcNow;

    public DateTime? ModifieLe { get; set; }

    public Classe? Classe { get; set; }

    public User? Enseignant { get; set; }

    public ICollection<Commentaire> Commentaires { get; set; } = [];

    public void MarquerCommeModifiee() => ModifieLe = DateTime.UtcNow;

    public int? CreneauId { get; set; }

    public Creneau? Creneau { get; set; }
}
