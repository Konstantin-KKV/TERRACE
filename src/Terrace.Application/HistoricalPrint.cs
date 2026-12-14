using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Application;

/// <summary>Illustration choices only. Dates, receipts and attendance come from the original record.</summary>
public enum PrintSubject
{
    HomeEnd, Terrace, Flags, Ground, Turnstiles, Coach, Platform, Station,
    Meeting, Workshop, Threshold, Gallery
}

public readonly record struct HistoricalPrint(PrintSubject Subject, int Frame)
{
    // Neither the filtered album index nor the mutable number of earlier
    // visits may change a picture. Use the existing permanent ticket key.
    public static HistoricalPrint ForVisit(int key, bool away, string? option, int? seats, ChoreographyResult? display)
    {
        uint exposure = (uint)key;
        if (!away)
        {
            if (display is ChoreographyResult.Complete or ChoreographyResult.Partial)
                return Pick(exposure, [PrintSubject.Ground, PrintSubject.HomeEnd, PrintSubject.Terrace]);
            return Pick(exposure, [PrintSubject.Ground, PrintSubject.HomeEnd, PrintSubject.Terrace,
                PrintSubject.Flags, PrintSubject.Turnstiles]);
        }
        var units = option is CombinedTravel.Domestic or CombinedTravel.International
            ? CombinedTravel.FromReceipt(option, seats) : null;
        if (units is { RailSeats: > 0 })
            return Pick(exposure, [PrintSubject.Coach, PrintSubject.Station, PrintSubject.Platform,
                PrintSubject.Turnstiles, PrintSubject.Ground]);
        if (option is MatchdayPlanCatalog.AwayRail or MatchdayPlanCatalog.InternationalRail)
            return Pick(exposure, [PrintSubject.Platform, PrintSubject.Station, PrintSubject.Ground, PrintSubject.Turnstiles]);
        if (units is not null || option is MatchdayPlanCatalog.AwayCharter or MatchdayPlanCatalog.InternationalCoach
            or MatchdayPlanCatalog.AwayFleet or MatchdayPlanCatalog.InternationalFleet)
            return Pick(exposure, [PrintSubject.Coach, PrintSubject.Ground, PrintSubject.Turnstiles]);
        return Pick(exposure, [PrintSubject.Ground, PrintSubject.Turnstiles]);
    }

    public static HistoricalPrint ForEvent(CommunityEventId id, CommunityEventKind kind, DateOnly date)
    {
        uint exposure = (uint)date.DayNumber;
        foreach (byte value in id.Value.ToByteArray()) exposure = unchecked((exposure ^ value) * 16777619u);
        exposure ^= exposure >> 16;
        return kind switch
        {
            CommunityEventKind.Culture => Pick(exposure, [PrintSubject.Meeting, PrintSubject.Workshop,
                PrintSubject.Threshold, PrintSubject.Gallery]),
            CommunityEventKind.Charity => Pick(exposure, [PrintSubject.Station, PrintSubject.Platform]),
            CommunityEventKind.Tournament => Pick(exposure, [PrintSubject.Turnstiles, PrintSubject.Terrace]),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
    }

    private static HistoricalPrint Pick(uint exposure, ReadOnlySpan<PrintSubject> choices)
    {
        var index = (int)(exposure % (uint)choices.Length);
        // Use another part of the key for framing, including an uncropped print.
        return new(choices[index], (int)((exposure >> 12) % 4));
    }
}
