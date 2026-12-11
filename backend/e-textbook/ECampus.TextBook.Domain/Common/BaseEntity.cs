namespace ECampus.TextBook.Domain.Common;

/// <summary>
/// Classe de base pour toutes les entités du module e-TextBook.
/// Elle garantit que chaque élément a un identifiant unique et des dates de traçabilité.
/// </summary>
public abstract class BaseEntity
{
    /// <summary>
    /// Identifiant unique de l'entité, généré automatiquement.
    /// </summary>
    public Guid Id { get; protected set; } = Guid.NewGuid();

    /// <summary>
    /// Date et heure de création de l'entité (automatique).
    /// </summary>
    public DateTime DateCreation { get; protected set; } = DateTime.UtcNow;

    /// <summary>
    /// Date et heure de la dernière modification (null si jamais modifiée).
    /// </summary>
    public DateTime? DateModification { get; protected set; }

    /// <summary>
    /// Méthode pour mettre à jour la date de modification.
    /// Appelée à chaque fois qu'on modifie l'entité.
    /// </summary>
    public void MarquerCommeModifiee()
    {
        DateModification = DateTime.UtcNow;
    }
}