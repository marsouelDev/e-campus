namespace Backend.Services;

public record FichierUpload(Stream Contenu, string NomFichier, string TypeMime, long Taille);

public interface IStockageFichiers
{
    Task<string> EnregistrerAsync(FichierUpload f, CancellationToken ct);
    Task<(Stream Contenu, string TypeMime, string NomFichier)> OuvrirAsync(string nomStockage, CancellationToken ct);
    Task SupprimerAsync(string nomStockage, CancellationToken ct);
}