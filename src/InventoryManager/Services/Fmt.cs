using System.Globalization;
using DateTime = System.DateTime;

namespace InventoryManager.Services;

/// <summary>Display formatting and time-zone helpers.</summary>
public static class Fmt
{
    private static readonly CultureInfo Us = CultureInfo.GetCultureInfo("en-US");

    /// <summary>Set at startup from the "TimeZone" setting (IANA id, e.g. America/New_York).</summary>
    public static TimeZoneInfo Zone { get; set; } = TimeZoneInfo.Utc;

    public static string Money(decimal v) => v.ToString("C2", Us);
    public static string Money(decimal? v) => v is null ? "–" : Money(v.Value);
    public static string Grams(decimal g) => g.ToString("#,0.##", Us) + " g";
    public static string Kg(decimal g) => g >= 1000 ? (g / 1000m).ToString("#,0.##", Us) + " kg" : Grams(g);
    public static string Num(int n) => n.ToString("N0", Us);

    public static DateTime ToLocal(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone);
    public static DateTime ToUtc(DateTime local) => TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), Zone);
    public static DateTime NowLocal => ToLocal(DateTime.UtcNow);
    public static string Date(DateTime utc) => ToLocal(utc).ToString("MMM d, yyyy", Us);
    public static string DateAndTime(DateTime utc) => ToLocal(utc).ToString("MMM d, yyyy h:mm tt", Us);
}
