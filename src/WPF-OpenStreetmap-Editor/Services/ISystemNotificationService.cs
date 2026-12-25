namespace WPF_OpenStreetmap_Editor.Services;

public interface ISystemNotificationService {
    bool TryShow(string title, string message);
}
