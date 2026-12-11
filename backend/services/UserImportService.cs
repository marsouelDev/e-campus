using Backend.Data;
using Backend.Models;
using Backend.Models.DTOs;
using Backend.Models.Enums;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;

namespace Backend.Services;

public class UserImportService(
    ApplicationDbContext db,
    IConfiguration config,
    EmailService mailer)
{
    private const int MaxFileSize = 5 * 1024 * 1024;
    private const int MaxRows = 500;

    public async Task<ImportResult> ImportAsync(Stream fileStream, string fileName, CancellationToken ct)
    {
        if (fileStream.Length > MaxFileSize)
            throw new ArgumentException($"Fichier trop volumineux (max {MaxFileSize / 1024 / 1024} Mo).");

        var errors = new List<ImportError>();
        var created = 0;
        var skipped = 0;
        var total = 0;

        using var workbook = new XLWorkbook(fileStream);
        var worksheet = workbook.Worksheets.FirstOrDefault()
            ?? throw new ArgumentException("Le fichier Excel ne contient aucune feuille.");

        var headers = worksheet.Row(1).Cells()
            .Select(c => c.GetValue<string>().Trim())
            .ToList();

        var requiredColumns = new[] { "FullName", "Email", "Role" };
        foreach (var col in requiredColumns)
        {
            if (!headers.Contains(col, StringComparer.OrdinalIgnoreCase))
                throw new ArgumentException($"Colonne obligatoire manquante : {col}");
        }

        var colIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < headers.Count; i++)
            colIndex[headers[i]] = i + 1;

        var lastRow = worksheet.LastRowUsed()?.RowNumber() ?? 1;
        if (lastRow - 1 > MaxRows)
            throw new ArgumentException($"Trop de lignes (max {MaxRows}).");

        var classesCache = await db.Classes
            .Where(c => c.IsActive)
            .ToDictionaryAsync(c => c.Libelle.ToUpperInvariant(), c => c.Id, ct);

        var existingEmails = (await db.Users.Select(u => u.Email.ToUpperInvariant()).ToListAsync(ct))
            .ToHashSet();

        for (int row = 2; row <= lastRow; row++)
        {
            total++;
            var xlRow = worksheet.Row(row);

            var fullName = GetCell(xlRow, colIndex, "FullName")?.Trim();
            var email = GetCell(xlRow, colIndex, "Email")?.Trim();
            var role = GetCell(xlRow, colIndex, "Role")?.Trim();
            var phone = GetCell(xlRow, colIndex, "Phone")?.Trim();
            var birthDate = GetCell(xlRow, colIndex, "BirthDate")?.Trim();
            var classeLibelle = GetCell(xlRow, colIndex, "ClasseLibelle")?.Trim();
            var speciality = GetCell(xlRow, colIndex, "Speciality")?.Trim();
            var department = GetCell(xlRow, colIndex, "Department")?.Trim();
            var profession = GetCell(xlRow, colIndex, "Profession")?.Trim();
            var address = GetCell(xlRow, colIndex, "Address")?.Trim();

            if (string.IsNullOrWhiteSpace(fullName) && string.IsNullOrWhiteSpace(email))
            {
                total--;
                continue;
            }

            var rowErrors = new List<string>();

            if (string.IsNullOrWhiteSpace(fullName))
                rowErrors.Add("Nom manquant");
            if (string.IsNullOrWhiteSpace(email))
                rowErrors.Add("Email manquant");
            else if (!email.Contains("@") || !email.Contains("."))
                rowErrors.Add("Email invalide");
            else if (existingEmails.Contains(email.ToUpperInvariant()))
                rowErrors.Add("Email déjà utilisé");

            if (string.IsNullOrWhiteSpace(role))
                rowErrors.Add("Rôle manquant");
            else if (!Roles.All.Contains(role))
                rowErrors.Add($"Rôle invalide : {role} (valeurs : {string.Join(", ", Roles.All)})");

            int? classeId = null;
            if (role == Roles.Etudiant)
            {
                if (!string.IsNullOrWhiteSpace(classeLibelle))
                {
                    if (classesCache.TryGetValue(classeLibelle.ToUpperInvariant(), out var cid))
                        classeId = cid;
                    else
                        rowErrors.Add($"Classe introuvable : {classeLibelle}");
                }
            }

            if (rowErrors.Count > 0)
            {
                errors.Add(new ImportError(row, fullName ?? "?", email ?? "?", string.Join(" ; ", rowErrors)));
                skipped++;
                continue;
            }

            try
            {
                var user = new User
                {
                    Email = email!,
                    FullName = fullName!,
                    Phone = phone,
                    Role = role!,
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword(config["DefaultUserPassword"] ?? "ecampus2026"),
                    MustChangePassword = true,
                    IsActive = true
                };
                db.Users.Add(user);
                await db.SaveChangesAsync(ct);

                switch (role)
                {
                    case Roles.Etudiant:
                        db.StudentProfiles.Add(new StudentProfile
                        {
                            UserId = user.Id,
                            Matricule = $"ETU{DateTime.UtcNow.Year}{user.Id:D4}",
                            BirthDate = ParseDate(birthDate),
                            ClasseId = classeId
                        });
                        break;

                    case Roles.Enseignant:
                        db.TeacherProfiles.Add(new TeacherProfile
                        {
                            UserId = user.Id,
                            Matricule = $"ENS{DateTime.UtcNow.Year}{user.Id:D4}",
                            Speciality = speciality
                        });
                        break;

                    case Roles.Responsable:
                        db.ManagerProfiles.Add(new AcademicManagerProfile
                        {
                            UserId = user.Id,
                            Department = department
                        });
                        break;

                    case Roles.Parent:
                        db.ParentProfiles.Add(new ParentProfile
                        {
                            UserId = user.Id,
                            Profession = profession,
                            Address = address
                        });
                        break;
                }

                await db.SaveChangesAsync(ct);
                _ = mailer.SendWelcomeAsync(user.Email, user.FullName, config["DefaultUserPassword"] ?? "ecampus2026");

                existingEmails.Add(email.ToUpperInvariant());
                created++;
            }
            catch (Exception ex)
            {
                errors.Add(new ImportError(row, fullName ?? "?", email ?? "?", $"Erreur interne : {ex.Message}"));
                skipped++;
            }
        }

        return new ImportResult(total, created, skipped, errors);
    }

    private static string? GetCell(IXLRow row, Dictionary<string, int> colIndex, string columnName)
    {
        if (!colIndex.TryGetValue(columnName, out var index))
            return null;

        var cell = row.Cell(index)!;  

        if (cell.IsEmpty())
            return null;

        return cell.GetValue<string>();
    }

    private static DateOnly? ParseDate(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        if (DateOnly.TryParse(s, out var d)) return d;
        if (DateTime.TryParse(s, out var dt)) return DateOnly.FromDateTime(dt);
        return null;
    }
}
