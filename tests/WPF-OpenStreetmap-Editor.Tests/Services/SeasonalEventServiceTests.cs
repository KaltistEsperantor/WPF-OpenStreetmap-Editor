using WPF_OpenStreetmap_Editor.Services;

namespace WPF_OpenStreetmap_Editor.Tests.Services;

public sealed class SeasonalEventServiceTests {
    [Theory]
    [InlineData(2024, 12, 24)]
    [InlineData(2024, 12, 25)]
    [InlineData(2024, 12, 26)]
    public void GetActiveEvent_ReturnsChristmasForSeasonDays(int year, int month, int day) {
        var result = SeasonalEventService.GetActiveEvent(new DateTime(year, month, day, 12, 0, 0));

        Assert.Equal(SeasonalEventKind.Christmas, result);
    }

    [Theory]
    [InlineData(2024, 12, 23)]
    [InlineData(2024, 12, 27)]
    [InlineData(2024, 7, 15)]
    public void GetActiveEvent_ReturnsNoneOutsideSeason(int year, int month, int day) {
        var result = SeasonalEventService.GetActiveEvent(new DateTime(year, month, day, 12, 0, 0));

        Assert.Equal(SeasonalEventKind.None, result);
    }

    [Theory]
    [InlineData(2026, 2, 16)]
    [InlineData(2026, 2, 17)]
    [InlineData(2026, 2, 23)]
    public void GetActiveEvent_ReturnsChineseNewYearForFestivalPeriod(int year, int month, int day) {
        var result = SeasonalEventService.GetActiveEvent(new DateTime(year, month, day, 8, 30, 0));

        Assert.Equal(SeasonalEventKind.ChineseNewYear, result);
    }

    [Theory]
    [InlineData(2026, 2, 15)]
    [InlineData(2026, 2, 24)]
    public void GetActiveEvent_ReturnsNoneOutsideChineseNewYearPeriod(int year, int month, int day) {
        var result = SeasonalEventService.GetActiveEvent(new DateTime(year, month, day, 8, 30, 0));

        Assert.Equal(SeasonalEventKind.None, result);
    }

    [Fact]
    public void GetChineseNewYear_KnownDates() {
        Assert.Equal(new DateTime(2025, 1, 29), SeasonalEventService.GetChineseNewYear(2025));
        Assert.Equal(new DateTime(2026, 2, 17), SeasonalEventService.GetChineseNewYear(2026));
    }

    [Theory]
    [InlineData(2025, 1, 1, true)]
    [InlineData(2025, 1, 2, false)]
    [InlineData(2024, 12, 31, false)]
    public void IsNewYearDay_OnlyMatchesJanuaryFirst(int year, int month, int day, bool expected) {
        var result = SeasonalEventService.IsNewYearDay(new DateTime(year, month, day, 23, 59, 0));

        Assert.Equal(expected, result);
    }

    [Fact]
    public void SeasonalLocalizationKeys_MapToExpectedKeys() {
        Assert.Equal("Seasonal.Christmas.Title", SeasonalEventService.GetTitleLocalizationKey(SeasonalEventKind.Christmas));
        Assert.Equal("Seasonal.Christmas.Message", SeasonalEventService.GetMessageLocalizationKey(SeasonalEventKind.Christmas));
        Assert.Equal("Seasonal.ChineseNewYear.Title", SeasonalEventService.GetTitleLocalizationKey(SeasonalEventKind.ChineseNewYear));
        Assert.Equal("Seasonal.ChineseNewYear.Message", SeasonalEventService.GetMessageLocalizationKey(SeasonalEventKind.ChineseNewYear));
    }
}
