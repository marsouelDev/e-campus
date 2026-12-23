using Frontend.Models;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;

namespace Frontend.Services;

// API e-Académie : programmation, affectations, consultation, ressources
public sealed class EnseignementService(ApiClient api, IJSRuntime js, AuthSession session)
{
    private const string Base = "v1/enseignements";

    // ---------- Programmation (PC-01, PC-02, CO-02) ----------

    public async Task<List<Enseignement>> GetAllAsync(
        int? annee = null, int? classe = null, int? enseignant = null,
        int? matiere = null, string? q = null, bool sansAffectation = false)
    {
        var url = Base + "?actives=true";
        if (annee.HasValue) url += $"&annee={annee}";
        if (classe.HasValue) url += $"&classe={classe}";
        if (enseignant.HasValue) url += $"&enseignant={enseignant}";
        if (matiere.HasValue) url += $"&matiere={matiere}";
        if (!string.IsNullOrWhiteSpace(q)) url += $"&q={Uri.EscapeDataString(q.Trim())}";
        if (sansAffectation) url += "&sansAffectation=true";
        return await api.GetAsync<List<Enseignement>>(url) ?? [];
    }

    public Task<Enseignement?> GetAsync(int id) =>
        api.GetAsync<Enseignement>($"{Base}/{id}");

    public Task<Enseignement?> CreateAsync(EnseignementForm f) =>
        api.SendAsync<Enseignement>(HttpMethod.Post, Base, Body(f));

    public Task<Enseignement?> UpdateAsync(int id, EnseignementForm f) =>
        api.SendAsync<Enseignement>(HttpMethod.Put, $"{Base}/{id}", Body(f));

    public Task DeleteAsync(int id) =>
        api.SendAsync<object>(HttpMethod.Delete, $"{Base}/{id}");

    private static object Body(EnseignementForm f) => new
    {
        matiereId = f.MatiereId,
        classeId = f.ClasseId,
        anneeAcademiqueId = f.AnneeAcademiqueId,
        periodeId = f.PeriodeId,
        volumeHoraireCM = f.VolumeHoraireCM,
        volumeHoraireTD = f.VolumeHoraireTD,
        volumeHoraireTP = f.VolumeHoraireTP
    };

    // Duplication d'une année sur la suivante (PC-06)
    public Task<DuplicationResult?> DupliquerAsync(int source, int cible) =>
        api.SendAsync<DuplicationResult>(HttpMethod.Post,
            $"{Base}/dupliquer?source={source}&cible={cible}");

    // ---------- Affectations (PC-03 à PC-05) ----------

    public Task<AffectationResult?> AddAffectationAsync(int enseignementId, int enseignantId, string role) =>
        api.SendAsync<AffectationResult>(HttpMethod.Post,
            $"{Base}/{enseignementId}/affectations",
            new { enseignantId, role });

    public Task UpdateAffectationAsync(int affectationId, int enseignantId, string role) =>
        api.SendAsync<object>(HttpMethod.Put, $"{Base}/affectations/{affectationId}",
            new { enseignantId, role });

    public async Task<List<Affectation>> GetAffectationsAsync(int enseignementId, bool historique = false)
    {
        var res = await api.GetAsync<List<Affectation>>(
            $"{Base}/{enseignementId}/affectations{(historique ? "?historique=true" : "")}");
        return res ?? [];
    }

    public Task RemoveAffectationAsync(int affectationId) =>
        api.SendAsync<object>(HttpMethod.Delete, $"{Base}/affectations/{affectationId}");

    // ---------- Tableau de bord & fiche (CO-01, CO-03) ----------

    public Task<TableauDeBord?> GetDashboardAsync(int? annee = null) =>
        api.GetAsync<TableauDeBord>(
            $"v1/consultation/tableau-de-bord{(annee.HasValue ? $"?annee={annee}" : "")}");

    public Task<FicheEnseignement?> GetFicheAsync(int id) =>
        api.GetAsync<FicheEnseignement>($"v1/consultation/fiche/{id}");

    // ---------- Espace & ressources (RP-01 à RP-06) ----------

    public async Task<List<Ressource>> GetRessourcesAsync(int enseignementId) =>
        await api.GetAsync<List<Ressource>>($"{Base}/{enseignementId}/ressources") ?? [];

