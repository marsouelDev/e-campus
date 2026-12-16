namespace Backend.Models.DTOs;


public sealed record ImportResult(
    int Total,
    int Created,
    int Skipped,
    List<ImportError> Errors);


public sealed record ImportError(
    int Row,
    string FullName,
    string Email,
    string Message);

public sealed record ImportUserRow(
    int Row,
    string FullName,
    string Email,
    string Role,
    string? Phone,
    string? BirthDate,
    string? ClasseLibelle,
    string? Speciality,
    string? Department,
    string? Profession,
    string? Address);