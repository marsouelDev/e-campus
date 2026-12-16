namespace Frontend.Models;

public enum StatutPresence
{
    NonMarque,
    Present,
    Absent,
    Retard,
    Excuse
}

public sealed record PresenceDto(
    int EtudiantId,
    string NomEtudiant,
    StatutPresence Statut,
    string? Motif);

public sealed record MarquagePresenceRequest(
    int SeanceId,
    List<PresenceDto> Presences);