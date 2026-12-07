using System.Net.Http.Headers;
using System.Text.Json;
using Frontend.Models;

namespace Frontend.Services;

public sealed class BabillardService(ApiClient api)
{
    public async Task<ResultatPagine<PublicationListeDto>> ListerAsync(
        string? recherche = null, string? classeId = null,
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

        var url = "publications?" + string.Join("&", parameters);
        return await api.GetAsync<ResultatPagine<PublicationListeDto>>(url)
               ?? new ResultatPagine<PublicationListeDto>(0, page, taille, []);
    }

    public async Task<PublicationDto> GetAsync(int id) =>
        await api.GetAsync<PublicationDto>($"publications/{id}")
        ?? throw new ApiException(0, "Publication introuvable.");

    public async Task<PublicationDto> CreerAsync(PublicationForm form)
    {
        // ✅ Vérification AVANT l'appel (pas de throw dans ??)
        if (form.Ciblages.Count == 0)
            throw new ApiException(0, "Au moins un ciblage est requis.");

        using var content = new MultipartFormDataContent();

        content.Add(new StringContent(form.Titre.Trim()), "Titre");
        content.Add(new StringContent(form.Description.Trim()), "Description");

        if (form.DatePublication.HasValue)
            content.Add(new StringContent(form.DatePublication.Value.ToString("o")), "DatePublication");

        if (form.DateExpiration.HasValue)
            content.Add(new StringContent(form.DateExpiration.Value.ToString("o")), "DateExpiration");

        content.Add(new StringContent(form.EnBrouillon.ToString().ToLowerInvariant()), "EnBrouillon");

        // Ciblage en JSON
        var ciblageJson = JsonSerializer.Serialize(form.Ciblages);
        content.Add(new StringContent(ciblageJson), "CiblageJson");

        // Fichiers
        foreach (var fichier in form.Fichiers)
        {
            var streamContent = new StreamContent(fichier.OpenReadStream(maxAllowedSize: 10_000_000));
            streamContent.Headers.ContentType = new MediaTypeHeaderValue(fichier.ContentType);
            content.Add(streamContent, "fichiers", fichier.Name);
        }

        var result = await api.SendMultipartAsync<PublicationDto>("publications", content);
        return result ?? throw new ApiException(0, "Réponse du serveur invalide.");
    }

    public Task SupprimerAsync(int id) =>
        api.SendAsync<object>(HttpMethod.Delete, $"publications/{id}");

    public string UrlTelechargement(int publicationId, int pieceId) =>
        $"publications/{publicationId}/pieces-jointes/{pieceId}/telecharger";
}