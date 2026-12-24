using Frontend.Models;

namespace Frontend.Services;

// API e-Académie : structure pédagogique (SP-01 à SP-07)
public sealed class StructureService(ApiClient api)
{
    // ---------- Filières & niveaux (SP-01) ----------

    public async Task<List<Filiere>> GetFilieresAsync(bool actives = false) =>
        await api.GetAsync<List<Filiere>>($"v1/filieres?actives={actives}") ?? [];

    public Task<Filiere?> CreateFiliereAsync(FiliereForm f) =>
        api.SendAsync<Filiere>(HttpMethod.Post, "v1/filieres",
            new { code = f.Code.Trim(), intitule = f.Intitule.Trim() });

    public Task<Filiere?> UpdateFiliereAsync(int id, FiliereForm f) =>
        api.SendAsync<Filiere>(HttpMethod.Put, $"v1/filieres/{id}",
            new { code = f.Code.Trim(), intitule = f.Intitule.Trim() });

    public Task DeleteFiliereAsync(int id) =>
        api.SendAsync<object>(HttpMethod.Delete, $"v1/filieres/{id}");

    public Task<Filiere?> AddNiveauAsync(int filiereId, NiveauForm f) =>
        api.SendAsync<Filiere>(HttpMethod.Post, $"v1/filieres/{filiereId}/niveaux",
            new { code = f.Code.Trim(), intitule = f.Intitule.Trim() });

    public Task<Filiere?> UpdateNiveauAsync(int niveauId, NiveauForm f) =>
        api.SendAsync<Filiere>(HttpMethod.Put, $"v1/filieres/niveaux/{niveauId}",
            new { code = f.Code.Trim(), intitule = f.Intitule.Trim() });

    public Task DeleteNiveauAsync(int niveauId) =>
        api.SendAsync<object>(HttpMethod.Delete, $"v1/filieres/niveaux/{niveauId}");

    // ---------- UE & matières (SP-03) ----------

    public async Task<List<Unite>> GetUnitesAsync() =>
        await api.GetAsync<List<Unite>>("v1/unites-enseignement") ?? [];

    public async Task<List<Matiere>> GetMatieresAsync() =>
        await api.GetAsync<List<Matiere>>("v1/matieres?actives=false") ?? [];

    public Task<Unite?> CreateUniteAsync(UniteForm f) =>
        api.SendAsync<Unite>(HttpMethod.Post, "v1/unites-enseignement",
            new { code = f.Code.Trim(), intitule = f.Intitule.Trim(), creditsECTS = f.CreditsECTS });

    public Task<Unite?> UpdateUniteAsync(int id, UniteForm f) =>
        api.SendAsync<Unite>(HttpMethod.Put, $"v1/unites-enseignement/{id}",
            new { code = f.Code.Trim(), intitule = f.Intitule.Trim(), creditsECTS = f.CreditsECTS });

    public Task DeleteUniteAsync(int id) =>
        api.SendAsync<object>(HttpMethod.Delete, $"v1/unites-enseignement/{id}");

    public Task<Matiere?> CreateMatiereAsync(MatiereForm f) =>
        api.SendAsync<Matiere>(HttpMethod.Post, "v1/matieres", Body(f));

    public Task<Matiere?> UpdateMatiereAsync(int id, MatiereForm f) =>
        api.SendAsync<Matiere>(HttpMethod.Put, $"v1/matieres/{id}", Body(f));

    public Task DeleteMatiereAsync(int id) =>
        api.SendAsync<object>(HttpMethod.Delete, $"v1/matieres/{id}");

    private static object Body(MatiereForm f) => new
    {
        code = f.Code.Trim(),
        intitule = f.Intitule.Trim(),
        uniteEnseignementId = f.UniteEnseignementId,
        volumeHoraireCM = f.VolumeHoraireCM,
        volumeHoraireTD = f.VolumeHoraireTD,
        volumeHoraireTP = f.VolumeHoraireTP
    };

    // ---------- Salles (SP-04) ----------

    public async Task<List<Salle>> GetSallesAsync(bool actives = false) =>
        await api.GetAsync<List<Salle>>($"v1/salles?actives={actives}") ?? [];

