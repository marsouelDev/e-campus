using System.ComponentModel.DataAnnotations;
using Backend.Models.Enums;

namespace Backend.Models;

public class Publication
{
    public int Id { get; set; }

    [Required, MaxLength(200)]
    public string Titre { get; set; } = string.Empty;

    [Required, MaxLength(4000)]
    public string Description { get; set; } = string.Empty;

    public int AuteurId { get; set; }
    public User Auteur { get; set; } = null!;

    public DateTime DatePublication { get; set; } = DateTime.UtcNow;
    public DateTime? DateExpiration { get; set; }

    public StatutPublication Statut { get; set; } = StatutPublication.Publiee;

    public DateTime CreeLe { get; set; } = DateTime.UtcNow;
    public DateTime? ModifieLe { get; set; }

    public bool EstSupprime { get; set; }
    public DateTime? SupprimeLe { get; set; }

    public ICollection<Ciblage> Ciblages { get; set; } = [];
    public ICollection<PieceJointe> PiecesJointes { get; set; } = [];

    // Règles métier
    public bool EstVisible(DateTime maintenant) =>
        Statut == StatutPublication.Publiee
        && DatePublication <= maintenant
        && (DateExpiration == null || DateExpiration > maintenant);

    public bool PeutEtreModifieePar(int utilisateurId, bool estAdmin) =>
        estAdmin || AuteurId == utilisateurId;
}