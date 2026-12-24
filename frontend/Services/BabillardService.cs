using System.Net.Http.Headers;
using System.Text.Json;
using Frontend.Models;
using Microsoft.JSInterop;

namespace Frontend.Services;

public sealed class BabillardService(ApiClient api, IJSRuntime js, AuthSession session)
{
    public async Task<ResultatPagine<PublicationListeDto>> ListerAsync(
        string? recherche = null, string? classeId = null,
        string? enseignementId = null, string? matiereId = null,
        DateTime? du = null, DateTime? au = null,
        int page = 1, int taille = 20)
    {
        var parameters = new List<string>
        {
            $"Page={page}",
            $"Taille={taille}"
        };

        if (!string.IsNullOrEmpty(recherche))
            parameters.Add($"Recherche={Uri.EscapeDataString(recherche)}");
        if (!string.IsNullOrEmpty(classeId))
            parameters.Add($"ClasseId={Uri.EscapeDataString(classeId)}");
        if (!string.IsNullOrEmpty(enseignementId))
            parameters.Add($"EnseignementId={Uri.EscapeDataString(enseignementId)}");
        if (!string.IsNullOrEmpty(matiereId))
            parameters.Add($"MatiereId={Uri.EscapeDataString(matiereId)}");
        if (du.HasValue)
            parameters.Add($"Du={du.Value:O}");
        if (au.HasValue)
            parameters.Add($"Au={au.Value:O}");

        var url = "publications?" + string.Join("&", parameters);
        return await api.GetAsync<ResultatPagine<PublicationListeDto>>(url)
               ?? new ResultatPagine<PublicationListeDto>(0, page, taille, []);
    }

    public async Task<PublicationDto> GetAsync(int id) =>
        await api.GetAsync<PublicationDto>($"publications/{id}")
        ?? throw new ApiException(0, "Publication introuvable.");
   public async Task<PublicationDto> CreerAsync(PublicationForm form)
    {
        if (form.Ciblages.Count == 0)
            throw new ApiException(0, "Au moins un ciblage est requis.");

        var token = session.Token ?? throw new ApiException(0, "Session expirée.");
        var apiBase = api.GetBaseAddress();

        var formData = new Dictionary<string, object>
        {
            ["Titre"] = form.Titre.Trim(),
            ["Description"] = form.Description.Trim(),
            ["DatePublication"] = form.DatePublication?.ToString("O") ?? "",
            ["DateExpiration"] = form.DateExpiration?.ToString("O") ?? "",
            ["EnBrouillon"] = form.EnBrouillon,
            ["CiblageJson"] = JsonSerializer.Serialize(form.Ciblages) 
        };

        var fichiers = form.Fichiers
            .Select(f => new { key = f.Key, name = f.Name })
            .ToArray();

        var result = await js.InvokeAsync<PublicationDto?>("uploadPublicationDirect",
            apiBase, token, formData, fichiers);

        return result ?? throw new ApiException(0, "Réponse du serveur invalide.");
    }

    public async Task ModifierAsync(int id, PublicationForm form)
    {
        if (form.Ciblages.Count == 0)
            throw new ApiException(0, "Au moins un ciblage est requis.");

        var dto = new
        {
            Titre = form.Titre.Trim(),
            Description = form.Description.Trim(),
            DateExpiration = form.DateExpiration,
            Ciblages = form.Ciblages
        };

        await api.SendAsync<object>(HttpMethod.Put, $"publications/{id}", dto);
    }

    public Task SupprimerAsync(int id) =>
        api.SendAsync<object>(HttpMethod.Delete, $"publications/{id}");

    public async Task TelechargerAsync(int publicationId, int pieceId, string nomFichier)
    {
        var token = session.Token ?? throw new ApiException(0, "Session expirée.");
        var apiBase = api.GetBaseAddress();

        await js.InvokeVoidAsync("downloadFileDirect",
            apiBase, token, publicationId, pieceId, nomFichier);
    }

    public string UrlTelechargement(int publicationId, int pieceId) =>
        $"publications/{publicationId}/pieces-jointes/{pieceId}/telecharger";
}