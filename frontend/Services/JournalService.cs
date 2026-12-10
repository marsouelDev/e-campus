using Frontend.Models;

namespace Frontend.Services;

// Consultation du journal des actions sensibles (backend/controllers/JournalController.cs)
public sealed class JournalService(ApiClient api)
{
    public async Task<List<JournalEntry>> GetAllAsync(string? action = null, string? entite = null)
    {
        var path = "v1/journal?take=500";
        if (!string.IsNullOrWhiteSpace(action))
            path += $"&action={Uri.EscapeDataString(action)}";
        if (!string.IsNullOrWhiteSpace(entite))
            path += $"&entite={Uri.EscapeDataString(entite)}";

        return await api.GetAsync<List<JournalEntry>>(path) ?? [];
    }
}
