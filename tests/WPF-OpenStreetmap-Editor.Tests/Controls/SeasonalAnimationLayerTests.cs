using WPF_OpenStreetmap_Editor.Controls;
using WPF_OpenStreetmap_Editor.Services;

namespace WPF_OpenStreetmap_Editor.Tests.Controls;

public sealed class SeasonalAnimationLayerTests {
    [Fact]
    public void GetBrushResourceKeys_ChineseNewYear_UsesRedThemeResources() {
        var keys = SeasonalAnimationLayer.GetBrushResourceKeys(SeasonalEventKind.ChineseNewYear);

        Assert.Equal(ThemeService.ChineseNewYearAccentBrushKey, keys.PrimaryBrushKey);
        Assert.Equal(ThemeService.ChineseNewYearAccentBrushKey, keys.SecondaryBrushKey);
    }

    [Fact]
    public void GetBrushResourceKeys_Christmas_KeepsExistingThemeResources() {
        var keys = SeasonalAnimationLayer.GetBrushResourceKeys(SeasonalEventKind.Christmas);

        Assert.Equal("Theme.AccentBrush", keys.PrimaryBrushKey);
        Assert.Equal("Theme.SelectionBrush", keys.SecondaryBrushKey);
    }

    [Fact]
    public void GetChineseNewYearBlessingStyles_UsesFixedSimplifiedAndTraditionalFonts() {
        var styles = SeasonalAnimationLayer.GetChineseNewYearBlessingStyles();

        Assert.Equal(4, styles.Count);
        Assert.All(styles, style => Assert.Equal("福", style.Glyph));
        var fontSources = styles.Select(style => style.Typeface.FontFamily.Source).ToArray();
        Assert.Contains(fontSources, source => source.Contains("Microsoft YaHei", StringComparison.Ordinal));
        Assert.Contains(fontSources, source => source.Contains("KaiTi", StringComparison.Ordinal));
        Assert.Contains(fontSources, source => source.Contains("PMingLiU", StringComparison.Ordinal));
        Assert.Contains(fontSources, source => source.Contains("DFKai-SB", StringComparison.Ordinal));
    }

    [Fact]
    public void GetChineseNewYearPalette_DarkTheme_UsesLighterRedAccentForContrast() {
        var light = ThemeService.GetChineseNewYearPalette("light");
        var dark = ThemeService.GetChineseNewYearPalette("dark");

        Assert.Equal("#C42B1C", light.Panel);
        Assert.Equal("#C42B1C", light.Accent);
        Assert.Equal("#8B1E1E", dark.Panel);
        Assert.Equal("#FF8A80", dark.Accent);
        Assert.Equal("#FFFFFF", light.Text);
        Assert.Equal("#FFFFFF", dark.Text);
    }
}
