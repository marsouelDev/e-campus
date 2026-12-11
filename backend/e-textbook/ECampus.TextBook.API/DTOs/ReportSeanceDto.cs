namespace ECampus.TextBook.API.DTOs;

public class ReportSeanceDto
{
    public DateTime NouvelleDate { get; set; }
    public TimeSpan NouvelleHeureDebut { get; set; }
    public TimeSpan NouvelleHeureFin { get; set; }
}