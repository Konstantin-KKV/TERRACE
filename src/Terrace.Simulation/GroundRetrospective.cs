using Terrace.Core;

namespace Terrace.Simulation;

public sealed record GroundRetrospective(EventId Report, FixtureId Fixture, OrganizationId Stand,
    VenueId Site,DateOnly Day,int Participants);

public sealed partial class CampaignSimulator
{
    /// <summary>A dated public performance by this group. No private interviews,
    /// loans, development notes or cancelled plans can supply the feature.</summary>
    public GroundRetrospective? DisplayRetrospective(OrganizationId observer)
    {
        var today=_world.CurrentDate;
        var displays=_world.Choreographies.Where(c=>c.OrganizationId==observer && c.Cancellation==null &&
            c.Outcome is {Result:not ChoreographyResult.NotDisplayed,OrganizerParticipants.Count:>0} show &&
            show.ResolvedOn.Month==today.Month && show.ResolvedOn.Year<today.Year);
        foreach(var display in displays.OrderBy(c=>Math.Abs(c.Outcome!.ResolvedOn.Day-today.Day))
            .ThenByDescending(c=>(today.Year-c.Outcome!.ResolvedOn.Year)%5==0)
            .ThenByDescending(c=>c.Outcome!.Quality??0).ThenBy(c=>c.Id.Value))
        {
            var show=display.Outcome!;
            if(PublishedNewsItem(observer,show.HistoryId) is not { Type:"ChoreographyOutcome" } report ||
                report.Date!=show.ResolvedOn || _world.Fixtures.FirstOrDefault(f=>f.Id==display.FixtureId) is not {Result:not null} game ||
                _world.GroundIdOf(game) is not { } site) continue;
            return new(report.Id,game.Id,observer,site,report.Date,show.Participants);
        }
        return null;
    }
}
