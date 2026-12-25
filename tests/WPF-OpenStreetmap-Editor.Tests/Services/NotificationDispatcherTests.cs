using WPF_OpenStreetmap_Editor.Services;

namespace WPF_OpenStreetmap_Editor.Tests.Services;

public sealed class NotificationDispatcherTests {
    [Fact]
    public void Notify_WhenSystemNotificationShown_SkipsFallback() {
        var system = new FakeSystemNotificationService { Result = true };
        using var dispatcher = new NotificationDispatcher(system);
        var fallbackCalled = false;

        var shown = dispatcher.Notify("Title", "Message", () => fallbackCalled = true);

        Assert.True(shown);
        Assert.False(fallbackCalled);
        Assert.Equal(("Title", "Message"), system.LastNotification);
    }

    [Fact]
    public void Notify_WhenSystemNotificationRejected_InvokesFallback() {
        var system = new FakeSystemNotificationService { Result = false };
        using var dispatcher = new NotificationDispatcher(system);
        var fallbackCalled = false;

        var shown = dispatcher.Notify("Title", "Message", () => fallbackCalled = true);

        Assert.False(shown);
        Assert.True(fallbackCalled);
    }

    [Fact]
    public void Notify_WhenSystemNotificationThrows_ReportsErrorAndInvokesFallback() {
        var exception = new InvalidOperationException("notification unavailable");
        var system = new FakeSystemNotificationService { ExceptionToThrow = exception };
        Exception? reportedError = null;
        using var dispatcher = new NotificationDispatcher(system, ex => reportedError = ex);
        var fallbackCalled = false;

        var shown = dispatcher.Notify("Title", "Message", () => fallbackCalled = true);

        Assert.False(shown);
        Assert.Same(exception, reportedError);
        Assert.True(fallbackCalled);
    }

    [Fact]
    public void Dispose_DisposesDisposableSystemNotificationService() {
        var system = new FakeSystemNotificationService();
        var dispatcher = new NotificationDispatcher(system);

        dispatcher.Dispose();

        Assert.True(system.Disposed);
    }

    private sealed class FakeSystemNotificationService : ISystemNotificationService, IDisposable {
        public bool Result { get; init; } = true;
        public Exception? ExceptionToThrow { get; init; }
        public (string Title, string Message)? LastNotification { get; private set; }
        public bool Disposed { get; private set; }

        public bool TryShow(string title, string message) {
            if (ExceptionToThrow is not null) {
                throw ExceptionToThrow;
            }

            LastNotification = (title, message);
            return Result;
        }

        public void Dispose() {
            Disposed = true;
        }
    }
}
