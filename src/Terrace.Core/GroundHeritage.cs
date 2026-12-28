namespace Terrace.Core;

public enum HeritageGoal { MuseumPlate, PreserveGate }
public enum HeritageDecision { NoReturningWitness, NoSectorDisplay, Unfunded, ClosedGroup, Acquired, Protected }

/// <summary>First documented paid use of this particular end by the petitioning group.</summary>
public sealed record EndMemory(OrganizationId Group, FixtureId Fixture, ChoreographyId Print,
    EventId Report, string Sector, DateOnly On, CharacterId Witness)
{
    public static EndMemory? First(WorldState world, OrganizationId group, string sector, DateOnly through)
    {
        if (StandSurface.Find(sector) == null) return null;
        var home = world.Fixtures.Where(f => GroundTransfer.Home(f) && f.Result != null && f.Date <= through &&
            world.GroundIdOf(f) == GroundTransfer.Bank).Select(f => f.Id).ToHashSet();
        var source = world.Choreographies.Where(c => c.OrganizationId == group && c.Design?.SectorId == sector &&
                c.Cancellation == null && c.Cost > 0 && home.Contains(c.FixtureId) &&
                c.Outcome is { Result: not ChoreographyResult.NotDisplayed, OrganizerParticipants.Count: > 0 })
            .OrderBy(c => c.Outcome!.ResolvedOn).ThenBy(c => c.Id.Value).FirstOrDefault();
        if (source?.Outcome is not { } report) return null;
        var witness = report.OrganizerParticipants.OrderBy(id => id.Value).First();
        return new(group,source.FixtureId,source.Id,report.HistoryId,sector,report.ResolvedOn,witness);
    }
}

public sealed record EndReview(HeritageDecision Decision, decimal Collected, EventId? Attendance,
    EventId? Art, bool Returned)
{
    public bool Approved() => Decision is HeritageDecision.Acquired or HeritageDecision.Protected;
}

public sealed record EndSettlement(EndReview Review, DateOnly On, Guid? Debit, EventId Record);
public sealed record EndAnniversary(DateOnly On, Guid Debit, EventId Record);

