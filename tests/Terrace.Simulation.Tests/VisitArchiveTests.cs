using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public class VisitArchiveTests
{
    private static readonly OrganizationId Owner = new(Guid.NewGuid());
    private static PassportEntry Mark(int year, string ground, MatchdayVenue venue) =>
        new(new FixtureId(Guid.NewGuid()),new DateOnly(year,10,3),"Bank v Atlas","3-2",venue,
            ground,"Bridge",Owner,"Club",3);

    [Fact]
    public void FilterIsAnIntersectionAndRetainsFirstVisitEvidence()
    {
        var old = Mark(2004,"Park",MatchdayVenue.Away);
        var game = Mark(2027,"Park",MatchdayVenue.Away);
        var home = Mark(2028,"North",MatchdayVenue.Home);
        var league = new LeagueSeason(default,default,"East","2027/28",[],[game.FixtureId,home.FixtureId]);
        var archive = new VisitArchive([home,old,game],[league],
            new Dictionary<FixtureId,ChoreographyResult> { [game.FixtureId] = ChoreographyResult.Partial },
            _ => "Мост",_ => "Friendly");
        var page = Assert.Single(archive.Find(2027,league.DisplayName,"East","Park",MatchdayVenue.Away,
            shows:true,query:"  мост    ATLAS  3-2 "));
        Assert.Equal(2,page.NumberHere);
        Assert.Equal(old.Date,page.FirstHere);
        Assert.Equal(ChoreographyResult.Partial,page.Display);
        Assert.Equal(old,Assert.Single(archive.Find(end:MatchdayVenue.Away,first:true)).Visit);
        Assert.Empty(archive.Find(2027,competition:"Friendly"));
        Assert.Empty(archive.Find(2027,end:MatchdayVenue.Home));
    }

    [Fact]
    public void PrintDoesNotDependOnOtherTicketsOrLocalisation()
    {
        var entry = Mark(2031,"North", MatchdayVenue.Home);
        var history = Enumerable.Range(0,200).Select(i => Mark(1780+i,"North",MatchdayVenue.Home));
        var empty = new Dictionary<FixtureId,ChoreographyResult>();
        var en = new VisitArchive([entry],[],empty,_ => "North", _ => "International");
        var ru = new VisitArchive(history.Append(entry),[],empty,_ => "Север", _ => "Международный");
        Assert.Equal(en.Pages[0].Print,Assert.Single(ru.Find(2031)).Print);
        Assert.Equal(201,ru.Pages[0].NumberHere);
        Assert.Equal(HistoricalPrint.ForVisit(en.Pages[0].Print, false, null, null, null),
            HistoricalPrint.ForVisit(Assert.Single(ru.Find(2031)).Print, false, null, null, null));
    }

    [Fact]
    public void Travel_prints_use_only_transport_covered_by_the_receipt()
    {
        HashSet<PrintSubject> Options(string? option, int? seats) => Enumerable.Range(0, 60)
            .Select(key => HistoricalPrint.ForVisit(key, true, option, seats, null).Subject).ToHashSet();
        PrintSubject[] rail = [PrintSubject.Station, PrintSubject.Platform];
        foreach (var coach in new[] { MatchdayPlanCatalog.AwayCharter, MatchdayPlanCatalog.InternationalCoach,
                     MatchdayPlanCatalog.AwayFleet, MatchdayPlanCatalog.InternationalFleet, CombinedTravel.Domestic })
        {
            var choices = Options(coach, 28);
            Assert.Contains(PrintSubject.Coach, choices);
            Assert.DoesNotContain(choices, rail.Contains);
        }
        var combined = Options(CombinedTravel.Domestic, 23);
        Assert.Contains(PrintSubject.Coach, combined);
        Assert.Contains(PrintSubject.Platform, combined);
        Assert.DoesNotContain(PrintSubject.Coach, Options(MatchdayPlanCatalog.InternationalRail, 4));
        foreach (var options in new[] { Options(null, null), Options(CombinedTravel.International, 22) })
            Assert.True(options.SetEquals([PrintSubject.Ground, PrintSubject.Turnstiles]));
    }

    [Fact]
    public void Exhibition_prints_vary_across_years_without_adding_unrelated_subjects()
    {
        var permanentId = new CommunityEventId(Guid.Parse("10000000-0000-0000-0000-000000000001"));
        foreach (var kind in Enum.GetValues<CommunityEventKind>())
        {
            var frames = Enumerable.Range(2027, 50)
                .Select(year => HistoricalPrint.ForEvent(permanentId, kind, new DateOnly(year, 7, 1))).ToHashSet();
            Assert.True(frames.Count >= 6);
            Assert.All(frames, picture => Assert.InRange(picture.Frame, 0, 3));
            if (kind == CommunityEventKind.Charity)
                Assert.All(frames, picture => Assert.True(picture.Subject is PrintSubject.Station or PrintSubject.Platform));
            if (kind == CommunityEventKind.Tournament)
                Assert.All(frames, picture => Assert.True(picture.Subject is PrintSubject.Terrace or PrintSubject.Turnstiles));
        }
    }
}
