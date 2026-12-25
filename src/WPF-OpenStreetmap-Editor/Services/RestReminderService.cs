namespace WPF_OpenStreetmap_Editor.Services;

public sealed class RestReminderService {
    public static readonly TimeSpan DefaultReminderDelay = TimeSpan.FromHours(1);

    private readonly DateTime _startedAt;
    private readonly TimeSpan _delay;
    private bool _reminderShown;

    public RestReminderService(DateTime startedAt, TimeSpan? delay = null) {
        _startedAt = startedAt;
        _delay = delay ?? DefaultReminderDelay;
    }

    public bool TryConsumeReminder(DateTime now) {
        if (_reminderShown || now - _startedAt < _delay) {
            return false;
        }

        _reminderShown = true;
        return true;
    }
}
