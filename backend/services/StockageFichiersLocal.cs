namespace Backend.Services;

public class StockageFichiersLocal : IStockageFichiers
{
    private readonly string _racine;

    public StockageFichiersLocal(IWebHostEnvironment env)
    {
        _racine = Path.Combine(env.ContentRootPath, "App_Data", "uploads");
        Directory.CreateDirectory(_racine);
    }

    public async Task<string> EnregistrerAsync(FichierUpload f, CancellationToken ct)
    {
        var ext = Path.GetExtension(f.NomFichier).ToLowerInvariant();
        var nom = $"{Guid.NewGuid():N}{ext}";
        var chemin = Path.Combine(_racine, nom);

        await using var fs = File.Create(chemin);
        await f.Contenu.CopyToAsync(fs, ct);

        return nom;
    }

    public Task<(Stream, string, string)> OuvrirAsync(string nomStockage, CancellationToken ct)
    {
        if (nomStockage.Contains("..") || Path.IsPathRooted(nomStockage))
            throw new ArgumentException("Chemin invalide.");

        var chemin = Path.Combine(_racine, nomStockage);
        if (!File.Exists(chemin))
            throw new FileNotFoundException("Fichier introuvable.");

        return Task.FromResult<(Stream, string, string)>(
            (File.OpenRead(chemin), "application/octet-stream", nomStockage));
    }

    public Task SupprimerAsync(string nomStockage, CancellationToken ct)
    {
        var chemin = Path.Combine(_racine, nomStockage);
        if (File.Exists(chemin))
            File.Delete(chemin);
        return Task.CompletedTask;
    }
}