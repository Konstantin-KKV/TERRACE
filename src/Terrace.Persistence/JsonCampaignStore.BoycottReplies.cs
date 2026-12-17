using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateBoycottReplies(WorldState w,int version)
    {
        var career=w.Career;
        var count=career?.Trips.Count(t=>t.Pledge!=null) ?? 0;
        if(count>0 && version<BoycottChoiceVersion || count==0 && version==BoycottChoiceVersion ||
           w.History.Count(h=>h.Type==BoycottReply.EvidenceType)!=count ||
           career?.Trips.Exists(t=>t.Result==PersonalTripResult.StayedAway && t.Pledge?.Alone!=false)==true)
            throw new InvalidDataException("Incomplete personal boycott reply.");
        if(count==0 || career==null) return;
        var holder=career.CharacterId;
        var index=IndexFor(w);
        foreach(var t in career.Trips)
        {
            if(t.Pledge is not { } choice) continue;
            var game=index.Fixtures[t.FixtureId].Single();
            var paper=choice.Evidence(holder,t);
            var position=w.History.FindIndex(h=>h.Id==paper.Id);
            if(t.Travel!=PersonalTravel.HomeTicket || t.Venue!=MatchdayVenue.Home || t.OtherSide!=null ||
               choice.On<t.BookedOn || choice.On>w.CurrentDate || choice.On>=game.Date ||
               index.History[paper.Id] is not [{ RestrictedTo.Count:0 } mark] || mark.Date!=choice.On ||
               mark.Provenance!=DataProvenance.Simulated || mark.Type!=paper.Type || mark.Description!=paper.Description ||
               !mark.RelatedEntityIds.SequenceEqual(paper.RelatedEntityIds) ||
               new[]{t.BookedId,choice.Vote,choice.Credential}.Any(id=>index.History[id] is not [{ } eventRow] ||
                   eventRow.Date>choice.On || w.History.FindIndex(h=>h.Id==id)>=position) ||
               w.ClubTransitions.SingleOrDefault(p=>p.ClubId==game.HomeClubId) is not { } policy ||
               !policy.Credentials.Any(c=>c.RecordId==choice.Credential && c.CharacterId==holder && c.IssuedOn<=choice.On) ||
               policy.Boycotts.Find(b=>b.RecordId==choice.Vote) is not {Approved:true} vote ||
               vote.FixtureId!=game.Id || vote.OrganizationId!=choice.Group || vote.On>choice.On || !vote.Pledged.Contains(holder))
                throw new InvalidDataException("Missing ticket, mandate or credential for personal reply.");
            if(t.Result==null) continue;
            if(choice.Alone ? t.Result is not (PersonalTripResult.Attended or PersonalTripResult.AccessDenied or
                   PersonalTripResult.HealthConflict or PersonalTripResult.TimeConflict) ||
                   vote.Result?.Participation.Contains(holder)==true :
                   t.Result!=PersonalTripResult.StayedAway)
                throw new InvalidDataException("Personal choice conflicts with the match outcome.");
            if(w.PassportStamps.Any(s=>s.FixtureId==game.Id && s.CharacterId==holder &&
                (t.Result!=PersonalTripResult.Attended || s.PersonalTripId!=t.Id || s.PlanId!=null)))
                throw new InvalidDataException("Personal reply conflicts with the entry stamp.");
        }
    }
}
