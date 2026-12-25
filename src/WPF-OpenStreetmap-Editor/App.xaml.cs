using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using WPF_OpenStreetmap_Editor.Plugins;
using WPF_OpenStreetmap_Editor.Services;
using WPF_OpenStreetmap_Editor.Views;

namespace WPF_OpenStreetmap_Editor;

public partial class App : Application {
    private static readonly TimeSpan MinimumSplashDuration = TimeSpan.FromMilliseconds(1200);
    private static readonly TimeSpan RestReminderCheckInterval = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan AppNotificationFallbackDuration = TimeSpan.FromSeconds(12);
    private readonly PluginHost _pluginHost = new();
    private readonly NotificationDispatcher _notifications = new(
        new WindowsSystemNotificationService(),
        ex => Logger.Error("Failed to show system notification", ex));
    private RestReminderService? _restReminderService;
    private DispatcherTimer? _restReminderTimer;

    public static IReadOnlyList<string> StartupArguments { get; private set; } = [];

    public static bool ShowSystemNotification(string title, string message, MainWindow? fallbackWindow = null) {
        Action? fallback = fallbackWindow is null
            ? null
            : () => fallbackWindow.ShowAppNotification(title, message, duration: AppNotificationFallbackDuration);
        if (Current is App app) {
            return app._notifications.Notify(title, message, fallback);
        }

        fallback?.Invoke();
        return false;
    }

    public static void SetStartupArguments(IEnumerable<string> args) {
        StartupArguments = args.ToArray();
    }

    protected override async void OnStartup(StartupEventArgs e) {
        base.OnStartup(e);
        var appStartedAt = DateTime.Now;

        var settingsPath = AppPaths.ResolveReadPath(AppPaths.SettingsFile, AppPaths.LegacySettingsFile);
        var isFirstLaunch = !File.Exists(settingsPath);
        var settings = AppSettingsService.Load();
        LocalizationService.Instance.Initialize(settings.LanguageId);
        ThemeService.Initialize(settings.ThemeId);

        var stopwatch = Stopwatch.StartNew();
        var splash = new StartupWindow();
        MainWindow = splash;
        splash.Show();

        AppUpdateCheckResult? startupUpdateCheck = null;
        try {
            using var diagnostics = new StartupDiagnosticsService();
            var progress = new Progress<StartupProgressUpdate>(splash.ApplyProgress);
            await diagnostics.RunAsync(progress);
            startupUpdateCheck = diagnostics.LastUpdateCheckResult;
        } catch (Exception ex) {
            Logger.Startup($"启动诊断异常：{ex.GetType().Name}: {ex.Message}");
            splash.ApplyProgress(new StartupProgressUpdate(
                "diagnostics-error",
                LocalizationService.Instance.GetString("Startup.Diagnostics.Title"),
                LocalizationService.Instance.GetString("Startup.Diagnostics.Error"),
                StartupCheckState.Warning,
                0.96));
        }

        var remaining = MinimumSplashDuration - stopwatch.Elapsed;
        if (remaining > TimeSpan.Zero) {
            await Task.Delay(remaining);
        }

        IReadOnlyList<PluginActionRequest> startupPluginActions = [];
        try {
            await _pluginHost.ReloadAsync();
            startupPluginActions = await _pluginHost.PublishAsync(PluginHooks.ApplicationStarted);
        } catch (Exception ex) {
            Logger.Error("Failed to initialize plugins", ex);
        }

        var mainWindow = new MainWindow(_pluginHost, startupPluginActions, startupUpdateCheck);
        MainWindow = mainWindow;
        mainWindow.Show();
        splash.Close();

        StartRestReminder(mainWindow, appStartedAt);

        var now = DateTime.Now;
        if (SeasonalEventService.IsNewYearDay(now)) {
            ShowSystemNotification(
                LocalizationService.Instance.GetString("Notification.NewYear.Title"),
                LocalizationService.Instance.GetString("Notification.NewYear.Message"),
                mainWindow);
        }

        var seasonalEvent = SeasonalEventService.GetActiveEvent(now);
        var startupChoice = WelcomeAction.EditNow;
        if (isFirstLaunch || seasonalEvent != SeasonalEventKind.None) {
            var welcome = new WelcomeWindow(settings, seasonalEvent: seasonalEvent) { Owner = mainWindow };
            welcome.ShowDialog();
            startupChoice = welcome.SelectedAction;
        }

        if (startupChoice == WelcomeAction.Tutorial) {
            _ = mainWindow.Dispatcher.BeginInvoke(new Action(() => mainWindow.ShowHelpWindow()));
        }
    }

    private void StartRestReminder(MainWindow mainWindow, DateTime appStartedAt) {
        _restReminderService = new RestReminderService(appStartedAt);
        _restReminderTimer = new DispatcherTimer {
            Interval = RestReminderCheckInterval
        };
        _restReminderTimer.Tick += (_, _) => {
            if (_restReminderService?.TryConsumeReminder(DateTime.Now) != true) {
                return;
            }

            _restReminderTimer?.Stop();
            ShowSystemNotification(
                LocalizationService.Instance.GetString("Notification.Rest.Title"),
                LocalizationService.Instance.GetString("Notification.Rest.Message"),
                mainWindow);
        };
        _restReminderTimer.Start();
    }

    protected override void OnExit(ExitEventArgs e) {
        _restReminderTimer?.Stop();
        _restReminderTimer = null;
        _restReminderService = null;
        _notifications.Dispose();
        ThemeService.Shutdown();

        try {
            _pluginHost.PublishAsync(PluginHooks.ApplicationStopping).GetAwaiter().GetResult();
            _pluginHost.DisposeAsync().AsTask().GetAwaiter().GetResult();
        } catch (Exception ex) {
            Logger.Error("Failed to stop plugins", ex);
        }

        base.OnExit(e);
    }
}
