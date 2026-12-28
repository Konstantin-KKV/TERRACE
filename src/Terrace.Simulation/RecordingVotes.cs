using Terrace.Core;

namespace Terrace.Simulation;

public sealed record RecordingOffer(CommunityEventId Evening,OrganizationId Owner,RecordingMotion Motion,decimal Cash)
{
    public bool Affordable=>Cash>=Motion.Cost();
}

public sealed partial class CampaignSimulator
{
    // Signatures are collected at the team briefing. An optional purchase never
    // replaces the original two assignments or authorizes a different project.
    public GroupReading[] ReadingChoices(RecordingOffer offer)
    {
        var motion=offer.Motion;
        if(motion.Both || !IsPlayerControlled(offer.Owner) || motion.On!=_world.CurrentDate ||
            !_world.CommunityEvents.Any(e=>e.Id==offer.Evening && e.OrganizationId==offer.Owner &&
                e.Outcome==null && e.Team is {Recording:null,Jobs.Length:2})) return [];
        var used=_world.CommunityEvents.Where(e=>e.OrganizationId==offer.Owner &&
                e.Team?.Recording is {Payment:not null,Reading:not null})
            .Select(e=>e.Team!.Recording!.Reading!.Later).ToHashSet();
        var willing=motion.Roll.Where(v=>v.Vote==RecordingVoice.Support &&
            v.Person!=_world.Career?.CharacterId).Select(v=>v.Person);
        return GroupReading.Options(_world,offer.Owner,motion.On,willing).Where(p=>!used.Contains(p.Later))
            .OrderBy(p=>p.Subject).ToArray();
    }

