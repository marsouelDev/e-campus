namespace ECampus.TextBook.Domain.Enums;

/// <summary>
/// Représente le cycle de vie d'une séance.
/// </summary>
public enum StatutSeance
{
    /// <summary>
    /// Séance planifiée, pas encore ouverte.
    /// </summary>
    Programmee = 0,

    /// <summary>
    /// Séance en train de se dérouler.
    /// </summary>
    EnCours = 1,

    /// <summary>
    /// Enseignant a terminé, en attente de validation.
    /// </summary>
    Cloturee = 2,

    /// <summary>
    /// Responsable a validé la séance.
    /// </summary>
    Validee = 3,

    /// <summary>
    /// Responsable a rejeté la séance (à corriger).
    /// </summary>
    Rejetee = 4,

    /// <summary>
    /// Séance annulée par le responsable.
    /// </summary>
    Annulee = 5,

    /// <summary>
    /// Séance reportée à une autre date.
    /// </summary>
    Reportee = 6
}