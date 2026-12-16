namespace Terrace.Core;

/// <summary>One domestic journey to two matches. Persist only the two existing ticket receipts.
/// The ordered pair and its private history link identify the itinerary after reload.</summary>
public sealed record PersonalItinerary(Fixture First, Fixture Last, WorldCity Home, WorldCity Stop, WorldCity End,
    CityJourney Depart, CityJourney Transfer, CityJourney Return)
{
    public const int MaximumNights = 8;
    public const string FirstLabel = "Two-match outward ticket";
    public const string LastLabel = "Two-match return ticket";
    public int Nights => Last.Date.DayNumber - First.Date.DayNumber;
    public int FirstHours => 4 + (Depart.Kilometres + 149) / 150;
    public int LastHours => 4 + (Return.Kilometres + 149) / 150 + (Nights == 1 ? TransferHours : 0);
    public int TransferHours => (Transfer.Minutes + 59) / 60;
    public DateOnly Deadline => First.Date.AddDays(-Math.Max(Depart.BookingDays, Transfer.BookingDays));
    public int Kilometres => Depart.Kilometres + Transfer.Kilometres + Return.Kilometres;
    public IEnumerable<DateOnly> StopoverDays()
    {
        for (int i = 1; i < Nights; ++i) yield return First.Date.AddDays(i);
    }

    // One hour on each stopover day for arrival and lodging. Divide the city transfer over those
    // dates, including all rounding residue on the earlier dates. An overnight connection uses day two.
    public int RequiredHours(DateOnly day)
    {
        if (day == First.Date) return FirstHours;
        if (day == Last.Date) return LastHours;
        if (day <= First.Date || day >= Last.Date) return 0;
        var index = day.DayNumber - First.Date.DayNumber;
        return 1 + TransferHours / (Nights - 1) + (index <= TransferHours % (Nights - 1) ? 1 : 0);
    }

    public (decimal First, decimal Last, decimal Stay) Fare(EconomyRates rates)
    {
        var lodging = rates.Quote(5m * Nights + 2m * StopoverDays().Count(day =>
            day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)), false);
        return (rates.Quote(24m + Depart.Kilometres * .045m, true),
            rates.Quote(24m + (Transfer.Kilometres + Return.Kilometres) * .045m, true) + lodging, lodging);
    }

    public static PersonalItinerary? Between(WorldState world, ClubId club, Fixture first, Fixture last)
    {
        if (last.Date.DayNumber - first.Date.DayNumber is < 1 or > MaximumNights ||
            CityJourneyRegistry.ForVisitor(world, club, first) is not { } a ||
            CityJourneyRegistry.ForVisitor(world, club, last) is not { } b ||
            CityJourneyRegistry.Between(a.Destination.Id, b.Destination.Id) is not { } transfer ||
            a.Origin.Id != b.Origin.Id || first.Date.DayNumber < 3) return null;
        return new(first, last, a.Origin, a.Destination, b.Destination, a.Journey, transfer, b.Journey);
    }

    public static bool IsLinked(PersonalTravel travel) => travel is PersonalTravel.AwayFirst or PersonalTravel.AwayReturn;
    public static bool HasReservations(PersonalCareer? career) => career?.Trips.Any(t => IsLinked(t.Travel)) == true;
}
