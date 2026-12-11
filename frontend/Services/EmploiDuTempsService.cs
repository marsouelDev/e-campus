using Frontend.Models;

namespace Frontend.Services;

// API e-Académie : emplois du temps, ajustements et indisponibilités (ET-01 → ET-08)
public sealed class EmploiDuTempsService(ApiClient api)
{
    private const string Base = "v1/emplois-du-temps";

    // ET-07 : consultation par classe, enseignant ou salle
    public async Task<List<Creneau>> GetAsync(int? classe = null, int? enseignant = null,
        int? salle = null, int? annee = null)
    {
        var url = Base + "?";
        if (classe.HasValue) url += $"classe={classe}&";
        if (enseignant.HasValue) url += $"enseignant={enseignant}&";
        if (salle.HasValue) url += $"salle={salle}&";
        if (annee.HasValue) url += $"annee={annee}";
        return await api.GetAsync<List<Creneau>>(url) ?? [];
    }

    public Task<Creneau?> CreateAsync(CreneauForm f) =>
        api.SendAsync<Creneau>(HttpMethod.Post, Base, new
        {
            enseignementId = f.EnseignementId,
            jour = f.Jour,
            heureDebut = f.HeureDebut,
            heureFin = f.HeureFin,
            salleId = f.SalleId
        });

    public Task<Creneau?> UpdateAsync(int id, CreneauForm f) =>
        api.SendAsync<Creneau>(HttpMethod.Put, $"{Base}/{id}", new
        {
            enseignementId = f.EnseignementId,
            jour = f.Jour,
            heureDebut = f.HeureDebut,
            heureFin = f.HeureFin,
            salleId = f.SalleId
        });

    public Task DeleteAsync(int id) =>
        api.SendAsync<object>(HttpMethod.Delete, $"{Base}/{id}");

    // ET-03 : publication
    public Task<PublishResult?> PublierAsync(int classe, int annee) =>
        api.SendAsync<PublishResult>(HttpMethod.Post, $"{Base}/publier?classe={classe}&annee={annee}");

    public Task<PublishResult?> DepublierAsync(int classe, int annee) =>
        api.SendAsync<PublishResult>(HttpMethod.Post, $"{Base}/depublier?classe={classe}&annee={annee}");

    // ET-05 / RG-08 : ajustements tracés
    public Task<Ajustement?> AjusterAsync(int creneauId, AjustementForm f) =>
        api.SendAsync<Ajustement>(HttpMethod.Post, $"{Base}/{creneauId}/ajuster", new
        {
            type = f.Type,
            motif = f.Motif.Trim(),
            nouveauJour = f.NouveauJour,
            nouvelleHeureDebut = f.NouvelleHeureDebut,
            nouvelleHeureFin = f.NouvelleHeureFin,
            nouvelleSalleId = f.NouvelleSalleId,
            nouvelEnseignantId = f.NouvelEnseignantId
        });

    public async Task<List<Ajustement>> GetAjustementsAsync(int? classe = null, int? annee = null) =>
        await api.GetAsync<List<Ajustement>>(
            $"{Base}/ajustements?{(classe.HasValue ? $"classe={classe}&" : "")}{(annee.HasValue ? $"annee={annee}" : "")}") ?? [];

    // ET-04 : indisponibilités
    public async Task<List<Indisponibilite>> GetIndisponibilitesAsync(int? enseignant = null) =>
        await api.GetAsync<List<Indisponibilite>>(
            $"v1/indisponibilites{(enseignant.HasValue ? $"?enseignant={enseignant}" : "")}") ?? [];

    public Task<Indisponibilite?> CreateIndisponibiliteAsync(IndisponibiliteForm f) =>
        api.SendAsync<Indisponibilite>(HttpMethod.Post, "v1/indisponibilites", new
        {
            enseignantId = f.EnseignantId,
            dateDebut = f.DateDebut,
            dateFin = f.DateFin,
            motif = f.Motif.Trim()
        });

    public Task<Indisponibilite?> TraiterIndisponibiliteAsync(int id) =>
        api.SendAsync<Indisponibilite>(HttpMethod.Post, $"v1/indisponibilites/{id}/traiter");

    public async Task<List<Creneau>> GetCreneauxIndisponibiliteAsync(int indispoId) =>
        await api.GetAsync<List<Creneau>>($"v1/indisponibilites/{indispoId}/creneaux") ?? [];
}

public sealed record PublishResult(int? Publies, int? Depublies, string? Message);
