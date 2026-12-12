using Frontend.Models;

namespace Frontend.Services;

// API e-Académie : années académiques et périodes (backend/controllers/AnneesAcademiquesController.cs)
public sealed class AnneeAcademieService(ApiClient api)
{
    private const string Base = "v1/annees-academiques";

    public async Task<List<Annee>> GetAllAsync() =>
        await api.GetAsync<List<Annee>>(Base) ?? [];

    public Task<Annee?> GetActiveAsync() => api.GetAsync<Annee>($"{Base}/active");

    public Task<Annee?> GetAsync(int id) => api.GetAsync<Annee>($"{Base}/{id}");

    public Task<Annee?> CreateAsync(AnneeForm f) =>
        api.SendAsync<Annee>(HttpMethod.Post, Base, new
        {
            libelle = f.Libelle.Trim(),
            dateDebut = f.DateDebut,
            dateFin = f.DateFin
        });

    public Task<Annee?> UpdateAsync(int id, AnneeForm f) =>
        api.SendAsync<Annee>(HttpMethod.Put, $"{Base}/{id}", new
        {
            libelle = f.Libelle.Trim(),
            dateDebut = f.DateDebut,
            dateFin = f.DateFin
        });

    public Task<Annee?> ActiverAsync(int id) =>
        api.SendAsync<Annee>(HttpMethod.Post, $"{Base}/{id}/activer");

    public Task<Annee?> CloturerAsync(int id) =>
        api.SendAsync<Annee>(HttpMethod.Post, $"{Base}/{id}/cloturer");

    public Task<Annee?> AddPeriodeAsync(int anneeId, PeriodeForm f) =>
        api.SendAsync<Annee>(HttpMethod.Post, $"{Base}/{anneeId}/periodes", Body(f));

    public Task<Annee?> UpdatePeriodeAsync(PeriodeForm f) =>
        api.SendAsync<Annee>(HttpMethod.Put, $"{Base}/periodes/{f.Id}", Body(f));

    public Task<Annee?> DeletePeriodeAsync(int id) =>
        api.SendAsync<Annee>(HttpMethod.Delete, $"{Base}/periodes/{id}");

    private static object Body(PeriodeForm f) => new
    {
        libelle = f.Libelle.Trim(),
        dateDebut = f.DateDebut,
        dateFin = f.DateFin
    };
}
