namespace Terrace.Core;

/// <summary>
/// A single transport contract. The train allocation and the small charter are
/// each available once. Only full coaches repeat. The two option keys and their
/// seat blocks are part of the receipt format. New block sizes need a new key.
/// </summary>
public sealed record CombinedTravel
{
    public const string Domestic = "away-combined";
    public const string International = "international-combined";
    public const int CoachSeats = 20;
    public const int SmallSeats = 8;
    public const int DomesticRailSeats = 3;
    public const int InternationalRailSeats = 4;

    public int Coaches { get; }
    public bool CrossBorder { get; }
    public bool SmallCharter { get; }
    public int RailSeats { get; }
    public int Capacity => Coaches * CoachSeats + (SmallCharter ? SmallSeats : 0) + RailSeats;

    // This immutable allocation is also written on the original debit. It can be
    // checked on load even if a different legal seat total is substituted.
    public string ReceiptLabel
    {
        get
        {
            var parts = new List<string> { CrossBorder ? "Combined international travel" : "Combined travel" };
            if (Coaches > 0) parts.Add(FormattableString.Invariant($"coaches {Coaches} × {CoachSeats}"));
            if (SmallCharter) parts.Add(FormattableString.Invariant($"small charter {SmallSeats}"));
            if (RailSeats > 0) parts.Add(FormattableString.Invariant($"rail {RailSeats}"));
            return string.Join(" · ", parts);
        }
    }

    private CombinedTravel(int coaches, bool smallCharter, int railSeats, bool crossBorder) =>
        (Coaches, SmallCharter, RailSeats, CrossBorder) = (coaches, smallCharter, railSeats, crossBorder);

    public static CombinedTravel? ForRoster(string optionId, int members)
    {
        if (optionId is not (Domestic or International) || members <= SmallSeats) return null;
        var remainder = members % CoachSeats;
        var rail = optionId == International ? InternationalRailSeats : DomesticRailSeats;
        if (remainder == 0 || remainder > SmallSeats + rail) return null;
        var small = remainder > rail;
        var train = !small || remainder > SmallSeats ? rail : 0;
        var extra = (small ? SmallSeats : 0) + train;
        if (members - remainder > int.MaxValue - extra) return null;
        return new CombinedTravel(members / CoachSeats, small, train, optionId == International);
    }

    // Each permitted remainder (rail, small charter, both) identifies one set of
    // vehicles. Reopening a booking never consults today's roster or fares.
    public static CombinedTravel? FromReceipt(string optionId, int? capacity) =>
        capacity is int seats && ForRoster(optionId, seats) is { } units && units.Capacity == seats ? units : null;
}