    // RP-02 : dépôt multipart (fichier ou lien)
    public async Task<Ressource?> PublierRessourceAsync(int enseignementId, RessourceForm f)
    {
        using var content = new MultipartFormDataContent();
        content.Add(new StringContent(f.Titre), "Titre");
        if (!string.IsNullOrWhiteSpace(f.Description)) content.Add(new StringContent(f.Description), "Description");
        if (!string.IsNullOrWhiteSpace(f.Type)) content.Add(new StringContent(f.Type), "Type");
        if (!string.IsNullOrWhiteSpace(f.Chapitre)) content.Add(new StringContent(f.Chapitre), "Chapitre");
        if (!string.IsNullOrWhiteSpace(f.Lien)) content.Add(new StringContent(f.Lien), "Lien");

        if (f.Fichier is not null)
        {
            var stream = f.Fichier.OpenReadStream(long.MaxValue);
            var fileContent = new StreamContent(stream);
            fileContent.Headers.ContentType =
                new System.Net.Http.Headers.MediaTypeHeaderValue(f.Fichier.ContentType ?? "application/octet-stream");
            content.Add(fileContent, "Fichier", f.Fichier.Name);
        }

        return await api.SendMultipartAsync<Ressource>(
            $"{Base}/{enseignementId}/ressources", content);
    }

    public Task<Ressource?> UpdateRessourceAsync(int id, string titre, string? description,
        string? chapitre, bool visible) =>
        api.SendAsync<Ressource>(HttpMethod.Put, $"v1/ressources/{id}", new
        { titre, description, chapitre, visible });

    public Task DeleteRessourceAsync(int id) =>
        api.SendAsync<object>(HttpMethod.Delete, $"v1/ressources/{id}");

    // Lien de téléchargement (utilisé avec le jeton de session)
    public string DownloadUrl(int ressourceId) => $"v1/ressources/{ressourceId}/telecharger";

    // RP-05 : téléchargement d'un fichier de ressource (jeton de session)
    public async Task TelechargerAsync(int ressourceId, string nomFichier)
    {
        var token = session.Token ?? throw new ApiException(0, "Session expirée.");
        await js.InvokeVoidAsync("downloadApiFile",
            api.GetBaseAddress(), token, DownloadUrl(ressourceId), nomFichier);
    }
}

public sealed record DuplicationResult(int Copies, int Sautes, string? Message);

public sealed record AffectationResult(Affectation Affectation, string? Avertissement);

public sealed record RessourceForm(
    string Titre, string? Description, string? Type, string? Chapitre,
    string? Lien, IBrowserFile? Fichier);

// Fiche complète (CO-01) — objet dynamique structuré du backend
public sealed record FicheEnseignement(
    FicheDetail Enseignement,
    FicheUnite? Ue,
    string? Filiere,
    string? Niveau,
    FicheVolumes Volumes,
    List<FicheAffectation> Affectations,
    List<FicheCreneau> Creneaux,
    List<FicheRessource> Ressources);

public sealed record FicheDetail(
    int Id, FicheRef Matiere, FicheRef Classe, FicheAnnee Annee,
    FichePeriode? Periode, FicheUser? Responsable,
    int VolumeHoraireCM, int VolumeHoraireTD, int VolumeHoraireTP,
    bool IsActive, DateTime CreeLe);

public sealed record FicheRef(int Id, string Code, string Intitule);
public sealed record FichePeriode(int Id, string Libelle);
public sealed record FicheAnnee(int Id, string Libelle, string Statut);
public sealed record FicheUser(int Id, string Nom);
public sealed record FicheUnite(int Id, string Code, string Intitule, int CreditsECTS);
public sealed record FicheVolumes(FicheVolume Prevu, FicheVolumePlanifie Planifie);
public sealed record FicheVolume(int Cm, int Td, int Tp, int Total);
public sealed record FicheVolumePlanifie(double Heures, double Reste);

public sealed record FicheAffectation(
    int Id, int EnseignantId, string Enseignant, string Matricule,
    string? Specialites, string? StatutEnseignant, string Role, DateTime DateDebut);

public sealed record FicheCreneau(
    int Id, string Jour, TimeOnly HeureDebut, TimeOnly HeureFin,
    string? Salle, string Statut);

public sealed record FicheRessource(
    int Id, string Titre, string Type, string? Chapitre, string? FichierNom,
    DateTime DatePublication, string Auteur, string? LienExterne = null);
