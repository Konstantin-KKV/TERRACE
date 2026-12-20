using Terrace.Core;

namespace Terrace.Simulation;

public enum DisplayObstacle { NoDate, NoCrew, Funds, Unavailable }
public sealed record StandAlternative(OrganizationId Owner,FixtureId Source,DisplayShortfall Problem,
    FixtureId Match,DateOnly Day,DateOnly On,string Layout,string Label,int Hands,int Need,decimal Price,decimal Left);
public sealed record DisplayReview(DisplayShortfall Problem,StandAlternative? Proposal=null,
    Choreography? Paid=null,DisplayObstacle? Block=null,FixtureId? ReviewAt=null);

public sealed partial class CampaignSimulator
{
    // Quote the next viable solo job. A partnership is never implied and an
    // old order cannot lend its materials or pay for the new fixture.
    public DisplayReview? RevisitDisplay(OrganizationId id,FixtureId source)
    {
        if(!IsPlayerControlled(id) || ChoreographyFor(id,source) is not { } original ||
           original.OrganizationId!=id || DisplayShortfall.Read(original) is not { } problem) return null;
        var paid=_world.Choreographies.Find(c=>c.FollowUp?.Original==original.Id);
        if(paid!=null) return new(problem,Paid:paid);
        var first=GetFixture(source);
        FixtureId? review=null;
        var block=DisplayObstacle.NoDate;
        foreach(var f in UpcomingMatchdays(id))
        {
            if(f.Date<=first.Date || f.Kind!=FootballFixtureKind.Club ||
               MatchdayVenueFor(id,f.Id)!=MatchdayVenue.Home || ChoreographyFor(id,f.Id)!=null) continue;
            var choices=PreviewChoreographyOptions(id,f.Id).Where(p=>p.PartnerId==null).ToArray();
            if(review==null)
            {
                review=f.Id;
                var complete=choices.Where(p=>p.ProjectedResult==ChoreographyResult.Complete).ToArray();
                block=complete.Length==0 ? DisplayObstacle.NoCrew :
                    complete.All(p=>p.BalanceAfter<0) ? DisplayObstacle.Funds : DisplayObstacle.Unavailable;
            }
            // Prefer a crew no larger than the one that actually turned up.
            // If that is impossible, show the live headcount and minimum.
            var quote=choices.Where(p=>p.ProjectedResult==ChoreographyResult.Complete && p.UnavailableReason==null &&
                    p.BalanceAfter>=0)
                .OrderBy(p=>problem.Present>0 && p.Layout.MinimumParticipants>problem.Present)
                .ThenBy(p=>p.OrganizerCost).ThenBy(p=>p.Layout.MinimumParticipants)
                .ThenBy(p=>p.Layout.Id,StringComparer.Ordinal).FirstOrDefault();
            if(quote!=null)
                return new(problem,new(id,source,problem,f.Id,f.Date,_world.CurrentDate,quote.Layout.Id,
                    quote.Layout.Label,quote.OrganizerParticipants,quote.Layout.MinimumParticipants,quote.OrganizerCost,quote.BalanceAfter));
        }
        return new(problem,Block:block,ReviewAt:review);
    }

    public Choreography ConfirmFollowUp(StandAlternative quote)
    {
        if(quote==null || RevisitDisplay(quote.Owner,quote.Source)?.Proposal!=quote)
            throw new InvalidOperationException("The selected fixture, display or available resources changed.");
        var original=ChoreographyFor(quote.Owner,quote.Source)!;
        var paid=ConfirmChoreography(quote.Owner,quote.Match,quote.Layout);
        var slip=new DisplayRevision(original.Id,quote.Problem.Record,quote.Hands);
        var next=paid with {FollowUp=slip};
        _world.Choreographies[_world.Choreographies.IndexOf(paid)]=next;
        _world.History.Add(slip.Evidence(next));
        return next;
    }
}