    public RecordingOffer? PreviewRecording(CommunityEventId id,bool both,GroupReading? reading=null)
    {
        if(_world.CommunityEvents.Find(e=>e.Id==id) is not
           { Kind:CommunityEventKind.Culture,Outcome:null,Team:{Jobs.Length:2,Recording:null} team } evening ||
            evening.EventDate<=_world.CurrentDate || !IsPlayerControlled(evening.OrganizationId)) return null;
        var group=GetOrganization(evening.OrganizationId);
        if(group.LeaderId!=team.Lead) return null;
        var active=VotingMembers(group).ToHashSet();
        if(!active.Contains(team.Lead)) return null;
        var workers=team.Jobs.Select(j=>j.Worker).ToHashSet();
        var (roster,_)=CommunityVenueRoster(group,evening.Kind,evening.EventDate,evening.Scale,evening.ScheduledOn,out _);
        if(_world.NorthRoom?.Nights.Contains(id)==true) roster=ReadingRoster(group);
        if(DebateEventRoster(evening) is {} teams) roster=teams;
        var present=roster.ToHashSet();
        var rule=group.Governance switch
        {
            GovernanceKind.Democratic=>RecordingRule.Members,
            GovernanceKind.CollectiveCouncil=>RecordingRule.Council,
            _=>RecordingRule.Circle
        };
        // A leader cannot bind the two volunteers by fiat. A cooperative
        // appointment uses the actual founding register and its delegate.
        var speaker=team.Lead;
        EventId? seat=null;
        IEnumerable<CharacterId> panel=rule switch
        {
            RecordingRule.Circle=>workers.Append(team.Lead),
            RecordingRule.Council=>Electorate(Politics(group)).Select(s=>s.Id),
            _=>active
        };
        if(_world.ClubTrust is {Ruling.Decision:TrustDecision.Seated} trust && trust.Founder==group.Id &&
           trust.Hearing()<=_world.CurrentDate)
        {
            panel=trust.Members();
            speaker=trust.Delegate;
            seat=trust.Ruling.Record;
            rule=RecordingRule.Trust;
        }
        var electorate=panel.Distinct().OrderBy(p=>p.Value).ToArray();
        var available=electorate.Where(p=>p!=_world.Career?.CharacterId && active.Contains(p) && present.Contains(p) &&
            !_world.OutOfStandDuty(group.Id,p,evening.EventDate) &&
            TieOf(p,team.Lead) is not {Known:true,Trust:<0}).ToHashSet();
        var (archive,aid)=CrewProposal.Candidates(_world,group.Id,_world.CurrentDate,available);
        var previous=EventTeam.Credits(_world,group.Id,_world.CurrentDate)
            .Where(s=>s.Meeting.Kind==CommunityEventKind.Culture).Select(s=>s.Job.Worker).ToHashSet();
        RecordingVoice Voice(CharacterId person)
        {
            if(!active.Contains(person) || !present.Contains(person) ||
               _world.OutOfStandDuty(group.Id,person,evening.EventDate)) return RecordingVoice.Away;
            var known=TieOf(person,team.Lead);
            if(person!=team.Lead && known is { Known:true, Trust:<0 }) return RecordingVoice.KeepFunds;
            // People who have delivered aid together want to keep funds for
            // the next drive. The archive pair accepts a smaller counteroffer.
            if(aid?.Includes(person)==true) return both ? RecordingVoice.KeepFunds : RecordingVoice.Support;
            if(archive?.Includes(person)==true) return RecordingVoice.Support;
            // Taking a second interview requires evidence that a volunteer
            // has the skills, has delivered before or can rely on the chair.
            var keen=previous.Contains(person) || GetCharacter(person).Skills.Contains(CharacterSkill.CulturalWork) ||
                known is { Known:true, Trust:>=GovernancePolicy.RecommendationTrust };
            if(both && !keen) return RecordingVoice.KeepFunds;
            return (workers.Contains(person) || keen || person==speaker) ? RecordingVoice.Support : RecordingVoice.KeepFunds;
        }
        var roll=electorate.Select(p=>new RecordingVoter(p,Voice(p))).ToArray();
        if(roll.Length<2 || !roll.Any(v=>v.Person==speaker)) return null;
        var offer=new RecordingOffer(id,group.Id,new RecordingMotion(rule,team.Lead,speaker,_world.CurrentDate,both,roll,seat,null)
            { Archive=archive,Aid=aid,Reading=reading },group.Cash);
        if(reading==null) return offer;
        if(!ReadingChoices(offer).Contains(reading)) return null;
        // A named reader must already be willing. Other budget-conscious
        // members can back the edition when both records are their own history.
        // Participation never cancels a refusal to work with this chair.
        var shared=_world.CommunityEvents.Where(e=>e.OrganizationId==group.Id &&
                e.Outcome is {} report && (report.HistoryId==reading.Earlier || report.HistoryId==reading.Later))
            .Select(e=>e.Outcome!.Participants).ToArray();
        var revised=roll.Select(v=>v.Vote==RecordingVoice.KeepFunds && available.Contains(v.Person) &&
            shared.Length==2 && shared.All(attended=>attended.Contains(v.Person))
            ? v with {Vote=RecordingVoice.Support} : v).ToArray();
        return offer with {Motion=offer.Motion with {Roll=revised}};
    }

    public RecordingMotion DecideRecording(RecordingOffer offer)
    {
        if(offer?.Motion?.Roll==null || !offer.Affordable ||
           PreviewRecording(offer.Evening,offer.Motion.Both,offer.Motion.Reading) is not {} current ||
           current.Owner!=offer.Owner || current.Cash!=offer.Cash ||
           current.Motion with { Roll=offer.Motion.Roll }!=offer.Motion ||
           !current.Motion.Roll.SequenceEqual(offer.Motion.Roll))
            throw new InvalidOperationException("Reopen the team's current recording proposal.");
        int index=_world.CommunityEvents.FindIndex(e=>e.Id==current.Evening);
        var e=_world.CommunityEvents[index];
        var vote=current.Motion;
        if(vote.Result()==RecordingResult.Carried)
        {
            vote=vote with { Payment=_world.NextDeterministicGuid() };
            var group=GetOrganization(current.Owner);
            _world.Transactions.Add(vote.Invoice(group.Id));
            _world.Organizations[group.Id]=group with { Cash=group.Cash-vote.Cost() };
        }
        _world.History.Add(vote.Paper(e,false));
        _world.CommunityEvents[index]=e with { Team=e.Team! with { Recording=vote } };
        return vote;
    }
}
