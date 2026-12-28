using Terrace.Core;

namespace Terrace.Simulation;

public enum ReturnChangeBlock { Committed, MatchHours, ReturnHours, Funds }
public sealed record MorningOffer(PersonalTripId Outward,PersonalTripId Homeward,FixtureId Last,
    DateOnly Reviewed,DateOnly TravelOn,int Moved,int AtGame,int AtHome,decimal Night,decimal Balance,
    ReturnChangeBlock? Block);

public sealed partial class CampaignSimulator
{
    public MorningOffer? PreviewMorningReturn(FixtureId id)
    {
        var career=ActiveCareer();
        int i=career.Trips.FindIndex(t=>t.FixtureId==id && t.Travel==PersonalTravel.AwayReturn);
        if(i<=0 || career.Trips[i] is not {Morning:null,Result:null} last ||
            career.Trips[i-1] is not {Result:PersonalTripResult.Attended or PersonalTripResult.AttendedWithGroup} first ||
            BookedItinerary(id) is not {} route || route.Last.Date<=_world.CurrentDate ||
            route.Last.Date==DateOnly.MaxValue || route.Nights>=PersonalItinerary.MaximumNights) return null;
        var day=route.Last.Date.AddDays(1);
        var moved=MorningReturn.HomeHours(route);
        var atGame=PersonalHoursBalance(route.Last.Date)+moved;
        var atHome=PersonalHoursBalance(day)-moved;
        var price=MorningReturn.Room(_world.EconomyAt(GetCharacter(career.CharacterId).ClubAffinity,_world.CurrentDate),route.Last.Date);
        var cash=_world.PersonalBalance(career.CharacterId);
        bool occupied=ItineraryAt(career,day)!=null || JourneyHomeHours(day)>0 || SportingCommitment(career,day) ||
            career.ReservedAtHomeOrCollege(day)>0 || career.SundayBooking(day)!=null || career.SocietyDay(day)!=null ||
            career.MovedHours(day)<0 || career.Trips.Any(t=>!PersonalRefund.Closed(t) && GetFixture(t.FixtureId).Date==day) ||
            career.AwayDays?.Any(d=>d.ScheduleDates().Contains(day))==true;
        ReturnChangeBlock? block=occupied ? ReturnChangeBlock.Committed : atGame<0 ? ReturnChangeBlock.MatchHours :
            atHome<0 ? ReturnChangeBlock.ReturnHours : cash<price ? ReturnChangeBlock.Funds : null;
        return new(first.Id,last.Id,id,_world.CurrentDate,day,moved,atGame,atHome,price,cash,block);
    }

    public MorningReturn MoveReturnToMorning(MorningOffer expected)
    {
        if(expected==null || expected.Block!=null || expected!=PreviewMorningReturn(expected.Last))
            throw new InvalidOperationException("Recheck both dates and the extra night's price.");
        var c=ActiveCareer();
        int i=c.Trips.FindIndex(t=>t.Id==expected.Homeward);
        var last=c.Trips[i];
        var payment=PersonalPayment(c.CharacterId,-expected.Night,MorningReturn.Label);
        var note=AddPersonalHistory(MorningReturn.Evidence,
            FormattableString.Invariant($"Return moved to {expected.TravelOn:yyyy-MM-dd} · {expected.Moved} h · extra night {expected.Night:0.00}."),
            MorningReturn.Links(c.CharacterId,c.Trips[i-1],last,payment));
        var order=new MorningReturn(expected.Reviewed,expected.TravelOn,expected.Moved,expected.Night,payment,note.Id);
        c.Trips[i]=last with {Morning=order,Hours=last.Hours-expected.Moved};
        return order;
    }
}
