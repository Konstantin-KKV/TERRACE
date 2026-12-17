using Terrace.Core;

namespace Terrace.Simulation;

public sealed record ChangeOfName(FixtureId Match,OrganizationId Group,CharacterId Previous,CharacterId Recipient,
    int Position,EventId Evidence);

public sealed partial class CampaignSimulator
{
    private (GuestOrder Order,GuestSector Pool,int Quota,CharacterId[] Names)? CharterQueue(OrganizationId owner,FixtureId match)
    {
        if(!IsPlayerControlled(owner) ||
           !_world.GuestSectors.TryGetValue(match,out var sector) ||
           MatchdayPlanFor(owner,match) is not {OptionId:MatchdayPlanCatalog.AwayCharter,Venue:MatchdayVenue.Away,
               Capacity:>0,Outcome:null,Cancellation:null} charter ||
           sector.Orders.Find(o=>o.Payment==charter.TransactionId && o.ReturnedOn==null && o.Change==null) is not { } pass)
            return null;
        var f=GetFixture(match);
        if(f.Result!=null || f.Date.DayNumber-_world.CurrentDate.DayNumber<2 || LeagueCalendar.IsTurnaFinal(f)) return null;
        int quota=sector.Availability(_world.CurrentDate,owner).Allocated;
        if(quota<2 || quota>=pass.Requested || quota>=charter.Capacity) return null;
        var group=GetOrganization(owner);
        var ranked=RankAwaySeats(group,f,WithGuestLimit(charter),FixtureRoster(group,f),false,out _,out _);
        if(RotaFor(group,f,ranked).Places<quota) return null;
        var roster=ranked.Take(pass.Requested).ToArray();
        if(roster.Length<=quota || roster[quota-1]==group.LeaderId || roster[quota-1]==TravelDelegate(owner) ||
           roster[quota-1]==_world.Career?.CharacterId || GetCharacter(roster[quota-1]).Age(f.Date)<18) return null;
        return(pass,sector,quota,roster);
    }

    public IReadOnlyList<ChangeOfName> GuestChanges(OrganizationId owner,FixtureId match)
    {
        if(CharterQueue(owner,match) is not { } q) return [];
        var f=GetFixture(match);
        var choices=new List<ChangeOfName>();
        for(int i=q.Quota;i<q.Names.Length;i++)
        {
            if(q.Names[i]==_world.Career?.CharacterId || GetCharacter(q.Names[i]).Age(f.Date)<18) continue;
            var option=new GuestReissue(_world.CurrentDate,q.Quota,q.Names,q.Names[i]);
            choices.Add(new(match,owner,option.Previous(),option.Recipient,i+1,option.Evidence(q.Pool,q.Order).Id));
        }
        return choices;
    }

    public GuestReissue ChangeGuestName(ChangeOfName offer)
    {
        if(offer==null || !GuestChanges(offer.Group,offer.Match).Contains(offer) ||
           CharterQueue(offer.Group,offer.Match) is not { } q)
            throw new InvalidOperationException("The paid allocation or eligible travelling party changed.");
        var change=new GuestReissue(_world.CurrentDate,q.Quota,q.Names,offer.Recipient);
        var receipt=change.Evidence(q.Pool,q.Order);
        int index=q.Pool.Orders.FindIndex(o=>o.Payment==q.Order.Payment);
        q.Pool.Orders[index]=q.Order with {Change=change};
        _world.History.Add(receipt);
        return change;
    }
}
