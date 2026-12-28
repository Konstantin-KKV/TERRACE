using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum StubReserve { Open, Estimate, Collector }
public enum CourtPurpose { AnyClass, Football, Fitness }
public enum StubBlock { Transferred, InSale, Cooling, Adult, Elsewhere, NoHour, Calendar }

// The physical stub belongs to one paid admission. A caption, the passport stamp and a
// group booking are never transferable objects. Reading an older career writes no state.
public sealed record TicketStub(Guid Id, PersonalTripId Admission, FixtureId Fixture, EventId Stamp, Guid Purchase,
    DateOnly Acquired, CharacterId FirstOwner, bool Away, bool FirstVisit, bool Decisive, int Wear)
{
    internal static int PaperCondition(int wear, DateOnly acquired, DateOnly on) =>
        Math.Max(20,100 - wear - (on.DayNumber - acquired.DayNumber) / 180);
    public int Condition(DateOnly on) => PaperCondition(Wear,Acquired,on);

    // Guide in fictional units. A bundled rail receipt proves attendance but not the issuing
    // desk. Away stubs are scarcer locally. Time can increase interest while paper degrades.
    public int Estimate(DateOnly on)
    {
        int age = Math.Min(6, (on.DayNumber - Acquired.DayNumber) / 365);
        int provenance = Away ? 1 : 4;
        int demand = 8 + (Away ? 6 : 1) + age + (FirstVisit ? 3 : 0) + (Decisive ? 2 : 0);
        return Math.Max(2, (demand + provenance) * Condition(on) / 100);
    }

    public int Floor(DateOnly on, StubReserve rule) => rule switch
    {
        StubReserve.Open => 1,
        StubReserve.Estimate => Estimate(on),
        StubReserve.Collector => (Estimate(on) * 13 + 9) / 10,
        _ => throw new ArgumentOutOfRangeException(nameof(rule))
    };
}

public sealed record StubOffer(CharacterId Collector, DateOnly On, int Amount);
public sealed record StubSettlement(EventId Record, CharacterId? Buyer, int Amount, Guid? Credit);
public sealed record StubAuction(TicketStub Stub, DateOnly Listed, StubReserve Reserve, EventId Registration,
    IReadOnlyList<CharacterId> Circle, StubSettlement? Result = null)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public CourtPurpose Purpose { get; init; }

    public const int Days = 3;
    public const int Wait = 7;
    public const string Opened = "StubAuctionOpened";
    public const string Closed = "StubAuctionClosed";
    public const string Sponsored = "StubAuctionPlace";
    public const string Credit = "Court charity proceeds";
    public const string Debit = "Court charity seat";

    public DateOnly Ends() => Listed.AddDays(Days);
    public CharacterId Owner() => Result?.Buyer ?? Stub.FirstOwner;
    public static bool Eligible(Character candidate, Character owner, DateOnly day) =>
        candidate.Id != owner.Id && candidate.ClubAffinity == owner.ClubAffinity && candidate.Age(day) >= 18;

    // One finite allowance per fictional collector per calendar month, shared by every lot
    // at this desk. A buyer cannot spend proceeds or tap the career player's money.
    public static int Allowance(CharacterId id, DateOnly day) =>
        12 + CupPartners.Draw(FormattableString.Invariant($"terrace/stub-wallet/1/{id.Value:N}/{day.Year}/{day.Month}"))[0] % 17;

    public IEnumerable<StubOffer> Offers(int seed, DateOnly through, IEnumerable<StubAuction> previous)
    {
        var close = Ends();
        int guide = Stub.Estimate(Listed);
        foreach (var collector in Circle)
        {
            var draw = CupPartners.Draw(FormattableString.Invariant(
                $"terrace/stub-offer/1/{seed}/{collector.Value:N}/{Stub.Fixture.Value:N}/{Listed.DayNumber}"));
            if (draw[0] % 3 == 0) continue;
            var day = Listed.AddDays(1 + draw[1] % Days);
            if (day > through) continue;
            int used = previous.Where(a => a.Listed < Listed && a.Result?.Buyer == collector &&
                a.Ends().Year == close.Year && a.Ends().Month == close.Month).Sum(a => a.Result!.Amount);
            int value = Math.Min(guide * (55 + draw[2] % 91) / 100, Allowance(collector, close) - used);
            if (value > 0) yield return new(collector, day, value);
        }
    }

    public StubOffer? Winner(int seed, IEnumerable<StubAuction> previous) =>
        Offers(seed, Ends(), previous).Where(b => b.Amount >= Stub.Floor(Listed, Reserve))
            .OrderByDescending(b => b.Amount).ThenBy(b => b.On).ThenBy(b => b.Collector.Value).FirstOrDefault();

    public string Notice() => FormattableString.Invariant(
        $"{Listed:yyyy-MM-dd} · {Reserve} · {Stub.Floor(Listed, Reserve)} · {Stub.Condition(Listed)}") + Restriction(Purpose);
    public Guid[] References(VenueId site) => [Stub.FirstOwner.Value, site.Value, Stub.Id, Stub.Admission.Value,
        Stub.Stamp.Value, Stub.Fixture.Value, Stub.Purchase, .. Circle.Select(id => id.Value)];
    public Guid[] Transfer(VenueId site, StubSettlement outcome) =>
        [Stub.FirstOwner.Value, site.Value, Stub.Id, Registration.Value, outcome.Buyer?.Value ?? Guid.Empty, outcome.Credit ?? Guid.Empty];
    public static string Summary(int amount) => FormattableString.Invariant($"Stub · {amount}");
    public static bool Private(string type) => type is Opened or Closed or Sponsored;
    internal static string Restriction(CourtPurpose purpose) => purpose == CourtPurpose.AnyClass ? "" : $" · {purpose}";
    public static string Fund(VenueId site, CourtPurpose purpose = CourtPurpose.AnyClass) =>
        $"court-access/{site.Value:N}" + (purpose switch
        {
            CourtPurpose.AnyClass => "",
            CourtPurpose.Football => "/football",
            CourtPurpose.Fitness => "/fitness",
            _ => throw new ArgumentOutOfRangeException(nameof(purpose))
        });
    public static string Purse(CharacterId id) => $"collector/{id.Value:N}";
}

