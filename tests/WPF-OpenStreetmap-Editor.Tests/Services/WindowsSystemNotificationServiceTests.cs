using WPF_OpenStreetmap_Editor.Services;

namespace WPF_OpenStreetmap_Editor.Tests.Services;

public sealed class WindowsSystemNotificationServiceTests {
    [Fact]
    public void TryShow_ConsecutiveCalls_RecreatesTrayIconWithDistinctContent() {
        var icons = new List<FakeSystemTrayBalloonIcon>();
        using var service = new WindowsSystemNotificationService(TimeSpan.FromSeconds(1), () => {
            var icon = new FakeSystemTrayBalloonIcon();
            icons.Add(icon);
            return icon;
        });

        service.TryShow("Time for a break", "Rest your eyes.");
        service.TryShow("Happy New Year!", "Have a great year.");

        Assert.Equal(2, icons.Count);
        Assert.True(icons[0].Disposed);
        Assert.Equal(("Time for a break", "Rest your eyes."), icons[0].LastNotification);
        Assert.False(icons[1].Disposed);
        Assert.Equal(("Happy New Year!", "Have a great year."), icons[1].LastNotification);
    }

    [Fact]
    public void Dispose_DisposesActiveTrayIcon() {
        var icon = new FakeSystemTrayBalloonIcon();
        var service = new WindowsSystemNotificationService(TimeSpan.FromSeconds(1), () => icon);

        service.TryShow("Title", "Message");
        service.Dispose();

        Assert.True(icon.Disposed);
    }

    private sealed class FakeSystemTrayBalloonIcon : ISystemTrayBalloonIcon {
        public (string Title, string Message)? LastNotification { get; private set; }
        public bool Disposed { get; private set; }

        public void ShowBalloonTip(int timeoutMilliseconds, string title, string message) {
            LastNotification = (title, message);
        }

        public void Dispose() {
            Disposed = true;
        }
    }
}
