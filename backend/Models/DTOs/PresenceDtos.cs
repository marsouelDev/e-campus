using Backend.Models.Enums;

namespace Backend.Models.DTOs;

public record PresenceDto(
    int EtudiantId,
    string NomEtudiant,
    StatutPresence Statut,
    string? Motif);

public record MarquagePresenceRequest(
    int SeanceId,
    List<PresenceDto> Presences);