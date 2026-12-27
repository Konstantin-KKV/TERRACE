using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateVacancyBallots(WorldState world)
    {
        // A traditional review has at most an incumbent and a challenger.
        // A retirement is an empty-office decision with a separate source.
        var sealedVotes=world.History.Where(h=>h.Type==VacancyBallot.Evidence).ToList();
        var openings=world.History.Where(h=>h.Type=="LeadershipDecisionOpened").ToLookup(h=>h.Id);
        foreach(var decision in world.LeadershipDecisions)
        {
            if(decision.IncumbentAtOpening!=null || decision.ChallengerId!=null) continue;
            foreach(var opening in openings[decision.OpenedHistoryId].Where(h=>h.RelatedEntityIds.Count>2))
            {
                var group=decision.OrganizationId;
                var day=decision.OpenedOn;
                var ids=opening.RelatedEntityIds.ToArray();
                if(ids.Length!=3 || ids[0]!=decision.Id.Value || ids[1]!=group.Value || opening.Date!=day ||
                   day>world.CurrentDate || opening.RestrictedTo is not {Count:1} || !opening.RestrictedTo.Contains(group) ||
                   decision.Cause!=LeadershipDecisionCause.CalledByOrganization ||
                   decision.Outcome is not {Kind:LeadershipOutcomeKind.Succession,Approach:LeadershipApproach.Vote,
                       SuccessionHistoryId:{ } appointment} result || result.ConcludedOn!=day ||
                   sealedVotes.Where(h=>h.RelatedEntityIds.ElementAtOrDefault(1)==decision.Id.Value).ToArray() is not [var row])
                    throw new InvalidDataException("A contested succession lost its opening or vote.");

                var vote=VacancyBallot.Read(row,decision);
                var former=vote.Predecessor;
                var previous=new EventId(ids[2]);
                if(!world.Characters.TryGetValue(former,out var senior) || senior.SteppedBackOn!=day ||
                   !world.History.Any(h=>h.Type=="NpcLeaderSteppedBack" && h.Id==previous && h.Date==day &&
                       h.RelatedEntityIds.SequenceEqual([former.Value,group.Value]) &&
                       h.RestrictedTo is {Count:1} && h.RestrictedTo.Contains(group)) ||
                   !world.History.Any(h=>h.Id==appointment && h.Type=="LeadershipSuccession" && h.Date==day &&
                       h.RelatedEntityIds.Contains(result.LeaderId.Value) && h.RelatedEntityIds.Contains(group.Value)) ||
                   !world.History.Any(h=>h.Id==result.HistoryId && h.Type=="LeadershipDecisionConcluded" &&
                       h.Date==day && h.RelatedEntityIds.Contains(decision.Id.Value) && h.RelatedEntityIds.Contains(appointment.Value)))
                    throw new InvalidDataException("A retirement needs its own predecessor, appointment and decision.");

                var names=vote.Candidates;
                if(names.Distinct().Count()!=names.Length || names.Contains(former) || !names.Contains(result.LeaderId) ||
                   names.Any(id=>!world.Characters.TryGetValue(id,out var p) || p.Age(day)<18 || p.Age(day)>=StandHandover.MentorAge ||
                       p.SteppedBackOn<=day) || result.Ballots.Count==0 ||
                   result.Ballots.Select(b=>b.VoterId).Distinct().Count()!=result.Ballots.Count ||
                   result.Ballots.Any(b=>b.Weight<=0 || b.ChoiceId is not { } choice || !names.Contains(choice)))
                    throw new InvalidDataException("Invalid retirement ballot.");
                var expected=vote.Seal(previous);
                if(row.Id!=expected.Id || row.Date!=day || row.Provenance!=expected.Provenance ||
                   row.Description!=expected.Description || !row.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds) ||
                   row.RestrictedTo is not {Count:1} || !row.RestrictedTo.Contains(group))
                    throw new InvalidDataException("Changed private retirement evidence.");
                sealedVotes.Remove(row);
            }
        }
        if(sealedVotes.Count!=0) throw new InvalidDataException("Unattached retirement vote.");
    }
}
