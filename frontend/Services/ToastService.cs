namespace Frontend.Services;

public sealed class ToastService
{
    public event Action<ToastMessage>? OnShow;

    public void Show(string message, bool warning = false)
    {
        var toast = new ToastMessage(message, warning);
        OnShow?.Invoke(toast);
    }

    public void Success(string message) => Show(message, warning: false);
    public void Warning(string message) => Show(message, warning: true);
}

public sealed record ToastMessage(string Message, bool Warning, DateTime CreatedAt = default)
{
    public ToastMessage(string message, bool warning)
        : this(message, warning, DateTime.UtcNow) { }
}