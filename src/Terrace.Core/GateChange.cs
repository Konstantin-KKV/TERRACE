namespace Terrace.Core;

/// <summary>Compare two dated versions of the same fixture. A later notice
/// with identical coverage does not take credit for an older change.</summary>
public sealed record GateChange(EventId Notice,DateOnly Announced,DateOnly Effective,bool Required);

public sealed partial class WorldState
{
    public GateChange? ChangeSinceBooking(ClubTransition policy,MatchdayPlan booking,Fixture match)
    {
        if(booking.FixtureId!=match.Id || booking.Cancellation!=null || booking.Outcome!=null ||
           match.Result!=null || match.Date<=CurrentDate || match.Date<policy.TransferOn ||
           match.Kind==FootballFixtureKind.NationalFriendly || !ClubTransitions.Contains(policy)) return null;
        int marker=-1;
        bool Later(DateOnly day,EventId record)
        {
            if(day!=booking.ConfirmedOn) return day>booking.ConfirmedOn;
            if(marker<0) marker=History.FindIndex(h=>h.Id==booking.ConfirmationHistoryId);
            return marker>=0 && History.FindIndex(h=>h.Id==record)>marker;
        }

        // Include simplified admission earned by a successful home boycott,
        // followed by any binding association rulings for this fixture.
        var events=new List<(DateOnly Day,EventId Source,DateOnly Effective,AccessScope Scope)>
            {(policy.AnnouncedOn,policy.AnnouncementId,policy.TransferOn,AccessScope.Ground)};
        foreach(var vote in policy.Boycotts.Where(v=>v.Result?.AccessSimplified==true))
        {
            var day=Fixtures.First(f=>f.Id==vote.FixtureId).Date;
            if(day<match.Date && AdoptedAccessOn(policy,day)==null)
                events.Add((day,vote.Result!.RecordId,day.AddDays(1),AccessScope.Suspended));
        }
        foreach(var hearing in policy.AccessReviews ?? [])
            if(hearing.Decision is {} rule && rule.EffectiveOn<=match.Date)
                events.Add((rule.AdoptedOn,rule.Record,rule.EffectiveOn,rule.After));

        bool previous=false;
        GateChange? last=null;
        foreach(var entry in events.OrderBy(t=>t.Effective))
        {
            var now=CoversFixture(policy,match,entry.Scope);
            if(now==previous) continue;
            if(Later(entry.Day,entry.Source))
                last=last==null ? new(entry.Source,entry.Day,entry.Effective,now) : null;
            previous=now;
        }
        return previous==CoversFixture(policy,match) ? last : null;
    }
}
