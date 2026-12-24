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
/// Récupère uniquement les classes dans lesquelles l'enseignant connecté est affecté.
public async Task<List<ClasseResponse>> GetMesClassesAsync()
{
    // Appelle un endpoint backend dédié (voir Étape 3)
    return await api.GetAsync<List<ClasseResponse>>("classes/mes-classes") ?? [];
}

    public Task DeleteAsync(int id) =>
        api.SendAsync<object>(HttpMethod.Delete, $"classes/{id}");

    //  e-Académie (api/v1/classes) : Filière / Niveau / Année 

    public async Task<List<ClasseAcademique>> GetAllAcademiquesAsync(bool actives = false, int? annee = null) =>
        await api.GetAsync<List<ClasseAcademique>>(
            $"v1/classes?actives={actives.ToString().ToLowerInvariant()}" +
            (annee.HasValue ? $"&annee={annee}" : "")) ?? [];

    public Task<ClasseAcademique?> CreateAcademiqueAsync(ClasseAcademiqueForm form) =>
        api.SendAsync<ClasseAcademique>(HttpMethod.Post, "v1/classes", AcademiqueBody(form));

    public Task<ClasseAcademique?> UpdateAcademiqueAsync(int id, ClasseAcademiqueForm form) =>
        api.SendAsync<ClasseAcademique>(HttpMethod.Put, $"v1/classes/{id}", AcademiqueBody(form));

    public Task DeleteAcademiqueAsync(int id) =>
        api.SendAsync<object>(HttpMethod.Delete, $"v1/classes/{id}");

    private static object AcademiqueBody(ClasseAcademiqueForm f) => new
    {
        code = f.Code.Trim(), libelle = f.Libelle.Trim(),
        filiereId = f.FiliereId, niveauId = f.NiveauId, anneeAcademiqueId = f.AnneeAcademiqueId,
        isActive = f.IsActive
    };


    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}