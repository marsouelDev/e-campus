namespace ECampus.TextBook.API.DTOs;

public class CommentaireDto
{
    public string Contenu { get; set; } = string.Empty;
    public Guid AuteurId { get; set; }
}