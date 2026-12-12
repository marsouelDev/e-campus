using Frontend.Models;

namespace Frontend.Services;

public sealed class ClassService(ApiClient api)
{
    public async Task<List<ClasseResponse>> GetAllAsync(bool actives = true) =>
        await api.GetAsync<List<ClasseResponse>>($"classes?actives={actives}")
        ?? [];

    public async Task<ClasseResponse> CreateAsync(ClassForm form)
    {
        var body = new
        {
            code = form.Code.Trim().ToUpperInvariant(),
            libelle = form.Libelle.Trim(),
            niveau = Clean(form.Niveau),
            filiere = Clean(form.Filiere)
        };
        return await api.SendAsync<ClasseResponse>(HttpMethod.Post, "classes", body)
               ?? throw new ApiException(0, "Réponse du serveur invalide.");
    }

    public async Task UpdateAsync(int id, ClassForm form)
    {
        var body = new
        {
            code = form.Code.Trim().ToUpperInvariant(),
            libelle = form.Libelle.Trim(),
            niveau = Clean(form.Niveau),
            filiere = Clean(form.Filiere),
            isActive = form.IsActive
        };
        await api.SendAsync<object>(HttpMethod.Put, $"classes/{id}", body);
    }

    public Task DeleteAsync(int id) =>
        api.SendAsync<object>(HttpMethod.Delete, $"classes/{id}");

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}