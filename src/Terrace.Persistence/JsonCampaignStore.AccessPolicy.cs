using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static bool IncludesGateReview(WorldState world) => world.ClubTransitions.Any(
        t=>t.AccessReviews?.Any(h=>h?.Decision?.Indicators?.Gate!=null)==true);

    private static bool HasStandTestimony(WorldState world) => world.ClubTransitions.Any(t =>
        t.AccessReviews?.Any(h => h?.Submissions?.Any(s => s?.Testimony!=null)==true)==true);

    private static void ValidateAccessPolicy(WorldState world, int version)
    {
        var delegated=HasStandTestimony(world);
        if (delegated && version<TestimonyVersion || !delegated && version==TestimonyVersion)
            throw new InvalidDataException("A cooperative submission is inconsistent with the campaign version.");
        var gates=IncludesGateReview(world);
        if(gates && version<GateReviewVersion || !gates && version==GateReviewVersion)
            throw new InvalidDataException("Gate review does not match the save version.");
        var any = world.ClubTransitions.Any(p => p.AccessReviews != null);
        if (version < AccessPolicyFormatVersion && any || version == AccessPolicyFormatVersion && !any)
            throw new InvalidDataException("Stadium consultations do not match the campaign format.");
        var records = new HashSet<EventId>();
        void Link(EventId id, string kind, DateOnly on, params Guid[] links)
        {
            if (id.Value == Guid.Empty || !records.Add(id) || !IndexFor(world).History[id].Any(h =>
                    h.Type == kind && h.Date == on && h.Provenance == DataProvenance.Simulated && h.RestrictedTo is null
                    && h.RelatedEntityIds.SequenceEqual(links)))
                throw new InvalidDataException("A stadium policy record has a duplicate, missing or unrelated history entry.");
        }
        foreach (var policy in world.ClubTransitions)
        {
            if (policy.AccessReviews is not { } reviews) continue;
            if (reviews.Count == 0 || reviews.Any(h => h is null || h.Submissions is null || !Enum.IsDefined(h.Climate)
                    || h.OpenedOn < policy.AnnouncedOn || !AccessInquiry.CanOpen(h.OpenedOn) || h.OpenedOn > world.CurrentDate
                    || (h.DecisionOn <= world.CurrentDate) != (h.Decision != null)
                    || h.Decision is { } d && (d.AdoptedOn != h.DecisionOn || d.EffectiveOn != d.AdoptedOn.AddDays(AccessInquiry.TransitionDays)
                        || d.Implemented.HasValue != (d.EffectiveOn <= world.CurrentDate))))
                throw new InvalidDataException("A stadium consultation is incomplete or has invalid dates.");
        }
        foreach (var policy in world.ClubTransitions)
        {
            if (policy.AccessReviews is not { } reviews) continue;
            for (var i = 0; i < reviews.Count; i++)
            {
                var hearing = reviews[i];
                if (hearing.Climate != reviews[0].Climate || i > 0 && reviews[i-1].Decision?.RevisitOn != hearing.OpenedOn
                    || i == reviews.Count - 1 && hearing.Decision?.RevisitOn <= world.CurrentDate)
                    throw new InvalidDataException("A stadium review is missing or out of sequence.");
                Link(hearing.Record, AccessInquiry.Opened, hearing.OpenedOn, world.ConsultationSources(policy,hearing.OpenedOn));
                var speakers = new HashSet<OrganizationId>();
                foreach (var submission in hearing.Submissions)
                {
                    if (submission == null || !speakers.Add(submission.Organization) || submission.On < hearing.OpenedOn
                        || submission.On >= hearing.DecisionOn || submission.On > world.CurrentDate
                        || !world.Organizations.TryGetValue(submission.Organization, out var speaker)
                        || world.CountryOf(speaker.ClubId)?.Id != policy.CountryId
                        || world.MatchdayPlans.FirstOrDefault(p => p.Id == submission.Plan) is not { Outcome: not null } plan
                        || plan.OrganizationId != submission.Organization ||
                        (submission.Testimony is {} proof
                            ? world.CouncilEvidence(policy,hearing,plan,submission.On)!=proof
                            : !world.CanSubmitAccessEvidence(policy,plan,submission.On)))
                        throw new InvalidDataException("A stadium submission lacks a corresponding shortfall or authorized protest.");
                    Link(submission.Record,AccessInquiry.Submission,submission.On,
                        AccessSubmission.Sources(policy,hearing,plan,submission.Testimony));
                }
                if (hearing.Decision is not { } ruling) continue;
                if (world.DecideAccess(policy, hearing, ruling.Record) != (ruling with { Implemented = null }))
                    throw new InvalidDataException("A stadium ruling is inconsistent with the dated record and seed.");
                Link(ruling.Record, AccessInquiry.Adopted, ruling.AdoptedOn, ruling.Sources(policy,hearing));
                if (ruling.Implemented is { } applied)
                    Link(applied, AccessInquiry.Applied, ruling.EffectiveOn, policy.Id.Value, policy.CountryId.Value, ruling.Record.Value);
            }
            foreach (var vote in policy.Boycotts.Where(b => b.Result != null))
            {
                var game = world.Fixtures.Single(f => f.Id == vote.FixtureId);
                var authority = WorldState.AdoptedAccessOn(policy, game.Date);
                if (vote.Result!.AccessSimplified && authority != null ||
                    (vote.Result.ClubStandingChange == 0) != (authority != null && world.StadiumIdentificationOn(game) == null))
                    throw new InvalidDataException("A local vote conflicts with the effective association ruling.");
            }
        }
        if (world.History.Any(h => h.Type is AccessInquiry.Opened or AccessInquiry.Adopted or AccessInquiry.Submission or AccessInquiry.Applied
                && !records.Contains(h.Id)))
            throw new InvalidDataException("An orphaned stadium policy record was found.");
    }
}
