using System.ComponentModel.DataAnnotations;

namespace Frontend.Models;

public sealed record ClasseResponse(
    int Id,
    string Code,
    string Libelle,
    string? Niveau,
    string? Filiere,
    bool IsActive,
    int NbEtudiants);

public sealed class ClassForm
{
    public int? Id { get; set; }
    public bool IsEdit => Id is not null;

    [Required(ErrorMessage = "Le code est obligatoire")]
    [StringLength(50, MinimumLength = 2, ErrorMessage = "Entre 2 et 50 caractères")]
    public string Code { get; set; } = "";

    [Required(ErrorMessage = "Le libellé est obligatoire")]
    [StringLength(150, MinimumLength = 3, ErrorMessage = "Entre 3 et 150 caractères")]
    public string Libelle { get; set; } = "";

    [StringLength(100, ErrorMessage = "100 caractères maximum")]
    public string? Niveau { get; set; }

    [StringLength(100, ErrorMessage = "100 caractères maximum")]
    public string? Filiere { get; set; }

    public bool IsActive { get; set; } = true;

    public static ClassForm From(ClasseResponse c) => new()
    {
        Id = c.Id,
        Code = c.Code,
        Libelle = c.Libelle,
        Niveau = c.Niveau,
        Filiere = c.Filiere,
        IsActive = c.IsActive
    };
}