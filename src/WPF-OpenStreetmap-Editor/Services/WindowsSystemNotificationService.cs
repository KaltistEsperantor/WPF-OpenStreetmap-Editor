using System.Drawing;
using System.Windows.Forms;

namespace WPF_OpenStreetmap_Editor.Services;

public sealed class WindowsSystemNotificationService : ISystemNotificationService, IDisposable {
    private static readonly TimeSpan DefaultDisplayDuration = TimeSpan.FromSeconds(10);

    private readonly TimeSpan _displayDuration;
    private readonly Func<ISystemTrayBalloonIcon> _iconFactory;
    private ISystemTrayBalloonIcon? _notifyIcon;
    private System.Windows.Forms.Timer? _hideTimer;

    public WindowsSystemNotificationService(TimeSpan? displayDuration = null)
        : this(displayDuration, static () => new WindowsSystemTrayBalloonIcon()) {
    }

    internal WindowsSystemNotificationService(TimeSpan? displayDuration, Func<ISystemTrayBalloonIcon> iconFactory) {
        _displayDuration = displayDuration ?? DefaultDisplayDuration;
        _iconFactory = iconFactory;
    }

    public bool TryShow(string title, string message) {
        // Windows can keep showing the previous balloon when the same tray icon is reused.
        // Recreate it so consecutive notifications always display their own title and message.
        Dispose();
        _notifyIcon = _iconFactory();
        _notifyIcon.ShowBalloonTip((int)_displayDuration.TotalMilliseconds, title, message);

        _hideTimer = new System.Windows.Forms.Timer {
            Interval = (int)_displayDuration.TotalMilliseconds + 1000
        };
        _hideTimer.Tick += (_, _) => Dispose();
        _hideTimer.Start();
        return true;
    }

    public void Dispose() {
        if (_hideTimer is not null) {
            _hideTimer.Stop();
            _hideTimer.Dispose();
            _hideTimer = null;
        }

        if (_notifyIcon is not null) {
            _notifyIcon.Dispose();
            _notifyIcon = null;
        }
    }
}

internal interface ISystemTrayBalloonIcon : IDisposable {
    void ShowBalloonTip(int timeoutMilliseconds, string title, string message);
}

internal sealed class WindowsSystemTrayBalloonIcon : ISystemTrayBalloonIcon {
    private readonly NotifyIcon _notifyIcon = new() {
        Icon = SystemIcons.Information,
        Text = "WPF OpenStreetmap Editor",
        Visible = true
    };

    public void ShowBalloonTip(int timeoutMilliseconds, string title, string message) {
        _notifyIcon.ShowBalloonTip(timeoutMilliseconds, title, message, ToolTipIcon.Info);
    }

    public void Dispose() {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }
}