/// <summary>One opt-in, fictional pilot site. The old court stays a community facility.
/// Only first-team football changes address. No club or earlier fixture is rewritten.</summary>
public sealed record GroundTransfer(EndMemory First, CharacterId Delegate, HeritageGoal Goal, bool Guarantee,
    FixtureId Farewell, DateOnly LastMatch, DateOnly Filed, Guid Fee, EventId Notice)
{
    public static readonly ClubId Club = new(Guid.Parse("10000000-0000-0000-0000-000000000001"));
    public static readonly VenueId Bank = new(Guid.Parse("73000000-0000-0000-0000-000000000001"));
    public static readonly CityId City = new(Guid.Parse("72000000-0000-0000-0000-000000000001"));
    public static readonly WorldVenue Wharf = new(new(Guid.Parse("73000000-0000-0008-0081-000000000001")),
        City,"Wharf Park",DataProvenance.Fictional);
    public const string FarewellKind = "NorthBankFarewell";
    public const string FiledKind = "NorthBankFiled", ClosedKind = "NorthBankClosed", AnniversaryKind = "NorthBankAnniversary";
    public const string Filing = "Heritage application", Transfer = "Archive plate transfer",
        Conservation = "Gate conservation", Publication = "Sector anniversary";
    public const decimal FilingFee = 12m, PublicationCost = 8m;
    public const int NoticeDays = 14;
    public EventId? FarewellRecord { get; init; }
    public EndSettlement? Settlement { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public GateRefit? Refit { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public WharfHearing? Hearing { get; init; }
    public decimal EditionPrice(DateOnly day)=>Refit is {Reopened:not null} works && works.Due()<=day ? 4m : PublicationCost;
    public List<EndAnniversary> Editions { get; init; } = [];

    public static bool Home(Fixture f) => f.HomeClubId == Club && f.Kind == FootballFixtureKind.Club &&
        (f.VenueId == null || f.VenueId == Bank);
    public static bool Pilot(WorldState world) => world.LinkedCircuit == null && world.Sandbox == null &&
        world.Clubs.TryGetValue(Club,out var team) && team.HomeVenueId == Bank && team.Name == "Red Stars" &&
        team.Provenance == DataProvenance.Fictional && world.Venues.TryGetValue(Bank,out var ground) &&
        ground is { Name: "North Bank Ground", Provenance: DataProvenance.Fictional } && ground.CityId == City;

    public DateOnly ClosedOn() => LastMatch.AddDays(1);
    public string Category() => Goal == HeritageGoal.MuseumPlate ? Transfer : Conservation;
    public static decimal TargetFor(HeritageGoal goal) => goal == HeritageGoal.MuseumPlate ? 32m : 65m;
    public decimal Target() => TargetFor(Goal);
    public string Payee() => $"venue-trust/{Bank.Value:N}";
    // The operator owns this unique piece of enamel from filing. The date of the
    // approved release, rather than a first visit, transfers it to the museum.
    public Guid Plate() => new(CupPartners.Draw($"terrace/gate-plate/1/{Bank.Value:N}/{First.Sector}").AsSpan(0,16));
    public bool OwnsPlate(OrganizationId owner, Guid id) => First.Group == owner &&
        Settlement?.Review.Decision == HeritageDecision.Acquired && id == Plate();

    public static Fixture? NextFarewell(WorldState world, DateOnly day) => world.Fixtures
        .Where(f => Home(f) && f.Date.DayNumber - day.DayNumber >= NoticeDays && f.Date != DateOnly.MaxValue)
        .OrderBy(f => f.Date).ThenBy(f => f.Id.Value).FirstOrDefault();

    // Pre-existing commitments survive. A notice cannot be placed across them,
    // including cancelled or refunded records with a physical venue on the receipt.
    public static bool PriorBookings(WorldState world, DateOnly last, DateOnly through)
    {
        var later = world.Fixtures.Where(f => f.HomeClubId == Club && f.Date > last &&
            (f.VenueId == null || f.VenueId == Bank)).Select(f => f.Id).ToHashSet();
        return world.MatchdayPlans.Any(p => p.ConfirmedOn < through && later.Contains(p.FixtureId)) ||
            world.Choreographies.Any(p => p.ConfirmedOn < through && later.Contains(p.FixtureId)) ||
            world.ChoreographyProposals.Any(p => p.ProposedOn < through && later.Contains(p.FixtureId)) ||
            world.InternationalPrograms.Any(p => p.AgreedOn < through && later.Contains(p.FixtureId)) ||
            world.Banners.Any(b => b.Bookings.Any(p => p.BookedOn < through && later.Contains(p.FixtureId))) ||
            world.Career?.Trips.Any(p => p.BookedOn < through && later.Contains(p.FixtureId)) == true;
    }

    // Count actual member receipts once towards the target. Cash remains in the
    // treasury and must still be there at settlement. No second grant or credit.
    public decimal Raised(WorldState world) => world.Transactions.Where(t =>
        t.Date > Filed && t.Date <= LastMatch && t.Category == "Membership dues" &&
        t.Source == "Members" && t.Destination == First.Group.Value.ToString() && t.Amount > 0).Sum(t => t.Amount);

    public CharacterId[] ReturningParty(WorldState world)
    {
        var visitors = world.MatchdayPlans.Where(p => p.OrganizationId == First.Group && p.FixtureId == Farewell)
            .SelectMany(p => p.Outcome?.Attendees ?? []);
        var makers = world.Choreographies.Where(c => c.OrganizationId == First.Group && c.FixtureId == Farewell)
            .SelectMany(c => c.Outcome?.OrganizerParticipants ?? []);
        return visitors.Concat(makers).Distinct().OrderBy(id => id.Value).ToArray();
    }
    public string FarewellText(int attendees) => FormattableString.Invariant(
        $"Last home game at North Bank Ground · {LastMatch:yyyy-MM-dd} · {First.Sector} · {attendees} attended");
    public Guid[] FarewellLinks(EventId report, CharacterId[] party) =>
        [First.Group.Value,Notice.Value,Bank.Value,Farewell.Value,report.Value,First.Report.Value,.. party.Select(p => p.Value)];

    public EndReview Evaluate(WorldState world, bool dissolved, bool canPay)
    {
        var visit = world.MatchdayPlans.SingleOrDefault(p => p.OrganizationId == First.Group &&
            p.FixtureId == Farewell && p.Outcome != null)?.Outcome;
        var art = world.Choreographies.SingleOrDefault(c => c.OrganizationId == First.Group &&
            c.FixtureId == Farewell && c.Design?.SectorId == First.Sector &&
            c.Outcome is { Result: not ChoreographyResult.NotDisplayed })?.Outcome;
        bool returned = visit?.Attendees.Contains(First.Witness) == true ||
            art?.OrganizerParticipants.Contains(First.Witness) == true;
        decimal raised = Raised(world);
        var decision = dissolved ? HeritageDecision.ClosedGroup : !returned ? HeritageDecision.NoReturningWitness
            : Goal == HeritageGoal.PreserveGate && art?.OrganizerParticipants.Count is not > 0 ? HeritageDecision.NoSectorDisplay
            : !canPay || !Guarantee && raised < Target() ? HeritageDecision.Unfunded
            : Goal == HeritageGoal.MuseumPlate ? HeritageDecision.Acquired : HeritageDecision.Protected;
        return new(decision,raised,visit?.HistoryId,art?.HistoryId,returned);
    }

    public DateOnly? Anniversary(DateOnly on)
    {
        int years = on.Year - First.On.Year;
        if (years < 1 || on < ClosedOn()) return null;
        var day = First.On.AddYears(years);
        return on >= day && on.DayNumber - day.DayNumber < 14 ? day : null;
    }

    public Guid[] FilingLinks() => [First.Group.Value,Bank.Value,Wharf.Id.Value,First.Fixture.Value,First.Print.Value,
        First.Report.Value,First.Witness.Value,Delegate.Value,Farewell.Value,Plate(),Fee];
    public string FilingText() => FormattableString.Invariant(
        $"North Bank Ground · {First.Sector} · {First.On:yyyy-MM-dd} · {LastMatch:yyyy-MM-dd} · {Goal} · {Guarantee} · {FilingFee}");
    public Guid[] ClosingLinks(EndReview review, Guid? debit) => [First.Group.Value,Notice.Value,Bank.Value,Wharf.Id.Value,
        Farewell.Value,FarewellRecord!.Value.Value,First.Report.Value,First.Witness.Value,Plate(),.. Links(review.Attendance?.Value,review.Art?.Value,debit)];
    private static IEnumerable<Guid> Links(params Guid?[] values) => values.OfType<Guid>();
    public string ClosingText(EndReview review) => FormattableString.Invariant(
        $"North Bank Ground → Wharf Park · {First.Sector} · {review.Decision} · {review.Collected:G29} · {(review.Approved() ? Target() : 0)}");
    public Guid[] EditionLinks(Guid debit) => [First.Group.Value,Bank.Value,First.Print.Value,First.Report.Value,First.Witness.Value,
        First.Fixture.Value,Farewell.Value,Settlement!.Record.Value,debit];
    public string EditionText(DateOnly on) => FormattableString.Invariant(
        $"North Bank Ground · {First.Sector} · {First.On:yyyy-MM-dd} · {on.Year - First.On.Year} · {EditionPrice(on)}");
}

public sealed partial class WorldState
{
    public GroundTransfer? OldEnd { get; set; }
}
