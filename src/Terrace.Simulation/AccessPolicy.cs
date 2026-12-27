using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    private AccessInquiry OpenAccessInquiry(ClubTransition policy, DateOnly opened, AccessClimate climate)
    {
        var record = AddHistory(opened, AccessInquiry.Opened,
            $"Fictional association · public comments invited on stadium access until {opened.AddDays(AccessInquiry.CommentDays):yyyy-MM-dd}.",
            _world.ConsultationSources(policy,opened));
        return new AccessInquiry(opened, record.Id, climate);
    }

    /// <summary>A group may submit a specific paid shortfall once. Individual names remain private.</summary>
    public sealed record ConsultationEstimate(AccessReview.Options Current,AccessReview.Options WithReport);

    public ConsultationEstimate? PreviewAccessReport(OrganizationId id)
    {
        if(AccessEvidence(id)==null || DomesticInstitutionOf(id) is not {} policy) return null;
        var hearing=policy.AccessReviews![^1];
        var facts=_world.AccessFacts(policy,hearing);
        var prior=_world.AccessOn(policy,hearing.DecisionOn);
        var mandate=_world.CivicOn(policy.CountryId,hearing.OpenedOn);
        AccessReview.Options Weight(AccessIndicators indicators)=>AccessReview.Weigh(_world.RandomSeed,policy.CountryId,
            policy.TransferOn,prior,hearing,indicators,mandate);
        return new(Weight(facts),Weight(facts with {Submissions=facts.Submissions+1}));
    }

    public MatchdayPlan? AccessEvidence(OrganizationId id)
    {
        if (!IsPlayerControlled(id) || DomesticInstitutionOf(id) is not { } policy
            || policy.AccessReviews?.LastOrDefault() is not { Decision: null } inquiry
            || inquiry.Submissions.Any(s => s.Organization == id)) return null;
        return EligibleAccessReport(policy, id, _world.CurrentDate);
    }

    private MatchdayPlan? EligibleAccessReport(ClubTransition policy, OrganizationId id, DateOnly on) =>
        _world.MatchdayPlans.Where(p => p.OrganizationId == id && (_world.CanSubmitAccessEvidence(policy,p,on) ||
                _world.CouncilEvidence(policy,policy.AccessReviews![^1],p,on)!=null))
            .OrderByDescending(p => p.Outcome!.ResolvedOn).ThenBy(p => p.Id.Value).FirstOrDefault();

    public AccessSubmission SubmitAccessEvidence(OrganizationId id, MatchdayPlanId planId)
    {
        if (AccessEvidence(id) is not { } plan || plan.Id != planId)
            throw new InvalidOperationException("No eligible paid attendance report for this consultation.");
        var policy = DomesticInstitutionOf(id)!;
        return FileAccessReport(policy, policy.AccessReviews![^1], plan);
    }

    private AccessSubmission FileAccessReport(ClubTransition policy, AccessInquiry inquiry, MatchdayPlan plan)
    {
        var proof=_world.CouncilEvidence(policy,inquiry,plan,_world.CurrentDate);
        var name=GetOrganization(plan.OrganizationId).Name;
        var witness = AddHistory(_world.CurrentDate, AccessInquiry.Submission,
            proof==null ? $"{name} submitted a paid attendance report to the fictional association." :
                $"{name} submitted a boycott report through its cooperative seat to the fictional association.",
            AccessSubmission.Sources(policy,inquiry,plan,proof));
        var report = new AccessSubmission(plan.OrganizationId, plan.Id, _world.CurrentDate, witness.Id) {Testimony=proof};
        inquiry.Submissions.Add(report);
        return report;
    }

    private void AdvanceAccess(ClubTransition policy, DateOnly date)
    {
        if (date < policy.TransferOn) return;
        var reviews = policy.AccessReviews;
        if (reviews is null)
        {
            // Legacy cases enter the hearing on their first active day after migration.
            if (AccessInquiry.CanOpen(date))
                ReplaceTransition(policy with { AccessReviews = [OpenAccessInquiry(policy, date, AccessClimate.Standard)] });
            return;
        }
        var hearing = reviews[^1];
        if (hearing.Decision is { } adopted)
        {
            if (date == adopted.EffectiveOn && adopted.Implemented == null)
            {
                var history = AddHistory(date, AccessInquiry.Applied,
                    $"Fictional association · stadium terms in force · {adopted.After}.",
                    policy.Id.Value, policy.CountryId.Value, adopted.Record.Value);
                reviews[^1] = hearing with { Decision = adopted with { Implemented = history.Id } };
            }
            if (date == adopted.RevisitOn)
                reviews.Add(OpenAccessInquiry(policy, date, hearing.Climate));
            return;
        }
        if (date == hearing.DecisionOn.AddDays(-1))
        {
            // An eligible group can report a paid shortfall or a documented protest through its seat.
            foreach (var group in _world.Organizations.Values.Where(o => !IsPlayerControlled(o.Id)
                         && o.LeaderId != null && _world.CountryOf(o.ClubId)?.Id == policy.CountryId
                         && !hearing.Submissions.Any(s => s.Organization == o.Id)).OrderBy(o => o.Id.Value))
                if (EligibleAccessReport(policy, group.Id, date) is { } report)
                    FileAccessReport(policy, hearing, report);
        }
        if (date != hearing.DecisionOn) return;
        var ruling = _world.DecideAccess(policy, hearing, new EventId(_world.NextDeterministicGuid()));
        _world.History.Add(new HistoricalEvent(ruling.Record, date, AccessInquiry.Adopted,
            $"Fictional association · {ruling.Ruling} · {ruling.After} from {ruling.EffectiveOn:yyyy-MM-dd}.",
            ruling.Sources(policy,hearing)));
        reviews[^1] = hearing with { Decision = ruling };
    }
}
