using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public sealed class ArtContinuityTests
{
    [Theory]
    [InlineData(2026)]
    [InlineData(99)]
    public void Regional_files_never_replace_an_existing_face_or_invent_an_intake_date(int seed)
    {
        var world = RegionalCircuitCampaign.Create(seed, includeSerrandiaPyramid: true);
        var all = new HashSet<SupporterRegister>();
        void Reserve(CharacterId id) => Assert.True(all.Add(Assert.IsType<SupporterRegister>(SupporterRegister.FilePhoto(id, seed))));
        for (int year = 2027; year <= 2076; year++)
        for (int slot = 1; slot <= 16; slot++)
            Reserve(SupporterIntake.CharacterIdFor(year, slot));
        foreach (var (group, count) in new[] { (0, 13), (1, 14), (2, 3), (3, 9), (4, 6) })
            for (int n = 1; n <= count; n++)
                Reserve(new CharacterId(Guid.Parse($"30000000-0000-{group:x4}-0000-{n:x12}")));
        var cast = world.Characters.Values.Where(c => c.Id.Value.ToString().StartsWith("30000000-0000-0005-")).ToList();
        Assert.Equal(48, cast.Count);
        Assert.Equal(36, cast.Count(c => SupporterRegister.IsEarlierFile(c.Id)));
        var hashes = new HashSet<string>();
        var memory = new Dictionary<CharacterId, SupporterRegister>();
        foreach (var person in cast)
        {
            Assert.Null(SupporterRegister.IntakeYear(person.Id));
            var file = SupporterRegister.FilePhoto(person.Id, seed);
            Assert.Equal(file, SupporterRegister.Find(person.Id));
            var address = Assert.IsType<SupporterRegister>(file);
            Reserve(person.Id);
            memory.Add(person.Id, address);
            if (address.SinglePrint is { } single)
            {
                Assert.Equal(person.Id.Value, single.Founder);
                Assert.Equal(SupporterRegister.FounderSingles, address.Sheet);
                Assert.True(hashes.Add(single.Sha256));
                Assert.False(single.ReleaseAllowed);
                Assert.DoesNotContain(single.Number, new[] { 8, 17, 20, 21, 25, 28 });
                Assert.True(SupporterRegister.IsEarlierFile(person.Id));
            }
            else
            {
                Assert.Equal(15, address.Sheet);
                Assert.InRange(address.Cell, 5, 63);
            }
            if (!SupporterRegister.IsEarlierFile(person.Id))
            {
                Assert.True(person.BirthDate.AddYears(20) <= world.CurrentDate);
                Assert.True(person.BirthDate.AddYears(25) > world.CurrentDate);
            }
        }
        Assert.Equal(893, all.Count);
        Assert.Equal(11, hashes.Count);
        Assert.Equal(37, memory.Values.Count(file => file.Sheet == 15));
        foreach (var (id, photo) in memory.Reverse())
            Assert.Equal(photo, SupporterRegister.FilePhoto(new CharacterId(Guid.Parse(id.Value.ToString())), seed));
        Assert.Null(SupporterRegister.Find(new CharacterId(Guid.Parse("30000000-0000-0005-0000-000000000068"))));
    }

    [Fact]
    public void Every_previously_cast_regional_founder_keeps_the_same_negative()
    {
        int[] earlier = [25, 6, 27, 15, 7, 18, 29, 12, 32, 34, 43, 50];
        int[] current = [9, 11, 36, 41, 59, 55, 5, 19, 45, 61, 54, 63];
        for (int i = 0; i < 12; i++)
        {
            CharacterId Founder(int offset) =>
                new(Guid.Parse($"30000000-0000-0005-0000-{100 * (i + 1) + offset:x12}"));
            Assert.Equal(new SupporterRegister(15, earlier[i]), SupporterRegister.Find(Founder(1)));
            Assert.Equal(new SupporterRegister(15, current[i]), SupporterRegister.Find(Founder(3)));
            Assert.True(SupporterRegister.IsEarlierFile(Founder(1)));
            Assert.False(SupporterRegister.IsEarlierFile(Founder(3)));
        }
    }

    private static readonly DateOnly Day = new(2031, 7, 24);
    private static readonly Fixture Game = new(default, default, default, Day) { Result = (0, 3) };
    private static readonly PassportEntry Ticket = new(default, Day, "A — B", "0-3", MatchdayVenue.Away,
        "Ground", "City", new OrganizationId(), "Stand", 1);
    private static readonly MatchdayPlan Trip = new(default, default, default, MatchdayPlanCatalog.AwayRail,
        MatchdayVenue.Away, 90, 4, Day.AddDays(-1), default, default)
    {
        Outcome = new MatchdayOutcome(Day, 1, [default], [], default)
    };

    private static HashSet<PrintSubject> Options(MatchdayPlan? plan, ChoreographyResult? display = null,
        bool flags = false, Fixture? fixture = null) =>
        Enumerable.Range(1, 256).Select(key =>
            HistoricalPrint.ForTicket(new VisitArchive.Leaf(Ticket, null, "", 1, Day, display, key, ""),
                fixture ?? Game, plan, true, flags).Subject).ToHashSet();

    [Fact]
    public void Only_paid_attended_legs_illustrate_a_journey_and_the_score_uses_the_right_end()
    {
        var rail = Options(Trip);
        Assert.Contains(PrintSubject.Celebration, rail);
        Assert.Contains(PrintSubject.Station, rail);
        Assert.Contains(PrintSubject.Platform, rail);
        Assert.DoesNotContain(PrintSubject.AfterWhistle, rail);
        Assert.DoesNotContain(PrintSubject.Coach, rail);
        var shortfall = Trip with { Outcome = new MatchdayOutcome(Day, 2, [default], [default], default) };
        Assert.True(Options(shortfall).SetEquals([PrintSubject.Station, PrintSubject.Platform]));
        Assert.True(Options(shortfall with { OptionId = MatchdayPlanCatalog.AwayCharter }).SetEquals([PrintSubject.Coach]));
        foreach (var unknown in new MatchdayPlan?[] { null, Trip with { Cost = 0 }, Trip with { Outcome = null },
            Trip with { Cancellation = new MatchdayPlanCancellation(Day, 0, null, default) },
            Trip with { OrganizationId = new OrganizationId(Guid.NewGuid()) },
            Trip with { FixtureId = new FixtureId(Guid.NewGuid()) } })
            Assert.DoesNotContain(Options(unknown), s => s is PrintSubject.Coach or PrintSubject.Station or PrintSubject.Platform);
        var loss = Options(Trip, fixture: Game with { Result = (3, 0) });
        Assert.Contains(PrintSubject.AfterWhistle, loss);
        Assert.DoesNotContain(PrintSubject.Celebration, loss);
        Assert.DoesNotContain(Options(Trip, fixture: Game with { Date = Day.AddDays(1) }),
            s => s is PrintSubject.Ground or PrintSubject.Celebration or PrintSubject.AfterWhistle);
    }

    [Fact]
    public void Flags_require_the_confirmed_design_and_a_complete_display()
    {
        Assert.Contains(PrintSubject.Flags, Options(null, ChoreographyResult.Complete, true));
        Assert.DoesNotContain(PrintSubject.Flags, Options(null, ChoreographyResult.Complete));
        Assert.DoesNotContain(PrintSubject.Flags, Options(null, ChoreographyResult.Partial, true));
        Assert.DoesNotContain(PrintSubject.Flags, Options(null, ChoreographyResult.NotDisplayed, true));
    }

    [Fact]
    public void Fifty_years_of_return_visits_vary_without_changes_from_filters_and_localization()
    {
        var tickets = Enumerable.Range(2027, 50).Select(y => Ticket with
        {
            FixtureId = new FixtureId(Guid.Parse($"90000000-0000-0000-0000-{y:x12}")),
            Date = new DateOnly(y, 7, 24)
        }).ToArray();
        var empty = new Dictionary<FixtureId, ChoreographyResult>();
        var archive = new VisitArchive(tickets, [], empty, _ => "Мост", _ => "Кубок");
        var seen = new HashSet<HistoricalPrint>();
        foreach (var t in tickets)
        {
            var alone = Assert.Single(new VisitArchive([t], [], empty, _ => "Bridge", _ => "Cup").Pages);
            var row = Assert.Single(archive.Find(t.Date.Year, query: "Мост"));
            var game = Game with { Id = t.FixtureId, Date = t.Date };
            var trip = Trip with { FixtureId = t.FixtureId, Outcome = Trip.Outcome! with { ResolvedOn = t.Date } };
            var photo = HistoricalPrint.ForTicket(row, game, trip, true);
            Assert.Equal(photo, HistoricalPrint.ForTicket(alone, game, trip, true));
            seen.Add(photo);
        }
        Assert.True(seen.Count >= 15);
    }

    [Fact]
    public void Commemorative_events_use_their_own_records()
    {
        var outcome = new CommunityEventOutcome(Day, CommunityEventResult.Completed, [], 1, 1, default, null, null);
        var cup = new CommunityEvent(default, default, CommunityEventKind.Tournament, CommunityEventScale.Open,
            "Cup", "City", "Park", Day.AddDays(-1), Day, 1, 20, null, default, default) { Outcome = outcome };
        Assert.Equal(PrintSubject.Celebration, HistoricalPrint.ForAccession(cup).Subject);
        var tradition = cup with { Outcome = outcome with { TraditionHistoryId = new EventId() } };
        Assert.Equal(PrintSubject.Gallery, HistoricalPrint.ForAccession(tradition).Subject);
        Assert.Equal(HistoricalPrint.ForAccession(tradition), HistoricalPrint.ForAccession(tradition with { Name = "Кубок" }));
    }
}
