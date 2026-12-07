using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace Frontend.Models;



public sealed record CreateUserResult(UserResponse User, bool EmailSent);

public sealed record ResetPasswordResponse(bool EmailSent);

// ✅ UserResponse avec ClasseId et ClasseLibelle
public sealed record UserResponse(
    int Id,
    string Email,
    string FullName,
    string? Phone,
    string Role,
    bool IsActive,
    bool MustChangePassword,
    string? Matricule = null,
    string? BirthDate = null,
    int? ClasseId = null,
    string? ClasseLibelle = null,
    List<int>? ParentIds = null,
    string? Speciality = null,
    string? Department = null,
    string? Profession = null,
    string? Address = null);

// ✅ UserForm UNIFIÉE (une seule définition)
public sealed class UserForm
{
    public int? Id { get; set; }
    public bool IsEdit => Id is not null;

    [Required(ErrorMessage = "Le nom est obligatoire")]
    [StringLength(150, MinimumLength = 2, ErrorMessage = "Entre 2 et 150 caractères")]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "L'email est obligatoire")]
    [EmailAddress(ErrorMessage = "Email invalide")]
    [StringLength(190, ErrorMessage = "190 caractères maximum")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Choisissez un rôle")]
    public string Role { get; set; } = Roles.Etudiant;

    [StringLength(30, ErrorMessage = "30 caractères maximum")]
    public string? Phone { get; set; }

    public bool IsActive { get; set; } = true;

    // Étudiant
    public DateOnly? BirthDate { get; set; }
    public int? ClasseId { get; set; }  // ✅ Remplace ClassName

    public List<int> ParentIds { get; set; } = [];

    // Enseignant
    [StringLength(100, ErrorMessage = "100 caractères maximum")]
    public string? Speciality { get; set; }

    // Responsable
    [StringLength(100, ErrorMessage = "100 caractères maximum")]
    public string? Department { get; set; }

    // Parent
    [StringLength(100, ErrorMessage = "100 caractères maximum")]
    public string? Profession { get; set; }

    [StringLength(255, ErrorMessage = "255 caractères maximum")]
    public string? Address { get; set; }

    public static UserForm From(UserResponse u) => new()
    {
        Id = u.Id,
        FullName = u.FullName,
        Email = u.Email,
        Role = u.Role,
        Phone = u.Phone,
        IsActive = u.IsActive,
        BirthDate = ParseDate(u.BirthDate),
        ClasseId = u.ClasseId,  // ✅ NOUVEAU
        ParentIds = [.. u.ParentIds ?? []],
        Speciality = u.Speciality,
        Department = u.Department,
        Profession = u.Profession,
        Address = u.Address,
    };

    private static DateOnly? ParseDate(string? s) =>
        s is { Length: >= 10 } && DateOnly.TryParse(s[..10], CultureInfo.InvariantCulture, out var d) ? d : null;
}