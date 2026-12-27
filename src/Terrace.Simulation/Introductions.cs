using Terrace.Core;

namespace Terrace.Simulation;

public sealed record IntroductionRequest(DateOnly Day,EventId Notice,CharacterId Source,CharacterId Target,EventId Meeting);

public sealed partial class CampaignSimulator
{
    // Do not preview what a speaker might say. A known contact can be asked
    // about one other participant, not about a hidden tie or absence reason.
    public IReadOnlyList<IntroductionRequest> IntroductionRequests()
    {
        var c=ActiveCareer();
        if(NeighbourhoodBulletin() is not {Present:null} board ||
            PersonalFreeHours(board.AsOf)<1 || ItineraryAt(c,board.AsOf)!=null) return [];
        var day=board.AsOf;
        var notice=board.Outing.Announcement().Id;
        if(c.Commitments.Any(a=>a.Lead!=null && a.Subject==notice.Value)) return [];
        var contacts=new List<IntroductionRequest>();
        foreach(var source in board.Outing.Crew)
        {
            var talk=c.Commitments.LastOrDefault(a=>a.Kind==CareerCommitmentKind.MeetSupporter && a.Counterpart==source &&
                day.DayNumber-a.On.DayNumber is >0 and <=90);
            if(talk?.OrganizationId is not { } group || _world.IsDissolved(group) ||
               _world.PrimaryClub(c.CharacterId)!=GetOrganization(group).ClubId ||
               !VotingMembers(GetOrganization(group)).Contains(source) ||
               TieOf(c.CharacterId,source) is not {Known:true} || !CompatibleNeighbours(c.CharacterId,source) ||
               ContactAfterBreach(source) is {Stance:not ContactStance.Reconnected} ||
               _world.SectionDuty(source,day) || _world.CourtDuty(source,day) ||
               c.Commitments.Any(a=>a.On==day && (a.Counterpart==source || a.Partner?.Pupil==source || a.OpeningPair?.Peer==source))) continue;
            foreach(var target in board.Outing.Crew.Where(id=>id!=source &&
                !c.Commitments.Any(m=>m.Counterpart==id && m.Kind==CareerCommitmentKind.MeetSupporter)))
                contacts.Add(new(day,notice,source,target,talk.RecordId));
        }
        return contacts;
    }

    public CareerCommitment AskForIntroduction(IntroductionRequest request)
    {
        if(request==null || !IntroductionRequests().Contains(request))
            throw new InvalidOperationException("Recheck the speaker, planned outing and personal calendar.");
        var c=ActiveCareer();
        var prior=c.Commitments.Single(m=>m.RecordId==request.Meeting);
        var plan=NeighbourhoodBulletin()!.Outing;
        var lead=OutingLead.From(_world,plan,prior,request.Target);
        var proof=lead.Entry(c,plan,request.Day,prior);
        var item=new CareerCommitment(CareerCommitmentKind.Introduction,request.Day,1,proof.Id,
            prior.OrganizationId,request.Source,request.Notice.Value){Lead=lead};
        c.Commitments.Add(item);
        _world.History.Add(proof);
        return item;
    }
}
