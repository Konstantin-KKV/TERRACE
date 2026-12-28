using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Application;

/// <summary>Illustration choices only. Dates, receipts and attendance come from the original record.</summary>
public enum PrintSubject
{
    HomeEnd, Terrace, Flags, Ground, Turnstiles, Coach, Platform, Station,
    Meeting, Workshop, Threshold, Gallery, Celebration, AfterWhistle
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
        return Pick(exposure, TravelOptions(option, seats));
    }

    private static PrintSubject[] TravelOptions(string? option, int? seats)
    {
        var units = option is CombinedTravel.Domestic or CombinedTravel.International
            ? CombinedTravel.FromReceipt(option, seats) : null;
        if (units is { RailSeats: > 0 })
            return [PrintSubject.Coach, PrintSubject.Station, PrintSubject.Platform,
                PrintSubject.Turnstiles, PrintSubject.Ground];
        if (option is MatchdayPlanCatalog.AwayRail or RailPair.Id or MatchdayPlanCatalog.InternationalRail)
            return [PrintSubject.Platform, PrintSubject.Station, PrintSubject.Ground, PrintSubject.Turnstiles];
        if (units is not null || option is MatchdayPlanCatalog.AwayCharter or MatchdayPlanCatalog.InternationalCoach
            or MatchdayPlanCatalog.AwayFleet or MatchdayPlanCatalog.InternationalFleet)
            return [PrintSubject.Coach, PrintSubject.Ground, PrintSubject.Turnstiles];
        return [PrintSubject.Ground, PrintSubject.Turnstiles];
    }

    // Per-fixture editorial choice. A chapter changes with the actual season,
    // never with the visible row, the first ticket loaded or the active locale.
    public static HistoricalPrint ForTicket(VisitArchive.Leaf leaf, Fixture? fixture, MatchdayPlan? plan,
        bool mapped, bool flagDesign = false)
    {
        var ticket = leaf.Visit;
        if (fixture?.Id != ticket.FixtureId || fixture.Date != ticket.Date) fixture = null;
        if (plan is not { Cancellation: null, Outcome: { Attendance: > 0 } visit, Cost: > 0 }
            || plan.FixtureId != ticket.FixtureId || plan.OrganizationId != ticket.OrganizationId
            || visit.ResolvedOn != ticket.Date || plan.Venue != ticket.Venue) plan = null;

        var away = ticket.Venue == MatchdayVenue.Away;
        var ground = mapped && fixture != null ? PrintSubject.Ground : PrintSubject.Turnstiles;
        var exposure = (uint)leaf.Print;
        foreach (var c in ticket.City + "|" + ticket.Ground) exposure = Mix(exposure, c);
        if (leaf.Season is { } season)
            foreach (var b in season.Id.Value.ToByteArray()) exposure = Mix(exposure, b);
        exposure = Mix(exposure, (uint)ticket.Date.DayNumber);
        exposure = Mix(exposure, (uint)ticket.Party);
        exposure ^= exposure >> 16;
        // Give large photographs six framings including high and low
        // details. Small plates always use the source print at full size.
        var frame = (int)(exposure >> 12) % 6;

        // A linked result can add a supporter close-up. Do not equate playing
        // at home with winning, or a filed but absent display with flown flags.
        PrintSubject? ending = null;
        bool decisive = false;
        if (fixture?.Result is { } result)
        {
            int difference = (result.HomeGoals - result.AwayGoals) * (away ? -1 : 1);
            if (difference != 0) ending = difference > 0 ? PrintSubject.Celebration : PrintSubject.AfterWhistle;
            decisive = Math.Abs(difference) >= 3;
        }
        var shown = leaf.Display is ChoreographyResult.Complete or ChoreographyResult.Partial;
        var subjects = new List<PrintSubject>(8) { ground };
        if (ground != PrintSubject.Turnstiles) subjects.Add(PrintSubject.Turnstiles);
        if (away && plan != null)
        {
            // Keep the catalogue's paid single- and mixed-leg restrictions.
            var legs = TravelOptions(plan.OptionId, plan.Capacity).Where(IsTravel).ToArray();
            if (plan.Outcome!.LeftBehind.Count > 0 && legs.Length != 0)
                return Plate(legs[(int)(exposure % (uint)legs.Length)]);
            subjects.AddRange(legs);
        }
        // Neutral terrace details are available at either end. A flags
        // detail requires the paid revision and a fully delivered display.
        subjects.Add(PrintSubject.Terrace);
        if (!away) subjects.Add(PrintSubject.HomeEnd);
        if (shown && flagDesign && leaf.Display == ChoreographyResult.Complete && exposure % 2 == 0)
            return Plate(PrintSubject.Flags);
        if (shown && exposure % 3 == 0) return Plate(PrintSubject.Terrace);
        // Keep the small expressive close-ups for occasional results. Unlike
        // the wider views these plates cannot sustain multiple crops.
        if (!shown && ending is { } resultDetail && (exposure >> 6) % (decisive ? 5 : 14) == 0)
            return Plate(resultDetail);
        if (fixture?.Kind is FootballFixtureKind.InternationalClubFriendly or FootballFixtureKind.NationalFriendly
            && ground == PrintSubject.Ground && exposure % 3 == 1) return Plate(ground);
        return Plate(subjects[(int)(exposure % (uint)subjects.Count)]);

        HistoricalPrint Plate(PrintSubject subject) => new(subject, subject is PrintSubject.Coach or PrintSubject.Flags
            or PrintSubject.Celebration or PrintSubject.AfterWhistle ? 0 : frame);
        static bool IsTravel(PrintSubject s) => s is PrintSubject.Coach or PrintSubject.Station or PrintSubject.Platform;
    }

    private static uint Mix(uint value, uint part) => unchecked((value ^ part) * 16777619u);

    public static HistoricalPrint ForAccession(CommunityEvent source)
    {
        uint exposure = (uint)source.EventDate.DayNumber;
        foreach (byte value in source.OrganizationId.Value.ToByteArray()) exposure = Mix(exposure, value);
        foreach (byte value in source.Id.Value.ToByteArray()) exposure = Mix(exposure, value);
        foreach (char value in source.Locality + "|" + source.Venue) exposure = Mix(exposure, value);
        if (source.Outcome?.TraditionHistoryId is not null)
            return new(PrintSubject.Gallery, (int)(exposure % 4));
        if (source.Outcome?.TournamentPlace == 1)
            return new(PrintSubject.Celebration, (int)(exposure % 4));
        return EventSubject(source.Kind, exposure);
    }

    public static HistoricalPrint ForEvent(CommunityEventId id, CommunityEventKind kind, DateOnly date)
    {
        uint exposure = (uint)date.DayNumber;
        foreach (byte value in id.Value.ToByteArray()) exposure = unchecked((exposure ^ value) * 16777619u);
        return EventSubject(kind, exposure);
    }

    private static HistoricalPrint EventSubject(CommunityEventKind kind, uint exposure)
    {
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
