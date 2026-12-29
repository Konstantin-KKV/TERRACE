using System.Globalization;

namespace Terrace.Application;

/// <summary>Only a literal amount may authorize an ordinary cashbook debit.
/// A typed draft takes priority over an editor's rounded or evaluated value.</summary>
public static class ExpenseEntry
{
    // Null means the arrows or initial numeric control supplied the value.
    // An empty string is a pending correction and must not reuse that value.
    public static decimal? Amount(string? typed, double numeric)
    {
        if (typed is null) return FromControl(numeric);
        var text = typed.Trim().Replace(',', '.');
        var point = text.IndexOf('.');
        if (text.Length == 0 || text.Any(c => !char.IsAsciiDigit(c) && c != '.') ||
            point >= 0 && (point == text.Length - 1 || text.Length - point > 3) ||
            !decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value))
            return null;
        return value > 0 && FromControl((double)value) == value ? value : null;
    }

    private static decimal? FromControl(double value)
    {
        if (!double.IsFinite(value) || value <= 0 || value >= (double)decimal.MaxValue) return null;
        var amount = (decimal)value;
        return amount > 0 && decimal.Round(amount, 2) == amount ? amount : null;
    }
}
