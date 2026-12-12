using System.Net.Http.Json;
using System.Text.Json;
using Frontend.Models;
using Microsoft.AspNetCore.Components.Forms;

namespace Frontend.Services;

public sealed class UserService(ApiClient api)
{
    public async Task<List<UserResponse>> GetAllAsync(string? role = null) =>
        await api.GetAsync<List<UserResponse>>(role is null ? "users/all" : $"users/all?role={Uri.EscapeDataString(role)}") ?? [];

    public Task<UserResponse?> GetAsync(int id) => api.GetAsync<UserResponse>($"users/{id}");

    public async Task<CreateUserResult> CreateAsync(UserForm form)
    {
        var body = new
        {
            Email = form.Email.Trim(),
            FullName = form.FullName.Trim(),
            Role = form.Role,
            Phone = Clean(form.Phone),
            BirthDate = Date(form),
            ClasseId = form.Role == Roles.Etudiant ? form.ClasseId : null,
            Speciality = Clean(form.Speciality),
            Department = Clean(form.Department),
            Profession = Clean(form.Profession),
            Address = Clean(form.Address),
            ParentIds = form.Role == Roles.Etudiant ? form.ParentIds : null,
        };

        // Envoie la requête et récupère la réponse brute
        var result = await api.SendWithHeadersAsync<JsonElement>(HttpMethod.Post, "users/create", body);
        var data = result.Data;

        // Parse la réponse { user: {...}, emailSent: true/false }
        UserResponse? user = null;
        var emailSent = false;

        if (data.ValueKind == JsonValueKind.Object)
        {
            // Extraire "user"
            if (data.TryGetProperty("user", out var userProp))
            {
                user = JsonSerializer.Deserialize<UserResponse>(userProp.GetRawText(),
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }

            // Extraire "emailSent"
            if (data.TryGetProperty("emailSent", out var emailProp))
            {
                emailSent = emailProp.GetBoolean();
            }
        }

        if (user is null)
            throw new ApiException(0, "Réponse du serveur invalide.");

        return new CreateUserResult(user, emailSent);
    }

    public Task<UserResponse?> UpdateAsync(int id, UserForm form) =>
        api.SendAsync<UserResponse>(HttpMethod.Put, $"users/update/{id}", new
        {
            FullName = form.FullName.Trim(),
            Phone = Clean(form.Phone),
            IsActive = form.IsActive,
            BirthDate = Date(form),
            ClasseId = form.Role == Roles.Etudiant ? form.ClasseId : null,
            Speciality = Clean(form.Speciality),
            Department = Clean(form.Department),
            Profession = Clean(form.Profession),
            Address = Clean(form.Address),
            ParentIds = form.Role == Roles.Etudiant ? form.ParentIds : null,
        });



    /// Importe des utilisateurs depuis un fichier Excel
    public async Task<ImportResult> ImportAsync(IBrowserFile file)
    {
        using var content = new MultipartFormDataContent();
        var streamContent = new StreamContent(file.OpenReadStream(maxAllowedSize: 5 * 1024 * 1024));
        streamContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        content.Add(streamContent, "file", file.Name);

        var result = await api.SendMultipartAsync<ImportResult>("users/import", content);
        return result ?? throw new ApiException(0, "Réponse du serveur invalide.");
    }

    public Task DeleteAsync(int id) => api.SendAsync<object>(HttpMethod.Delete, $"users/delete/{id}");
    public async Task<bool> ResetPasswordAsync(int id)
    {
        var result = await api.SendAsync<ResetPasswordResponse>(HttpMethod.Post, $"users/{id}/reset-password");
        return result?.EmailSent ?? false;
    }

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
    private static string? Date(UserForm f) => f.Role == Roles.Etudiant ? f.BirthDate?.ToString("yyyy-MM-dd") : null;
}