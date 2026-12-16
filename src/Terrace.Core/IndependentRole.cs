using System.Security.Cryptography;

namespace Terrace.Core;

/// <summary>A late apprentice can use a successful admission to take on a different job.
/// Rebuild all progress from paid group outcomes. No change to roster allocation or receipts.</summary>
public sealed record IndependentRole(OrganizationId Group, CharacterId Learner, CharacterId Mentor,
    CharacterSkill Lesson, CharacterSkill Interest, DateOnly Started, EventId Admission, EventId Source)
{
    public const string Chosen = "ApprenticeInterest", Earned = "ApprenticePractice";
    public static bool IsRecord(string type) => type is Chosen or Earned;
    public MatchdayVenue Venue => Interest==CharacterSkill.Logistics ? MatchdayVenue.Away : MatchdayVenue.Home;
    public DateOnly End => DateOnly.FromDayNumber(Math.Min(DateOnly.MaxValue.DayNumber, Started.DayNumber+365));

    public static IndependentRole? From(WorldState world, MembershipCandidacy bid)
    {
        if (bid.Status != CandidacyStatus.Admitted || bid.ResolvedOn is not { } day ||
            bid.ResolutionHistoryId is not { } admitted || !world.EventDefinitions.ContainsKey(StandHandover.Review)) return null;
        var source = world.History.FirstOrDefault(h=>h.Type==StandHandover.Proposed &&
            h.RelatedEntityIds.LastOrDefault()==bid.Id.Value);
        if (source == null) return null;
        var review = world.TriggeredEvents.FirstOrDefault(e=>e.Id.Value==source.RelatedEntityIds.First() &&
            e.OrganizationId==bid.OrganizationId && e.DefinitionId==StandHandover.Review &&
            e.SelectedChoiceId==StandHandover.Bid && e.EligibleCharacters[1]==bid.CharacterId);
        if (review==null) return null;
        var skill = StandHandover.Activity(world,review).Skill;
        // A guest from a culture night wants to make their own home display.
        // Someone who learned display work wants to get the group to another ground.
        var role = skill==CharacterSkill.CommunityWork ? CharacterSkill.CulturalWork : CharacterSkill.Logistics;
        return new(bid.OrganizationId,bid.CharacterId,review.EligibleCharacters[0],skill,role,day,admitted,source.Id);
    }

    public MatchdayPlan[] Practice(WorldState world) => world.MatchdayPlans
        .Where(p=>p.OrganizationId==Group && p.Venue==Venue && p.Cancellation==null && p.Cost>0 &&
            p.Outcome is { } outcome && outcome.ResolvedOn>Started && outcome.ResolvedOn<=End &&
            outcome.Attendees.Contains(Learner) &&
            world.Fixtures.Any(f=>f.Id==p.FixtureId && f.Kind==FootballFixtureKind.Club && f.Result!=null))
        .OrderBy(p=>p.Outcome!.ResolvedOn).ThenBy(p=>p.Id.Value).DistinctBy(p=>p.Outcome!.ResolvedOn).Take(2).ToArray();

    public HistoricalEvent Receipt(MatchdayPlan[]? work=null)
    {
        var ids = new List<Guid>{ Group.Value,Learner.Value,Mentor.Value,Admission.Value,Source.Value };
        if (work!=null) ids.AddRange(work.Select(p=>p.Outcome!.HistoryId.Value));
        var on = work==null ? Started : work[1].Outcome!.ResolvedOn;
        var kind = work==null ? Chosen : Earned;
        var bytes = SHA256.HashData([..Admission.Value.ToByteArray(),0x90,(byte)Interest,(byte)(work==null ? 0 : 1)]);
        return new(new EventId(new Guid(bytes.AsSpan(0,16))),on,kind,Interest.ToString(),ids)
            { RestrictedTo=[Group], Provenance=DataProvenance.Simulated };
    }

    public static IndependentRole? Find(WorldState world,OrganizationId owner,CharacterId learner)
    {
        if (!world.EventDefinitions.ContainsKey(StandHandover.Review)) return null;
        foreach (var bid in world.MembershipCandidacies.Where(b=>b.OrganizationId==owner && b.CharacterId==learner))
            if (From(world,bid) is { } role && world.History.Any(h=>h.Type==Chosen && h.Id==role.Receipt().Id))
                return role;
        return null;
    }
}