public sealed record CourtGrant(DateOnly Day, CharacterId Resident, decimal Rate, Guid Debit, EventId Record)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public CourtPurpose Purpose { get; init; }
    public decimal Paid(VenueId venue) => CourtSlot.At(venue, Day)!.Value.Fee(Rate);
    public string Text(VenueId venue) => FormattableString.Invariant($"Place · {Rate:G29} · {Paid(venue):0.00}") + StubAuction.Restriction(Purpose);
    public Guid[] Links(CharacterId owner, VenueId venue) => [owner.Value, venue.Value, Resident.Value, Debit];
}

// An independent local beneficiary. No spending/release endpoint for a supporter or club.
// Exact balances come from settled transfers and actual attended, staffed places only.
public sealed record CourtCharity(VenueId Venue)
{
    public List<StubAuction> Auctions { get; init; } = [];
    public List<CourtGrant> Grants { get; init; } = [];
    public decimal Received() => Auctions.Sum(a => (decimal)(a.Result?.Amount ?? 0));
    public decimal Spent() => Grants.Sum(g => g.Paid(Venue));
    public decimal Balance() => Received() - Spent();
    public decimal Balance(CourtPurpose purpose) =>
        Auctions.Where(l => l.Purpose == purpose).Sum(l => (decimal)(l.Result?.Amount ?? 0)) -
        Grants.Where(g => g.Purpose == purpose).Sum(g => g.Paid(Venue));

    // Each seat has exactly one receipt. Prefer an earmarked payment for this
    // discipline. Never merge accounts or borrow against an open auction.
    public static CourtPurpose? Funding(CourtClass sport, decimal fee, Func<CourtPurpose,decimal> available)
    {
        CourtPurpose target = sport switch
        {
            CourtClass.Football => CourtPurpose.Football,
            CourtClass.Fitness => CourtPurpose.Fitness,
            _ => CourtPurpose.AnyClass
        };
        if (target == CourtPurpose.AnyClass || fee <= 0m) return null;
        if (available(target) >= fee) return target;
        return available(CourtPurpose.AnyClass) >= fee ? CourtPurpose.AnyClass : null;
    }
    public IEnumerable<EventId> Records()
    {
        foreach (var lot in Auctions)
        {
            yield return lot.Registration;
            if (lot.Result != null) yield return lot.Result.Record;
        }
        foreach (var grant in Grants) yield return grant.Record;
    }
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CourtCharity? Charity { get; set; }
    public int GrantSeats(DateOnly day) => Charity?.Grants.Exists(g => g.Day == day) == true ? 1 : 0;

    public IEnumerable<TicketStub> TicketStubs(WorldState world)
    {
        var owned = Trips.Where(t => t.Result == PersonalTripResult.Attended && t.Cost > 0).ToDictionary(t => t.Id);
        if (owned.Count == 0) yield break;
        var grounds = new HashSet<(string,string)>();
        var games = world.Fixtures.Where(f => f.Result != null).ToDictionary(f => f.Id);
        foreach (var stamp in world.PassportStamps.Where(s => s.CharacterId == CharacterId).OrderBy(s => s.Date))
        {
            bool first = grounds.Add((stamp.City, stamp.Ground));
            if (stamp.PersonalTripId is not { } admission || !owned.TryGetValue(admission, out var trip)
                || trip.FixtureId != stamp.FixtureId || trip.OutcomeId != stamp.HistoryId ||
                !games.TryGetValue(stamp.FixtureId, out var game) || game.Result is not { } score) continue;
            var bytes = CupPartners.Draw($"terrace/used-stub/1/{trip.Id.Value:N}");
            yield return new(new Guid(bytes.AsSpan(0,16)), admission, game.Id, stamp.HistoryId, trip.TransactionId,
                stamp.Date, CharacterId, trip.Venue == MatchdayVenue.Away, first,
                Math.Abs(score.HomeGoals - score.AwayGoals) == 1, 4 + bytes[16] % 21);
        }
    }
}
