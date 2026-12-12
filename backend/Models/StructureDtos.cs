using System.ComponentModel.DataAnnotations;

namespace Backend.Models;

// ---------- Structure pédagogique (SP-01 à SP-07) ----------

public record FiliereRequest(
    [Required, MaxLength(50)] string Code,
    [Required, MaxLength(150)] string Intitule);

public record NiveauRequest(
    [Required, MaxLength(50)] string Code,
    [Required, MaxLength(150)] string Intitule);

public record NiveauResponse(int Id, string Code, string Intitule, int FiliereId, bool IsActive)
{
    public static NiveauResponse From(Niveau n) => new(n.Id, n.Code, n.Intitule, n.FiliereId, n.IsActive);
}

public record FiliereResponse(int Id, string Code, string Intitule, bool IsActive, List<NiveauResponse> Niveaux)
{
    public static FiliereResponse From(Filiere f) => new(
        f.Id, f.Code, f.Intitule, f.IsActive,
        f.Niveaux.OrderBy(n => n.Code).Select(NiveauResponse.From).ToList());
}

public record UniteRequest(
    [Required, MaxLength(50)] string Code,
    [Required, MaxLength(200)] string Intitule,
    int CreditsECTS);

public record MatiereRequest(
    [Required, MaxLength(50)] string Code,
    [Required, MaxLength(200)] string Intitule,
    int? UniteEnseignementId,
    int VolumeHoraireCM,
    int VolumeHoraireTD,
    int VolumeHoraireTP);

public record MatiereResponse(
    int Id,
    string Code,
    string Intitule,
    int? UniteEnseignementId,
    string? Unite,
    int VolumeHoraireCM,
    int VolumeHoraireTD,
    int VolumeHoraireTP,
    bool IsActive)
{
    public int VolumeTotal => VolumeHoraireCM + VolumeHoraireTD + VolumeHoraireTP;

    public static MatiereResponse From(Matiere m) => new(
        m.Id, m.Code, m.Intitule, m.UniteEnseignementId,
        m.UniteEnseignement?.Intitule,
        m.VolumeHoraireCM, m.VolumeHoraireTD, m.VolumeHoraireTP, m.IsActive);
}

public record UniteResponse(int Id, string Code, string Intitule, int CreditsECTS, bool IsActive, List<MatiereResponse> Matieres)
{
    public static UniteResponse From(UniteEnseignement u) => new(
        u.Id, u.Code, u.Intitule, u.CreditsECTS, u.IsActive,
        u.Matieres.OrderBy(m => m.Code).Select(MatiereResponse.From).ToList());
}

public record SalleRequest(
    [Required, MaxLength(50)] string Code,
    int Capacite,
    [MaxLength(50)] string? Type,
    [MaxLength(150)] string? Localisation);

public record SalleResponse(int Id, string Code, int Capacite, string? Type, string? Localisation, bool IsActive)
{
    public static SalleResponse From(Salle s) => new(s.Id, s.Code, s.Capacite, s.Type, s.Localisation, s.IsActive);
}

// ---------- Classes v1 (SP-02, RG-02) ----------

public record ClasseAcademiqueRequest(
    [Required, MaxLength(50)] string Code,
    [Required, MaxLength(150)] string Libelle,
    int? FiliereId,
    int? NiveauId,
    int? AnneeAcademiqueId);

public record ClasseAcademiqueResponse(
    int Id,
    string Code,
    string Libelle,
    int? FiliereId,
    string? Filiere,
    int? NiveauId,
    string? Niveau,
    int? AnneeAcademiqueId,
    string? Annee,
    bool IsActive,
    int NbEtudiants)
{
    public static ClasseAcademiqueResponse From(Classe c) => new(
        c.Id, c.Code, c.Libelle,
        c.FiliereId, c.FiliereRef?.Intitule ?? c.Filiere,
        c.NiveauId, c.NiveauRef?.Intitule ?? c.Niveau,
        c.AnneeAcademiqueId, c.AnneeAcademique?.Libelle,
        c.IsActive, c.Etudiants.Count(e => e.User.IsActive));
}

// ---------- Inscriptions (SP-06, RG-11) ----------

public record InscriptionRequest(int EtudiantId, int ClasseId, int AnneeAcademiqueId);

public record InscriptionResponse(
    int Id,
    int EtudiantId,
    string Matricule,
    string Etudiant,
    string? Email,
    int ClasseId,
    string Classe,
    int AnneeAcademiqueId,
    string Annee,
    DateTime DateInscription)
{
    public static InscriptionResponse From(Inscription i) => new(
        i.Id, i.EtudiantId, i.Etudiant.Matricule,
        i.Etudiant.User.FullName, i.Etudiant.User.Email,
        i.ClasseId, i.Classe.Libelle,
        i.AnneeAcademiqueId, i.AnneeAcademique.Libelle,
        i.DateInscription);
}

// ---------- Enseignants (SP-05) ----------

public record EnseignantRequest(
    [MaxLength(150)] string? Specialites,
    [MaxLength(30)] string? Statut);   // Permanent / Vacataire

public record EnseignantResponse(
    int UserId,
    string Matricule,
    string Nom,
    string? Email,
    string? Specialites,
    string? Statut,
    bool IsActive,
    int NbEnseignements)
{
    public static EnseignantResponse From(TeacherProfile t) => new(
        t.UserId, t.Matricule, t.User.FullName, t.User.Email,
        t.Speciality, t.Statut, t.User.IsActive, 0);
}
