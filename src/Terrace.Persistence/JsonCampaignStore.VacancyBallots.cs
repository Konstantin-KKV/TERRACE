using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void CheckLetters(WorldState world,LeadershipDecision decision,ElectionSheet sheet,DateOnly day)
    {
        if (sheet.Letters is not {} letters) return;
        if (letters.Length is <1 or >2 || letters.Any(l=>l==null) ||
            letters.Select(l=>l.Side).Distinct().Count()!=letters.Length ||
            letters.Select(l=>l.Question).Distinct().Count()!=1 ||
            world.PolicyDisputes.FirstOrDefault(q=>q.Id==letters[0].Question && q.OrganizationId==decision.OrganizationId &&
                q.RaisedOn<=day && !(q.SettledOn<day)) is not {} question)
            throw new InvalidDataException("A signed platform has lost its policy question.");
        var dates=ElectionLetter.Work(world,decision.OrganizationId,day).ToDictionary(j=>j.Report);
        foreach (var l in letters)
        {
            bool Announced(CharacterId member)=>question.DeclaredStances.Any(s=>s.CharacterId==member &&
                s.DeclaredOn<=day && s.Position==l.Side);
            if (l.Side is not (PolicyPosition.For or PolicyPosition.Against) || l.Standing<ElectionLetter.MinimumStanding ||
                !sheet.Candidates.Contains(l.Nominee.Value) || sheet.Candidates.Contains(l.Speaker.Value) ||
                !Announced(l.Speaker) || !Announced(l.Nominee) ||
                !dates.TryGetValue(l.First,out var a) || !dates.TryGetValue(l.Last,out var b) ||
                b.Day.DayNumber-a.Day.DayNumber<ElectionLetter.Gap ||
                !a.Crew.Contains(l.Speaker) || !a.Crew.Contains(l.Nominee) ||
                !b.Crew.Contains(l.Speaker) || !b.Crew.Contains(l.Nominee))
                throw new InvalidDataException("A platform requires two earlier shared shifts and two declared positions.");
        }
    }

    private static void ValidateElectionSheets(WorldState world,int version)
    {
        if (world.LeadershipDecisions.Any(d=>d.Outcome?.Election?.Letters!=null)
            ? version<ElectionLettersVersion : version==ElectionLettersVersion)
            throw new InvalidDataException("A signed platform requires the original vote.");
        var papers = world.History.Where(h=>h.Type is "LeadershipDecisionConcluded" or "LeadershipRetained" &&
            h.RelatedEntityIds.Contains(ElectionSheet.Marker)).ToLookup(h=>h.Id);
        var used = new HashSet<EventId>();
        foreach (var decision in world.LeadershipDecisions)
        {
            if (decision.Outcome is not { Election:{} sheet } vote) continue;
            CheckLetters(world,decision,sheet,vote.ConcludedOn);
            var roll = vote.Ballots;
            if (vote.Approach!=LeadershipApproach.Vote || vote.ConcludedOn<decision.OpenedOn ||
                vote.ConcludedOn>world.CurrentDate || roll.Count==0 ||
                sheet.Candidates is not {Length:>=2} || sheet.Authority==null || sheet.Authority.Length!=roll.Count ||
                sheet.Candidates.Distinct().Count()!=sheet.Candidates.Length ||
                sheet.Candidates.Any(c=>!world.Characters.ContainsKey(new(c))) ||
                sheet.InOffice is {} prior && !world.Characters.ContainsKey(new(prior)) ||
                (sheet.InOffice==vote.LeaderId.Value)!=(vote.Kind==LeadershipOutcomeKind.Retained) ||
                roll.Select(b=>b.VoterId).Distinct().Count()!=roll.Count ||
                sheet.Authority.Any(v=>v<1 || v>int.MaxValue/roll.Count) ||
                roll.Where((b,i)=>b.ChoiceId is not {} choice || !sheet.Candidates.Contains(choice.Value) ||
                    b.Weight!=(vote.Governance==GovernanceKind.SingleLeader ? sheet.Authority[i] : 1)).Any() ||
                sheet.Rank(roll)[0].Candidate!=vote.LeaderId)
                throw new InvalidDataException("Election roster, voting rules or winner do not match.");
            var refs = new List<Guid> {decision.Id.Value,decision.OrganizationId.Value,vote.LeaderId.Value,decision.OpenedHistoryId.Value};
            if (vote.SuccessionHistoryId is {} appointment) refs.Add(appointment.Value);
            refs.Add(ElectionSheet.Marker);
            refs.Add(sheet.Receipt(decision,vote.ConcludedOn,vote.Governance,roll));
            if (papers[vote.HistoryId].ToArray() is not [var report] || !used.Add(report.Id) ||
                report.Date!=vote.ConcludedOn || report.Type!=(vote.SuccessionHistoryId!=null ? "LeadershipDecisionConcluded" : "LeadershipRetained") ||
                report.RestrictedTo is not {Count:1} || !report.RestrictedTo.Contains(decision.OrganizationId) ||
                !report.RelatedEntityIds.SequenceEqual(refs))
                throw new InvalidDataException("A vote needs its original private count sheet.");
        }
        if (used.Count!=papers.Count) throw new InvalidDataException("A recorded election has lost its count.");
    }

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
