using Terrace.Core;

namespace Terrace.Simulation;

public sealed record BoycottChoice(FixtureId Game,PersonalTripId Trip,EventId Ballot,OrganizationId Group,
    EventId Credential,DateOnly Day,int Hours,int Pledged);

public sealed partial class CampaignSimulator
{
    public BoycottChoice? PreviewBoycottReply(FixtureId game)
    {
        if(_world.Career is not {IsPersonalMode:true} career ||
           career.Trips.Find(t=>t.FixtureId==game) is not {Travel:PersonalTravel.HomeTicket,Result:null,Pledge:null} ticket)
            return null;
        var f=GetFixture(game);
        var day=_world.CurrentDate;
        var who=career.CharacterId;
        if(f.Result!=null || f.Date<=day || _world.StadiumIdentificationOn(f) is not { } policy ||
           policy.Credentials.Find(c=>c.CharacterId==who && c.IssuedOn<=day) is not { } permit ||
           policy.Boycotts.Find(b=>b.FixtureId==game && b.Approved && b.Result==null && b.Pledged.Contains(who) &&
               _world.Organizations[b.OrganizationId].Members.TryGetValue(who,out var status) && WorldState.IsCurrentMember(status))
               is not { } ballot) return null;
        return new(game,ticket.Id,ballot.RecordId,ballot.OrganizationId,permit.RecordId,day,ticket.Hours,ballot.Pledged.Count);
    }

    public BoycottReply ReplyToBoycott(BoycottChoice terms,bool alone)
    {
        if(PreviewBoycottReply(terms.Game)!=terms)
            throw new InvalidOperationException("The ballot, ticket or admission conditions changed.");
        var career=ActiveCareer();
        int slot=career.Trips.FindIndex(t=>t.Id==terms.Trip);
        var ticket=career.Trips[slot];
        var reply=new BoycottReply(terms.Ballot,terms.Group,terms.Day,alone,terms.Credential);
        career.Trips[slot]=ticket with {Pledge=reply};
        var record=reply.Evidence(career.CharacterId,ticket);
        _world.History.Add(record);
        if (!alone && ticket.Welcome is { End:null })
            FinishWelcome(career, slot, WelcomeResult.StayedAway, record.Id, terms.Day);
        if (!alone && ticket.Interval is { End:null })
            FinishInterval(career,slot,new(terms.Day,IntervalResult.Cancelled,null,null,record.Id,null));
        if (!alone && ticket.Scarf is { End:null } scarf)
            FinishScarf(career,slot,new(terms.Day,ScarfResult.StayedAway,record.Id,null,scarf.Before));
        return reply;
    }
}
