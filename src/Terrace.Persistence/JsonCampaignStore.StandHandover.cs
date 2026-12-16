using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // Reconstruct from the actual paid work and the public arrival. Today's roster,
    // a later rejection or a later employment decision cannot rewrite that work.
    private static void ValidateHandover(int version, WorldState world)
    {
        var items = world.TriggeredEvents.Where(e => StandHandover.Applies(e.DefinitionId)).ToList();
        var records = world.History.Where(h => h.Type is StandHandover.Invitation or StandHandover.Followup
            or StandHandover.Taught or StandHandover.Proposed or StandHandover.Lapsed).ToList();
        foreach (var d in world.EventDefinitions.Values.Where(d => d.Trigger == EventTriggerKind.StandHandover || StandHandover.Applies(d.Id)))
            if (!StandHandover.Matches(d) || !items.Any(e => e.DefinitionId == d.Id))
                throw new InvalidDataException("A handover definition has invalid or unissued terms.");
        if (items.Count == 0 && (records.Count != 0 || version == HandoverFormatVersion)
            || items.Count != 0 && version < HandoverFormatVersion)
            throw new InvalidDataException("A handover needs its complete campaign format.");
        if (items.Count == 0) return;

        var index = IndexFor(world);
        var lessons = new Dictionary<OrganizationId,TriggeredEvent>();
        var reviews = new HashSet<OrganizationId>();
        var learned = new HashSet<(CharacterId,CharacterSkill)>();
        foreach (var item in items)
        {
            var owner = item.OrganizationId;
            var day = item.TriggeredOn;
            var id = item.Id.Value;
            bool Private(HistoricalEvent h) => h.RestrictedTo is { Count: 1 } && h.RestrictedTo.Contains(owner)
                && h.Id.Value != Guid.Empty && h.Provenance == DataProvenance.Simulated && index.History[h.Id].Count == 1;
            var opening = item.DefinitionId == StandHandover.Lesson;
            var source = records.Find(h => h.Id == item.TriggeringHistoryId);
            if (source == null || !Private(source) || source.Date != day || day > world.CurrentDate
                || day.Year > 9998 || opening && day.AddDays(StandHandover.Window - 1).Year > 9997
                || source.Type != (opening ? StandHandover.Invitation : StandHandover.Followup)
                || id == Guid.Empty || world.TriggeredEvents.Count(e => e.Id == item.Id) != 1
                || !world.EventDefinitions.TryGetValue(item.DefinitionId,out var definition)
                || !world.Organizations.TryGetValue(owner,out var group) || item.CounterpartOrganizationId != null
                || item.EligibleCharacters is not [var mentor,var guest] || mentor == guest
                || !world.Characters.TryGetValue(mentor,out var teacher) || !world.Characters.TryGetValue(guest,out var student)
                || teacher.ClubAffinity != group.ClubId || student.ClubAffinity != group.ClubId
                || teacher.Age(day) < StandHandover.MentorAge || teacher.SteppedBackOn < day || student.SteppedBackOn < day
                || source.RelatedEntityIds.ToArray() is not [var organization,var origin,var activity,var evidence,var adult,var young]
                || organization != owner.Value || adult != mentor.Value || young != guest.Value)
                throw new InvalidDataException("Invalid mentor, learner or handover invitation.");
            records.Remove(source);
            var work = StandHandover.Work(world,owner).ToList();
            StandHandover.Receipt Check(Guid proof)
            {
                if (work.Where(r => r.Proof.Value == proof).ToArray() is not [var r] || !r.Participants.Contains(mentor)
                    || !teacher.Skills.Contains(r.Skill) || index.History[r.Proof] is not [var h] || h.Date != r.On
                    || r.Skill == CharacterSkill.CulturalWork && (world.MatchdayPlans.Find(p => p.Outcome?.HistoryId == r.Proof)
                        is not { } plan || !PaidVisit(index,plan,owner,proof)))
                    throw new InvalidDataException("Handover work needs a paid activity and its participant.");
                return r;
            }
            var current = Check(activity);
            var skill = current.Skill;
            if (current.On != day) throw new InvalidDataException("The council must meet after actual work.");
            if (opening)
            {
                var old = Check(origin);
                if (!lessons.TryAdd(owner,item) || old.Skill != skill || old.On >= student.BirthDate
                    || old.On != work.Where(r => r.Skill == skill && r.Participants.Contains(mentor)).Min(r => r.On)
                    || student.Age(day) is < 18 or > 21 || student.Provenance != DataProvenance.Simulated
                    || index.History[new(evidence)] is not [{ Type: PersonalCareer.PublicArrival, RestrictedTo: null,
                        Provenance: DataProvenance.Simulated } arrival] || arrival.Date > day || student.Age(arrival.Date) < 18
                    || !evidence.ToString("D").StartsWith("31100000-0000-0000-",StringComparison.Ordinal)
                    || "31000000" + evidence.ToString("D")[8..] != young.ToString("D")
                    || arrival.RelatedEntityIds.ToArray() is not [var person,var club,var season] || person != young || club != group.ClubId.Value
                    || !world.Seasons.Any(s => s.Id.Value == season && s.Participants.Contains(group.ClubId)))
                    throw new InvalidDataException("Missing the guest's arrival or the mentor's earlier work.");
            }
            else if (!reviews.Add(owner) || !lessons.TryGetValue(owner,out var first) || first.Id.Value != evidence
                || first.TriggeringHistoryId.Value != origin || first.SelectedChoiceId != StandHandover.Teach
                || first.ResolvedOn?.Year != day.Year - 1 || !first.EligibleCharacters.SequenceEqual(item.EligibleCharacters)
                || StandHandover.Activity(world,first).Skill != skill)
                throw new InvalidDataException("An apprentice needs a prior lesson and follow-up agreement.");

            Guid[] links = [id,owner.Value,source.Id.Value];
            var votes = world.History.Where(h => h.Type is "EventTriggered" or "EventResolved" or "EventSuperseded"
                && h.RelatedEntityIds.FirstOrDefault() == id).ToArray();
            var option = definition.Choices.FirstOrDefault(c => c.Id == item.SelectedChoiceId);
            var age = (item.ResolvedOn ?? world.CurrentDate).DayNumber - day.DayNumber;
            if (votes.Length != (item.ResolvedOn == null ? 1 : 2) || votes[0].Type != "EventTriggered" || votes[0].Date != day
                || votes.Any(h => !Private(h) || !h.RelatedEntityIds.SequenceEqual(links))
                || age < 0 || item.ResolvedOn > world.CurrentDate || (item.ResolvedOn == null
                    ? item.SelectedChoiceId != null || age >= StandHandover.Window
                    : votes[1].Date != item.ResolvedOn || (item.SelectedChoiceId == null
                        ? age != StandHandover.Window || votes[1].Type != "EventSuperseded"
                            || votes[1].Description != $"{definition.Title}: The invitation expired."
                        : option == null || age >= StandHandover.Window || votes[1].Type != "EventResolved"
                            || votes[1].Description != $"{definition.Title}: {option.Label}.")))
                throw new InvalidDataException("Invalid or expired handover vote.");
            if (item.SelectedChoiceId is null or StandHandover.Decline or StandHandover.Release) continue;
            var result = records.Find(h => h.Type == (opening ? StandHandover.Taught : StandHandover.Proposed)
                && h.RelatedEntityIds.FirstOrDefault() == id);
            if (result == null || !Private(result) || result.Date != item.ResolvedOn
                || teacher.SteppedBackOn < result.Date || student.SteppedBackOn < result.Date
                || !student.Skills.Contains(skill)
                || !world.Relationships.Any(r => r.From == mentor && r.To == guest)
                || !world.Relationships.Any(r => r.From == guest && r.To == mentor)
                || result.RelatedEntityIds.Count != (opening ? 5 : 6)
                || !result.RelatedEntityIds.Take(5).SequenceEqual([..links,adult,young])
                || opening && !learned.Add((guest,skill)))
                throw new InvalidDataException("Invalid or missing apprentice outcome.");
            records.Remove(result);
            if (opening) continue;
            if (world.MembershipCandidacies.Where(c => c.Id.Value == result.RelatedEntityIds.ToArray()[5]).ToArray()
                    is not [var bid] || bid.OrganizationId != owner || bid.CharacterId != guest || bid.NominatedByNpc
                || bid.NominatedOn != result.Date || index.History[bid.NominationHistoryId] is not [{ Type: "CandidateNominated" } nomination]
                || nomination.Date != bid.NominatedOn || !nomination.RelatedEntityIds.SequenceEqual([young,owner.Value]))
                throw new InvalidDataException("The apprentice nomination needs an actual application.");
            if (bid.Status != CandidacyStatus.Admitted) continue;
            if (bid.ResolutionHistoryId is not { } admission || index.History[admission] is not [{ Type: "CandidateAdmitted" } admitted]
                || admitted.Date != bid.ResolvedOn || admitted.Date < bid.NominatedOn || admitted.Date > world.CurrentDate
                || !admitted.RelatedEntityIds.Take(3).SequenceEqual([bid.Id.Value,owner.Value,young])
                || bid.AdmittedBy == AdmissionRoute.Recommendation && (bid.Recommendation is not { } signed
                    || index.History[signed.HistoryId] is not [{ Type: "RecommendationRecorded" } vow]
                    || vow.Date != signed.RecordedOn || vow.Date < bid.NominatedOn || vow.Date > admitted.Date
                    || !vow.RelatedEntityIds.SequenceEqual([bid.Id.Value,owner.Value,young,signed.RecommenderId.Value]))
                || bid.AdmittedBy == AdmissionRoute.Waiver && bid.Waiver == null)
                throw new InvalidDataException("An apprentice needs a separate admission decision.");
            if (bid.AdmittedBy == AdmissionRoute.TrialMatchday)
            {
                if (admitted.RelatedEntityIds.ToArray() is not [_,_,_,var game]
                    || world.MatchdayPlans.Find(p => p.OrganizationId == owner && p.FixtureId.Value == game)
                        is not { Venue: MatchdayVenue.Home, Outcome: { Attendance: > 0 } visit } plan
                    || visit.ResolvedOn <= bid.NominatedOn || visit.ResolvedOn > admitted.Date
                    || !PaidVisit(index,plan,owner,visit.HistoryId.Value)
                    || world.History.Any(h => h.Type == "CandidateAdmitted" && h.Id != admitted.Id
                        && h.RelatedEntityIds.ToArray() is [_,var org,_,var fixture] && org == owner.Value && fixture == game))
                    throw new InvalidDataException("An apprentice trial needs a distinct attended home booking.");
            }
        }

        foreach (var (owner,first) in lessons)
        {
            if (first.SelectedChoiceId != StandHandover.Teach || reviews.Contains(owner)
                || first.ResolvedOn!.Value.Year + 2 > world.CurrentDate.Year) continue;
            var end = new DateOnly(first.ResolvedOn.Value.Year + 2,1,1);
            if (records.RemoveAll(h => h.Type == StandHandover.Lapsed && h.Date == end && h.RestrictedTo is { Count: 1 }
                && h.RestrictedTo.Contains(owner) && index.History[h.Id].Count == 1 && h.Provenance == DataProvenance.Simulated
                && h.RelatedEntityIds.SequenceEqual([first.Id.Value,owner.Value,first.TriggeringHistoryId.Value])) != 1)
                throw new InvalidDataException("Missing the end of the apprentice follow-up.");
        }
        if (records.Count != 0) throw new InvalidDataException("Orphaned apprentice evidence.");
    }
}
