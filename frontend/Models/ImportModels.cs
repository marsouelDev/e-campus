namespace Frontend.Models;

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