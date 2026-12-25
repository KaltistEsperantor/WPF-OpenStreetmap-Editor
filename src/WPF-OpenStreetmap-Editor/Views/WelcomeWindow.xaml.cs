using System.ComponentModel;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using MahApps.Metro.IconPacks;
using WPF_OpenStreetmap_Editor.Services;

namespace WPF_OpenStreetmap_Editor.Views;

public enum WelcomeAction {
    EditNow,
    Tutorial
}

public partial class WelcomeWindow : Window {
    private const double DefaultHeight = 500;
    private const double SeasonalHeight = 620;

    private readonly AppSettings _settings;
    private readonly bool _persistSettings;

    public WelcomeWindow(AppSettings settings, bool persistSettings = true, SeasonalEventKind? seasonalEvent = null) {
        ArgumentNullException.ThrowIfNull(settings);

        _settings = settings;
        _persistSettings = persistSettings;
        InitializeComponent();
        VersionTextBlock.Text = LocalizationService.Instance.Format("Startup.Version", HelpContentService.GetVersionText(Assembly.GetExecutingAssembly()));
        ThirdPartyIconsCheckBox.IsChecked = settings.ShowThirdPartyIcons;
        UpdateThirdPartyIconVisibility();
        ThemeService.ApplyWindowTheme(this);
        ApplySeasonalEvent(seasonalEvent ?? SeasonalEventService.GetActiveEvent(DateTime.Now));
    }

    public WelcomeAction SelectedAction { get; private set; } = WelcomeAction.EditNow;

    protected override void OnClosing(CancelEventArgs e) {
        _settings.ShowThirdPartyIcons = ThirdPartyIconsCheckBox.IsChecked == true;
        if (_persistSettings && !AppSettingsService.Save(_settings, out var error)) {
            PersistenceErrorPresenter.Show(this, error);
        }
        base.OnClosing(e);
    }

    private void Close_Click(object sender, RoutedEventArgs e) {
        DialogResult = true;
    }

    private void Tutorial_Click(object sender, RoutedEventArgs e) {
        SelectedAction = WelcomeAction.Tutorial;
        DialogResult = true;
    }

    private void EditNow_Click(object sender, RoutedEventArgs e) {
        SelectedAction = WelcomeAction.EditNow;
        DialogResult = true;
    }

    private void ThirdPartyIconsCheckBox_Changed(object sender, RoutedEventArgs e) {
        UpdateThirdPartyIconVisibility();
    }

    private void UpdateThirdPartyIconVisibility() {
        var visibility = ThirdPartyIconsCheckBox.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        TutorialIcon.Visibility = visibility;
        EditNowIcon.Visibility = visibility;
    }

    private void ApplySeasonalEvent(SeasonalEventKind seasonalEvent) {
        SeasonalAnimationLayer.EventKind = seasonalEvent;
        if (seasonalEvent == SeasonalEventKind.None) {
            SeasonalPanel.Visibility = Visibility.Collapsed;
            SetWindowHeight(seasonal: false);
            return;
        }

        ApplySeasonalPalette(seasonalEvent);
        SeasonalPanelIcon.Kind = seasonalEvent == SeasonalEventKind.Christmas
            ? PackIconLucideKind.TreePine
            : PackIconLucideKind.Sparkles;
        var title = LocalizationService.Instance.GetString(SeasonalEventService.GetTitleLocalizationKey(seasonalEvent));
        SeasonalPanelTitle.Text = title;
        SeasonalPanelMessage.Text = LocalizationService.Instance.GetString(SeasonalEventService.GetMessageLocalizationKey(seasonalEvent));
        SeasonalPanel.Visibility = Visibility.Visible;
        Title = $"{title} - {LocalizationService.Instance.GetString("App.Title")}";
        SetWindowHeight(seasonal: true);
    }

    private void ApplySeasonalPalette(SeasonalEventKind seasonalEvent) {
        var isChineseNewYear = seasonalEvent == SeasonalEventKind.ChineseNewYear;
        SeasonalPanel.SetResourceReference(
            Border.BackgroundProperty,
            isChineseNewYear ? ThemeService.ChineseNewYearPanelBrushKey : "Theme.SelectionBrush");
        var foregroundKey = isChineseNewYear ? ThemeService.ChineseNewYearTextBrushKey : "Theme.SelectionTextBrush";
        SeasonalPanelIcon.SetResourceReference(Control.ForegroundProperty, foregroundKey);
        SeasonalPanelTitle.SetResourceReference(TextBlock.ForegroundProperty, foregroundKey);
        SeasonalPanelMessage.SetResourceReference(TextBlock.ForegroundProperty, foregroundKey);
    }

    private void SetWindowHeight(bool seasonal) {
        var targetHeight = seasonal ? SeasonalHeight : DefaultHeight;
        var workingHeight = SystemParameters.WorkArea.Height;
        Height = workingHeight > 0
            ? Math.Min(targetHeight, Math.Max(MinHeight, workingHeight - 16))
            : targetHeight;
    }
}