    // Salles où l'enseignant connecté a des créneaux (via affectations)
    public async Task<List<Salle>> GetMesSallesAsync() =>
        await api.GetAsync<List<Salle>>("v1/salles/mes-salles") ?? [];

    public Task<Salle?> CreateSalleAsync(SalleForm f) =>
        api.SendAsync<Salle>(HttpMethod.Post, "v1/salles", new
        {
            code = f.Code.Trim(), capacite = f.Capacite,
            type = f.Type?.Trim(), localisation = f.Localisation?.Trim()
        });

    public Task<Salle?> UpdateSalleAsync(int id, SalleForm f) =>
        api.SendAsync<Salle>(HttpMethod.Put, $"v1/salles/{id}", new
        {
            code = f.Code.Trim(), capacite = f.Capacite,
            type = f.Type?.Trim(), localisation = f.Localisation?.Trim()
        });

    public Task DeleteSalleAsync(int id) =>
        api.SendAsync<object>(HttpMethod.Delete, $"v1/salles/{id}");

    // ---------- Classes v1 (SP-02, RG-02) ----------

    public async Task<List<ClasseAcademique>> GetClassesAsync(int? annee = null) =>
        await api.GetAsync<List<ClasseAcademique>>(
            $"v1/classes?actives=false{(annee.HasValue ? $"&annee={annee}" : "")}") ?? [];

    public Task<ClasseAcademique?> CreateClasseAsync(ClasseAcademiqueForm f) =>
        api.SendAsync<ClasseAcademique>(HttpMethod.Post, "v1/classes", Body(f));

    public Task<ClasseAcademique?> UpdateClasseAsync(int id, ClasseAcademiqueForm f) =>
        api.SendAsync<ClasseAcademique>(HttpMethod.Put, $"v1/classes/{id}", Body(f));

    public Task DeleteClasseAsync(int id) =>
        api.SendAsync<object>(HttpMethod.Delete, $"v1/classes/{id}");

    private static object Body(ClasseAcademiqueForm f) => new
    {
        code = f.Code.Trim(), libelle = f.Libelle.Trim(),
        filiereId = f.FiliereId, niveauId = f.NiveauId, anneeAcademiqueId = f.AnneeAcademiqueId,
        isActive = f.IsActive
    };

    // ---------- Inscriptions (SP-06, RG-11) ----------

    public async Task<List<Inscription>> GetInscriptionsAsync(int? classe = null, int? annee = null) =>
        await api.GetAsync<List<Inscription>>(
            $"v1/inscriptions?{(classe.HasValue ? $"classe={classe}&" : "")}{(annee.HasValue ? $"annee={annee}" : "")}") ?? [];

    public async Task<List<Inscription>> GetEtudiantsAsync(int classe, int annee) =>
        await api.GetAsync<List<Inscription>>($"v1/etudiants?classe={classe}&annee={annee}") ?? [];

    public Task<Inscription?> InscrireAsync(int etudiantId, int classeId, int anneeId) =>
        api.SendAsync<Inscription>(HttpMethod.Post, "v1/inscriptions",
            new { etudiantId, classeId, anneeAcademiqueId = anneeId });

    public Task DesinscrireAsync(int id) =>
        api.SendAsync<object>(HttpMethod.Delete, $"v1/inscriptions/{id}");

    // ---------- Enseignants (SP-05) ----------

    public async Task<List<Enseignant>> GetEnseignantsAsync() =>
        await api.GetAsync<List<Enseignant>>("v1/enseignants") ?? [];

    public Task<Enseignant?> UpdateEnseignantAsync(int id, string? specialites, string? statut) =>
        api.SendAsync<Enseignant>(HttpMethod.Put, $"v1/enseignants/{id}",
            new { specialites, statut });

    // PC-05 : détection de surcharge horaire
    public Task<ChargeView?> GetSurchargesAsync(int id, int? annee = null) =>
        api.GetAsync<ChargeView>(
            $"v1/enseignants/{id}/surcharges{(annee.HasValue ? $"?annee={annee}" : "")}");
}
