using System.Globalization;

namespace WPF_OpenStreetmap_Editor.Services;

public enum SeasonalEventKind {
    None,
    Christmas,
    ChineseNewYear
}

public static class SeasonalEventService {
    public const int ChristmasStartDay = 24;
    public const int ChristmasEndDay = 26;
    public const int ChineseNewYearStartOffsetDays = -1;
    public const int ChineseNewYearEndOffsetDays = 6;

    public static SeasonalEventKind GetActiveEvent(DateTime localDateTime) {
        var date = localDateTime.Date;
        if (date.Month == 12 && date.Day >= ChristmasStartDay && date.Day <= ChristmasEndDay) {
            return SeasonalEventKind.Christmas;
        }

        return IsChineseNewYearPeriod(date) ? SeasonalEventKind.ChineseNewYear : SeasonalEventKind.None;
    }

    public static bool IsNewYearDay(DateTime localDateTime) {
        var date = localDateTime.Date;
        return date.Month == 1 && date.Day == 1;
    }

    public static string GetTitleLocalizationKey(SeasonalEventKind eventKind) {
        return eventKind switch {
            SeasonalEventKind.Christmas => "Seasonal.Christmas.Title",
            SeasonalEventKind.ChineseNewYear => "Seasonal.ChineseNewYear.Title",
            _ => ""
        };
    }

    public static string GetMessageLocalizationKey(SeasonalEventKind eventKind) {
        return eventKind switch {
            SeasonalEventKind.Christmas => "Seasonal.Christmas.Message",
            SeasonalEventKind.ChineseNewYear => "Seasonal.ChineseNewYear.Message",
            _ => ""
        };
    }

    public static DateTime GetChineseNewYear(int year) {
        var calendar = new ChineseLunisolarCalendar();
        return calendar.ToDateTime(year, 1, 1, 0, 0, 0, 0).Date;
    }

    private static bool IsChineseNewYearPeriod(DateTime date) {
        DateTime newYear;
        try {
            newYear = GetChineseNewYear(date.Year);
        } catch (ArgumentOutOfRangeException) {
            return false;
        }

        var daysFromNewYear = (date - newYear).TotalDays;
        return daysFromNewYear >= ChineseNewYearStartOffsetDays &&
               daysFromNewYear <= ChineseNewYearEndOffsetDays;
    }
}
