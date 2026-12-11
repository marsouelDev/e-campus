using ECampus.TextBook.Infrastructure.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Chaîne de connexion manquante !");

builder.Services.AddDbContext<ECampusTextBookDbContext>(options =>
    options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString))
);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
       options.Events = new Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerEvents
{
    OnMessageReceived = context =>
{
    var header = context.Request.Headers["Authorization"].ToString();
    var token = header.StartsWith("Bearer ") ? header.Substring(7) : header;

    var suspects = token
        .Where(c => !(char.IsAsciiLetterOrDigit(c) || c == '-' || c == '_' || c == '.'))
        .Select(c => ((int)c).ToString());

    Console.WriteLine($"=== TOKEN : longueur={token.Length} | parties={token.Split('.').Length} | suspects=[{string.Join(",", suspects)}]");
    return System.Threading.Tasks.Task.CompletedTask;
},
    OnAuthenticationFailed = context =>
    {
        Console.WriteLine("=== ERREUR JWT === : " + context.Exception.Message);
        return System.Threading.Tasks.Task.CompletedTask;
    },
    OnTokenValidated = context =>
    {
        Console.WriteLine("=== TOKEN VALIDE === : Utilisateur authentifié avec succès !");
        return System.Threading.Tasks.Task.CompletedTask;
    }
};

        options.TokenValidationParameters = new Microsoft.IdentityModel.Tokens.TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(
                System.Text.Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"] ?? throw new Exception("Clé JWT manquante")))
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "e-TextBook API", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        In = ParameterLocation.Header,
        Description = "Entrez votre token JWT",
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        BearerFormat = "JWT",
        Scheme = "Bearer"
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            new string[]{}
        }
    });
});

var app = builder.Build();

Console.WriteLine("=== CONFIG JWT e-TextBook ===");
Console.WriteLine($"Key : {builder.Configuration["Jwt:Key"]?.Substring(0, 10)}...");
Console.WriteLine($"Issuer : {builder.Configuration["Jwt:Issuer"]}");
Console.WriteLine($"Audience : {builder.Configuration["Jwt:Audience"]}");
Console.WriteLine("===========================");

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();