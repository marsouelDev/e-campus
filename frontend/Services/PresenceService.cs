using System.Net.Http;
using Frontend.Models;

namespace Frontend.Services;

public sealed class PresenceService(ApiClient api) // Remplace ApiClient par ton service HTTP réel si différent
{
    public async Task<List<PresenceDto>> GetPresencesAsync(int seanceId) =>
        await api.GetAsync<List<PresenceDto>>($"presences/seance/{seanceId}") ?? [];

    public async Task MarquerPresencesAsync(int seanceId, List<PresenceDto> presences)
    {
        var payload = new MarquagePresenceRequest(seanceId, presences);
        await api.SendAsync<object>(HttpMethod.Post, "presences/marquer", payload);
    }
}