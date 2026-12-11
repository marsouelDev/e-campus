namespace ECampus.TextBook.API.DTOs;

/// <summary>
/// Formulaire pour créer une nouvelle séance.
/// C'est ce que le Frontend (ou Swagger) envoie à l'API.
/// </summary>
public class CreateSeanceDto
{
    /// <summary>
    /// La date du cours (ex: 2026-12-09).
    /// </summary>
    public DateTime Date { get; set; }

    /// <summary>
    /// L'heure de début (ex: 08:00:00).
    /// </summary>
    public TimeSpan HeureDebut { get; set; }

    /// <summary>
    /// L'heure de fin (ex: 10:00:00).
    /// </summary>
    public TimeSpan HeureFin { get; set; }

    /// <summary>
    /// Le contenu du cours enseigné.
    /// </summary>
    public string Contenu { get; set; } = string.Empty;

    /// <summary>
    /// Les devoirs ou travaux donnés aux élèves.
    /// </summary>
    public string TravailDonne { get; set; } = string.Empty;

    /// <summary>
    /// Identifiant de la matière (viendra de e-Académie).
    /// </summary>
    public Guid MatiereId { get; set; }

    /// <summary>
    /// Identifiant de la classe (viendra de e-Académie).
    /// </summary>
    public Guid ClasseId { get; set; }

    /// <summary>
    /// Identifiant de l'enseignant (viendra de e-Babillard).
    /// </summary>
    public Guid EnseignantId { get; set; }
}