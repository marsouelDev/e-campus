namespace ECampus.TextBook.API.DTOs;

/// <summary>
/// Formulaire pour modifier une séance existante.
/// Similaire au CreateSeanceDto mais sans les champs en lecture seule.
/// </summary>
public class UpdateSeanceDto
{
    public DateTime Date { get; set; }
    public TimeSpan HeureDebut { get; set; }
    public TimeSpan HeureFin { get; set; }
    public string Contenu { get; set; } = string.Empty;
    public string TravailDonne { get; set; } = string.Empty;
    public Guid MatiereId { get; set; }
    public Guid ClasseId { get; set; }
    public Guid EnseignantId { get; set; }
}