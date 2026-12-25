using WPF_OpenStreetmap_Editor.Services;

namespace WPF_OpenStreetmap_Editor.Tests.Services;

public sealed class RestReminderServiceTests {
    private static readonly DateTime StartedAt = new(2025, 3, 1, 9, 0, 0);

    [Theory]
    [InlineData(0)]
    [InlineData(30)]
    [InlineData(59)]
    public void TryConsumeReminder_DoesNotFireBeforeOneHour(int elapsedMinutes) {
        var service = new RestReminderService(StartedAt);

        var fired = service.TryConsumeReminder(StartedAt.AddMinutes(elapsedMinutes));

        Assert.False(fired);
    }

    [Fact]
    public void TryConsumeReminder_FiresAtOneHourAndOnlyOnce() {
        var service = new RestReminderService(StartedAt);
        var oneHourLater = StartedAt.AddHours(1);

        var first = service.TryConsumeReminder(oneHourLater);
        var second = service.TryConsumeReminder(oneHourLater.AddHours(2));

        Assert.True(first);
        Assert.False(second);
    }

    [Fact]
    public void TryConsumeReminder_UsesCustomDelay() {
        var service = new RestReminderService(StartedAt, TimeSpan.FromMinutes(5));

        Assert.False(service.TryConsumeReminder(StartedAt.AddMinutes(4)));
        Assert.True(service.TryConsumeReminder(StartedAt.AddMinutes(5)));
    }
}
