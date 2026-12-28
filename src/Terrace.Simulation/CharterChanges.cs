using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    private CharterReply ReconsiderCharter(Organization group,CharterMotion rejected)
    {
        var chair=rejected.Chair;
        var today=_world.CurrentDate;
        var opposed=rejected.Seats.Where(s=>!s.Consents()).Select(s=>new CharacterId(s.Member)).ToHashSet();
        var result=new CharterReply(rejected.Paper().Id,group.LeadershipConfidence,group.Cash,
            SectionFootballReserve(group),null,null,0);
        foreach (var art in _world.Choreographies.Where(c=>c.OrganizationId==group.Id && c.Cost>0 &&
            c.Outcome is { Result:ChoreographyResult.Complete } performance &&
            performance.ResolvedOn>rejected.Submitted && performance.ResolvedOn<=today &&
            performance.OrganizerParticipants.Contains(chair) && performance.OrganizerParticipants.Any(opposed.Contains))
            .OrderByDescending(c=>c.Outcome!.ResolvedOn))
        {
            var paid = _world.MatchdayPlans.Find(p=>p.OrganizationId==group.Id && p.FixtureId==art.FixtureId &&
                p.Cost>0 && p.Outcome is {} turnout && turnout.LeftBehind.Count==0 && turnout.Attendees.Contains(chair) &&
                turnout.ResolvedOn==art.Outcome!.ResolvedOn && art.Outcome.OrganizerParticipants.All(turnout.Attendees.Contains));
            if (paid!=null) return result with { Display=art.Outcome!.HistoryId, Party=paid.Outcome!.HistoryId };
        }
        return result;
    }

    public CharterMotion? CharterProposal(OrganizationId id, GovernanceKind target)
    {
        if (!IsPlayerControlled(id) || !Enum.IsDefined(target) || OpenLeadershipDecision(id)!=null) return null;
        var group = GetOrganization(id);
        if (group.Governance==target || group.LeaderId is not {} chair || !IsEligibleLeader(group,chair)) return null;
        var day = _world.CurrentDate;
        var last = _world.CharterMotions.LastOrDefault(m=>m.Owner==id);
        if (last!=null && (last.Pending() || !last.Approved() && day.DayNumber-last.Submitted.DayNumber<CharterMotion.Notice))
            return null;

        var context = Politics(group);
        var roll = group.Governance==GovernanceKind.SingleLeader ? new[]{chair} :
            Electorate(context).Select(e=>e.Id).ToArray();
        if (roll.Length==0 || !roll.Contains(chair)) return null;
        var newCouncil = target==GovernanceKind.CollectiveCouncil
            ? Electorate(context with { Organization=group with { Governance=target } }).Select(e=>e.Id).ToHashSet() : [];
        var shared = EventTeam.Credits(_world,id,day).Where(c=>day.DayNumber-c.Day.DayNumber<365)
            .GroupBy(c=>c.Report).Where(g=>g.Any(c=>c.Job.Worker==chair)).SelectMany(g=>g.Select(c=>c.Job.Worker)).ToHashSet();
        var review=CharterReply.Returns(last,id,chair,target,day) ? ReconsiderCharter(group,last!) : null;
        var crew=review is { Display:{} shown } && review.Covered()
            ? _world.Choreographies.First(c=>c.Outcome?.HistoryId==shown).Outcome!.OrganizerParticipants
                .Intersect(last!.Seats.Where(s=>!s.Consents()).Select(s=>new CharacterId(s.Member))).ToHashSet()
            : [];
        CharterVoice Position(CharacterId person)
        {
            if (person==chair) return CharterVoice.Sponsor;
            if (target==GovernanceKind.Democratic) return CharterVoice.WiderRoll;
            if (newCouncil.Contains(person)) return CharterVoice.KeepsSeat;
            var tie = TieOf(person,chair);
            if (tie is { Known:true, Trust:<0 }) return CharterVoice.Objects;
            if (tie is { Known:true, Trust:>=GovernancePolicy.RecommendationTrust }) return CharterVoice.Trust;
            if (shared.Contains(person)) return CharterVoice.Service;
            if (crew.Contains(person)) return CharterVoice.Stand;
            // Delegating to a single office calls for a stronger mandate
            // than delegating to a council of several people.
            return group.LeadershipConfidence >= (target==GovernanceKind.SingleLeader ? 90 : 75)
                ? CharterVoice.Confidence : CharterVoice.ProtectsSeat;
        }
        var seats = roll.Select(c=>new CharterSeat(c.Value,Position(c))).ToArray();
        var founding = _world.History.FirstOrDefault(e=>e.Type=="CampaignStarted")?.Date==day;
        var immediate = (founding || context.Voting.Count<=2) && seats.All(s=>s.Consents());
        var draft = new CharterMotion(id,chair,group.Governance,target,day,_world.CharterMotions.Count+1,seats,immediate);
        if (review!=null && !draft.Approved())
            review=review with { Unanswered=CharterReply.Repeated(last!,seats).Count() };
        return draft with { Reply=review };
    }

    public CharterMotion SubmitCharter(CharterMotion proposal)
    {
        if (CharterProposal(proposal.Owner,proposal.To) is not {} draft ||
            draft!= (proposal with { Seats=draft.Seats }) || !draft.Seats.SequenceEqual(proposal.Seats))
            throw new InvalidOperationException("The board or proposal has changed.");
        _world.History.Add(draft.Paper());
        if (draft.Reply is { Unanswered:>=2 } review)
        {
            var prior = _world.CharterMotions.Last(m=>m.Owner==draft.Owner);
            foreach (var voter in CharterReply.Repeated(prior,draft.Seats))
                ShiftPersonalTie(new(voter.Member),draft.Chair,GovernancePolicy.DissentTrustShift,0,knownIfNew:true);
            SetLeadershipConfidence(draft.Owner,review.After());
        }
        _world.CharterMotions.Add(draft);
        if (draft.Immediate) SettleCharter(draft.Number-1);
        return _world.CharterMotions[draft.Number-1];
    }

    private void AdvanceCharters(DateOnly day)
    {
        for (var index=_world.CharterMotions.Count-1;index>=0;index--)
        {
            var motion = _world.CharterMotions[index];
            if (day.DayNumber-motion.Submitted.DayNumber>CharterMotion.Notice) break;
            if (motion.Pending() && motion.Due()==day) SettleCharter(index);
        }
    }

    private void SettleCharter(int index)
    {
        var item = _world.CharterMotions[index];
        var group = GetOrganization(item.Owner);
        var roll = VotingMembers(group).ToHashSet();
        var result = _world.IsDissolved(item.Owner) ? CharterEnd.Closed :
            group.LeaderId!=item.Chair ? CharterEnd.NewChair :
            OpenLeadershipDecision(item.Owner)!=null ? CharterEnd.Review :
            item.Seats.Count(s=>s.Consents() && roll.Contains(new(s.Member)))<item.Required() ? CharterEnd.LostQuorum :
            CharterEnd.Applied;
        var record = item.Paper().Id.Value;
        var entry = result==CharterEnd.Applied ? InstallCharter(group,item.To,[item.Owner.Value,record])
            : AddRestrictedHistory(CharterMotion.Lapsed,$"The proposed change to {item.To} lapsed ({result}).",
                [item.Owner],item.Owner.Value,record);
        _world.CharterMotions[index] = item with { Closed=new(entry.Id,result) };
    }

    private HistoricalEvent InstallCharter(Organization organization, GovernanceKind governance, Guid[] sources)
    {
        _world.Organizations[organization.Id] = organization with { Governance = governance };
        return RecordOrganizationEvent(organization, CharterMotion.Applied,
            $"{organization.Name} adopted {governance} governance.", sources);
    }
}
