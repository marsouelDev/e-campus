using System.ComponentModel.DataAnnotations;

namespace Backend.Models;

public record LoginRequest([Required, EmailAddress] string Email, [Required] string Password);

public record ChangePasswordRequest(
    [Required] string CurrentPassword,
    [Required, MinLength(8)] string NewPassword);

public record CreateUserRequest(
    [Required, EmailAddress] string Email,
    [Required] string FullName,
    [Required] string Role,
    string? Phone = null,
    DateOnly? BirthDate = null,
    int? ClasseId = null,  
    List<int>? ParentIds = null,
    string? Speciality = null,
    string? Department = null,
    string? Profession = null,
    string? Address = null);

public record UpdateUserRequest(
    [Required] string FullName,
    bool? IsActive = null,
    string? Phone = null,
    DateOnly? BirthDate = null,
    int? ClasseId = null, 
    List<int>? ParentIds = null,
    string? Speciality = null,
    string? Department = null,
    string? Profession = null,
    string? Address = null);

public record UserResponse(
    int Id, string Email, string FullName, string Role, string? Phone,
    bool MustChangePassword, bool IsActive, DateTime CreatedAt,
    string? Matricule, DateOnly? BirthDate,
    int? ClasseId, string? ClasseLibelle, 
    List<int> ParentIds,
    string? Speciality, string? Department,
    string? Profession, string? Address, List<int> ChildrenIds)
{
    public static UserResponse From(User u) => new(
        u.Id, u.Email, u.FullName, u.Role, u.Phone,
        u.MustChangePassword, u.IsActive, u.CreatedAt,
        u.StudentProfile?.Matricule ?? u.TeacherProfile?.Matricule,
        u.StudentProfile?.BirthDate,
        u.StudentProfile?.ClasseId,
        u.StudentProfile?.Classe?.Libelle, 
        u.StudentProfile?.Parents.Select(p => p.ParentUserId).ToList() ?? [],
        u.TeacherProfile?.Speciality,
        u.ManagerProfile?.Department,
        u.ParentProfile?.Profession,
        u.ParentProfile?.Address,
        u.ParentProfile?.Children.Select(c => c.StudentUserId).ToList() ?? []);
}