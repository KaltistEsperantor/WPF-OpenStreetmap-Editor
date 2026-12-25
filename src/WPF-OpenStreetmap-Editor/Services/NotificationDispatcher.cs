namespace WPF_OpenStreetmap_Editor.Services;

public sealed class NotificationDispatcher : IDisposable {
    private readonly ISystemNotificationService _systemNotifications;
    private readonly Action<Exception>? _onError;

    public NotificationDispatcher(ISystemNotificationService systemNotifications, Action<Exception>? onError = null) {
        _systemNotifications = systemNotifications;
        _onError = onError;
    }

    public bool Notify(string title, string message, Action? fallback = null) {
        try {
            if (_systemNotifications.TryShow(title, message)) {
                return true;
            }
        } catch (Exception ex) {
            _onError?.Invoke(ex);
        }

        fallback?.Invoke();
        return false;
    }

    public void Dispose() {
        if (_systemNotifications is IDisposable disposable) {
            disposable.Dispose();
        }
    }
}
