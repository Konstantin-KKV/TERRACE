namespace Terrace.Core;

/// <summary>Every existing balance, posting and quote is denominated in the same fictional
/// campaign unit. There is no conversion when a team travels or a reader changes locale.
/// The display precision does not quantize a transaction, reserve or affordability check.</summary>
public static class CampaignCurrency
{
    public const int DisplayDecimals = 2;

    public static decimal DisplayValue(decimal amount) =>
        decimal.Round(amount, DisplayDecimals, MidpointRounding.AwayFromZero);

    public static string Format(decimal amount, IFormatProvider culture, bool russian, bool receipt = false)
    {
        var shown = DisplayValue(amount);
        // Keep sub-cent adjustments distinguishable from a zero posting.
        var number = shown == 0m && amount != 0m
            ? amount.ToString("0.############################", culture)
            : shown.ToString(receipt ? "N2" : "0.##", culture);
        return number + (russian ? "\u00a0ед." : "\u00a0CU");
    }
}
