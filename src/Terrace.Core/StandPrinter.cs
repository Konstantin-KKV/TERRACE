namespace Terrace.Core;

public sealed record StandPressSlip(decimal Opening, decimal Materials, decimal Received, decimal Closing, EventId? Referral);

public sealed record StandPressState(decimal Cash, int Capacity, bool Open, bool Reserve, DateOnly? NextDay,
    int Orders, EventId? Referral, int MatchJobs, decimal MatchIncome, decimal Upkeep, int Suspensions)
{
    public DateOnly? LastReview { get; init; }
}

/// <summary>
/// A small workshop at the Red Stars ground. Programmes settle on the first
/// of the following month, even if nobody ordered a personal zine. The ledger
/// is reproducible from completed home fixtures and paid orders. It does not
/// charge the club or debit the customer a second time.
/// </summary>
public static class StandPrinter
{
    public static bool Available(WorldState world) => PressWire.Available(world);
    public static decimal Stock(EconomyRates rates, int count) => rates.Quote(1m + count * .25m,false);
    public static decimal Fee(EconomyRates rates, int count) => rates.Quote(2m + count * .65m,false);
    private static int Month(DateOnly day) => (day.Year - 1) * 12 + day.Month - 1;
    private static DateOnly First(int month) => new(month / 12 + 1,month % 12 + 1,1);

    public static StandPressState Book(WorldState world, PersonalCareer career,
        IReadOnlyList<PrintEntry> ledger, DateOnly day)
    {
        if (!Available(world) || day > world.CurrentDate) throw new InvalidOperationException("No dated shop here.");
        var start = world.History.First(e => e.Type == "CampaignStarted").Date;
        if (day < start) throw new InvalidOperationException("This printer has not opened.");
        var month = Month(day);
        var orders = ledger.Where(row => row.Action == PrintAction.Order &&
            row.Contract?.Supplier == PrintSupplier.StandPress && row.Day <= day).ToArray();
        var games = world.Fixtures.Where(f => f.HomeClubId == DepotPlacement.Club &&
                f.Date >= start && Month(f.Date) < month && f.Result != null)
            .GroupBy(f => Month(f.Date)).ToDictionary(g => g.Key,g => g.Count());
        decimal cash = 12m, costs = 0, income = 0;
        int stops = 0, next = 0;
        DateOnly? reviewed = null;
        bool paused = false;
        for (int period=Month(start); period<=month; ++period)
        {
            if (period != Month(start))
            {
                var on = First(period);
                var rates = world.EconomyAt(DepotPlacement.Club,on);
                // Settled programme margin renews working capital. Below
                // the smallest paper purchase the press takes no private work.
                decimal proceeds = 9m * games.GetValueOrDefault(period-1);
                decimal rent = Math.Min(cash + proceeds,rates.Quote(3m,false));
                income += proceeds;
                costs += rent;
                cash += proceeds - rent;
                bool exhausted = cash < Stock(rates,8);
                if (exhausted && !paused) ++stops;
                paused = exhausted;
                reviewed = on;
            }
            while (next < orders.Length && Month(orders[next].Day) == period)
            {
                var slip = orders[next++].Contract!.Shop
                    ?? throw new InvalidOperationException("Missing stand printer receipt.");
                if (slip.Opening != cash) throw new InvalidOperationException("Printer account changed.");
                cash = slip.Closing;
            }
        }
        var now = world.EconomyAt(DepotPlacement.Club,day);
        int capacity = cash >= Stock(now,40) ? 40 : cash >= Stock(now,20) ? 20 : cash >= Stock(now,8) ? 8 : 0;
        // A print-table introduction or a completed delivery opens the staff
        // shift on Friday. A signed but undelivered job earns no preference.
        var placed = orders.Select(row => row.Fixture).ToHashSet();
        var receipt = ledger.LastOrDefault(row => row.Action == PrintAction.OpeningSale && placed.Contains(row.Fixture) &&
            day.DayNumber - row.Day.DayNumber is > 0 and <= IndependentPublication.RepeatDays);
        var meeting = career.CityVisits?.LastOrDefault(v => v.Activity == CityActivity.PrintTable &&
            day.DayNumber - v.On.DayNumber is > 0 and <= 30 && v.City == world.Clubs[DepotPlacement.Club].City);
        var referral = meeting?.Receipt ?? receipt?.Id;
        bool Scheduled(DateOnly when) => when.DayOfWeek is DayOfWeek.Wednesday or DayOfWeek.Saturday ||
            when.DayOfWeek == DayOfWeek.Friday && referral != null &&
            (meeting != null && when.DayNumber-meeting.On.DayNumber <= 30 ||
             receipt != null && when.DayNumber-receipt.Day.DayNumber <= IndependentPublication.RepeatDays);
        DateOnly? nextDay = null;
        if (capacity > 0)
        {
            for (int i=1;i<=7 && day.DayNumber+i <= DateOnly.MaxValue.DayNumber;++i)
                if (Scheduled(day.AddDays(i))) { nextDay = day.AddDays(i); break; }
        }
        else if (month < Month(DateOnly.MaxValue)) nextDay = First(month+1);
        return new(cash,capacity,capacity>0 && Scheduled(day),referral!=null,nextDay,orders.Length,
            referral,games.Values.Sum(),income,costs,stops) { LastReview = reviewed };
    }
}
