using System.ComponentModel.DataAnnotations;

namespace Backend.Models.DTOs;

public record ClasseCreateDto(
    [Required, MaxLength(50)] string Code,
    [Required, MaxLength(150)] string Libelle,
    string? Niveau = null,
    string? Filiere = null);

public record ClasseUpdateDto(
    [Required, MaxLength(50)] string Code,
    [Required, MaxLength(150)] string Libelle,
    string? Niveau = null,
    string? Filiere = null,
    bool IsActive = true);

public record ClasseResponse(
    int Id, string Code, string Libelle,
    string? Niveau, string? Filiere,
    bool IsActive, int NbEtudiants);