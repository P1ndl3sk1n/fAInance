using System.Globalization;

namespace fAInance.Web.Components;

/// <summary>Small display helpers shared by the Blazor pages.</summary>
public static class Format
{
    public static string Money(decimal value) => value.ToString("N2", CultureInfo.CurrentCulture);

    public static string SignedMoney(decimal value) =>
        (value > 0 ? "+" : value < 0 ? "−" : "") + Money(Math.Abs(value));

    public static string Date(DateTime value) => value.ToString("dd MMM yyyy", CultureInfo.InvariantCulture);

    public static string Month(DateTime firstOfMonth) => firstOfMonth.ToString("MMMM yyyy", CultureInfo.InvariantCulture);

    public static string Percent(decimal share) => (share * 100).ToString("0", CultureInfo.InvariantCulture) + "%";

    public const string DefaultColor = "#6c757d";
}
