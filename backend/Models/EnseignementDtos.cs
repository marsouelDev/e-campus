using System.ComponentModel.DataAnnotations;

namespace Backend.Models;

public record EnseignementRequest(
    int MatiereId,
    int ClasseId,
    int AnneeAcademiqueId,
    int? PeriodeId,
    int VolumeHoraireCM,
    int VolumeHoraireTD,
    int VolumeHoraireTP);

public record AffectationRequest(
    int EnseignantId,
    string Role);   // Principal / Remplacant (RG-12)

public record AffectationResponse(
    int Id,
    int EnseignementId,
    int EnseignantId,
    string Enseignant,
    string? Matricule,
    string Role,
    DateTime DateDebut,
    DateTime? DateFin,
    bool IsActive)
{
    public static AffectationResponse From(Affectation a) => new(
        a.Id, a.EnseignementId, a.EnseignantId,
        a.Enseignant.User.FullName, a.Enseignant.Matricule,
        a.Role, a.DateDebut, a.DateFin, a.IsActive);
}

public record EnseignementResponse(
    int Id,
    int MatiereId,
    string MatiereCode,
    string Matiere,
    int ClasseId,
    string Classe,
    int AnneeAcademiqueId,
    string Annee,
    int? PeriodeId,
    string? Periode,
    int VolumeHoraireCM,
    int VolumeHoraireTD,
    int VolumeHoraireTP,
    int? EnseignantResponsableId,
    string? EnseignantResponsable,
    bool IsActive,
    DateTime CreeLe,
    List<AffectationResponse> Affectations,
    int NbCreneaux,
    int NbRessources)
{
    public int VolumeTotal => VolumeHoraireCM + VolumeHoraireTD + VolumeHoraireTP;

    public static EnseignementResponse From(Enseignement e) => new(
        e.Id,
        e.MatiereId, e.Matiere.Code, e.Matiere.Intitule,
        e.ClasseId, e.Classe.Libelle,
        e.AnneeAcademiqueId, e.AnneeAcademique.Libelle,
        e.PeriodeId, e.Periode?.Libelle,
        e.VolumeHoraireCM, e.VolumeHoraireTD, e.VolumeHoraireTP,
        e.EnseignantResponsableId,
        e.EnseignantResponsable?.User.FullName,
        e.IsActive, e.CreeLe,
        e.Affectations
            .Where(a => a.IsActive)
            .OrderByDescending(a => a.Role == RolesAffectation.Principal)
            .ThenBy(a => a.Enseignant.User.FullName)
            .Select(AffectationResponse.From)
            .ToList(),
        e.Creneaux?.Count ?? 0,
        e.Ressources?.Count ?? 0);
}
