using Terrace.Application;
using Terrace.Core;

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
    }
}
