using Frontend.Components;
using Frontend.Services;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddServerSideBlazor(options =>
{
    options.MaxBufferedUnacknowledgedRenderBatches = 10;
}).AddHubOptions(options =>
{
    options.MaximumReceiveMessageSize = 100 * 1024 * 1024;  // 100 Mo
    options.StreamBufferCapacity = 200;
    options.EnableDetailedErrors = builder.Environment.IsDevelopment();
});

// Appels vers l'API .NET
var apiBase = builder.Configuration["Api:BaseUrl"]
    ?? throw new InvalidOperationException("Api:BaseUrl est manquante.");
builder.Services.AddHttpClient("api", c =>
{
    c.BaseAddress = new Uri(apiBase.TrimEnd('/') + "/");
    c.Timeout = TimeSpan.FromMinutes(5);  // 5 min pour uploads
});

// Services
builder.Services.AddScoped<AuthSession>();
builder.Services.AddScoped<ApiClient>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<ClassService>();
builder.Services.AddScoped<ToastService>();
builder.Services.AddScoped<BabillardService>();
// --- Module e-Académie ---
builder.Services.AddScoped<AnneeAcademieService>();
builder.Services.AddScoped<JournalService>();
builder.Services.AddScoped<StructureService>();
builder.Services.AddScoped<EnseignementService>();
builder.Services.AddScoped<EmploiDuTempsService>();
builder.Services.AddScoped<AuthenticationStateProvider, SessionAuthStateProvider>();
builder.Services.AddAuthorizationCore();
builder.Services.AddCascadingAuthenticationState();

// Clés de chiffrement
var keysPath = builder.Configuration["DataProtection:KeysPath"];
if (!string.IsNullOrWhiteSpace(keysPath))
{
    builder.Services.AddDataProtection()
        .PersistKeysToFileSystem(new DirectoryInfo(keysPath))
        .SetApplicationName("ecampus-frontend");
}

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();