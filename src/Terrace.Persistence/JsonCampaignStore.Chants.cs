using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static ChantPlanSnapshot ToChantSnapshot(ChantPlan plan) => new(plan.Id.Value, plan.OrganizationId.Value, plan.FixtureId.Value,
        plan.AttendancePlanId.Value, plan.MotifId, plan.MotifName, plan.ConfirmedOn, plan.Cost, plan.RehearsalDays, plan.RequiredVoices,
        plan.EstablishedTradition, plan.TransactionId, plan.ConfirmationHistoryId.Value,
        plan.Outcome is { } outcome ? new ChantOutcomeSnapshot(outcome.PerformedOn, outcome.Performance,
            outcome.Voices.Select(id => id.Value).ToList(), outcome.CrowdIntensity, outcome.HistoryId.Value, outcome.TraditionHistoryId?.Value) : null);

    private static void LoadChantPlans(CampaignSnapshot snapshot, WorldState world)
    {
        if (snapshot.FormatVersion < 10 && snapshot.ChantPlans is { Count: > 0 })
            throw new InvalidDataException($"Format version {snapshot.FormatVersion} cannot contain chant plans.");
        foreach (var plan in snapshot.ChantPlans ?? [])
            world.ChantPlans.Add(FromChantSnapshot(plan, world));
        ValidateVoiceChoices(world,snapshot.FormatVersion);

        // Journal order disambiguates two fixtures on the same day. Never
        // silently forget an established tradition if its link was removed.
        var order = world.History.Select((item, index) => (item, index))
            .Where(x => x.item.Type == "ChantPerformance").ToDictionary(x => x.item.Id, x => x.index);
        var coordinated = world.ChantPlans.Where(plan => plan.Outcome?.Performance == ChantPerformance.Coordinated)
            .GroupBy(plan => (plan.OrganizationId, plan.MotifId));
        foreach (var group in coordinated)
        {
            int number = 0;
            foreach (var plan in group.OrderBy(item => order[item.Outcome!.HistoryId]))
            {
                number++;
                if ((number == 2) != plan.Outcome!.TraditionHistoryId.HasValue)
                    throw new InvalidDataException("A chant tradition must be recorded once at its second coordinated performance.");
            }
        }
        foreach (var plan in world.ChantPlans.Where(plan => plan.EstablishedTradition))
            if (!world.ChantPlans.Any(other => other.OrganizationId == plan.OrganizationId && other.MotifId == plan.MotifId
                && other.Outcome is { TraditionHistoryId: not null } origin && origin.PerformedOn <= plan.ConfirmedOn))
                throw new InvalidDataException("A rehearsal claims a tradition before its establishment.");
        var revivals = new HashSet<ChantPlanId>();
        foreach (var record in world.History.Where(item => item.Type == "ChantTraditionRevived"))
        {
            var matches = world.ChantPlans.Where(item => item.Outcome is { Performance: ChantPerformance.Coordinated } performance
                && record.RelatedEntityIds.Contains(item.Id.Value) && record.RelatedEntityIds.Contains(performance.HistoryId.Value)).Take(2).ToList();
            var revived = matches.Count == 1 ? matches[0] : null;
            if (revived is null || revived.EstablishedTradition || !revivals.Add(revived.Id)
                || record.Date != revived.Outcome!.PerformedOn || !record.RelatedEntityIds.Contains(revived.OrganizationId.Value)
                || !record.RelatedEntityIds.Contains(revived.FixtureId.Value)
                || !world.ChantPlans.Any(other => other.OrganizationId == revived.OrganizationId && other.MotifId == revived.MotifId
                    && other.Outcome is { TraditionHistoryId: { } id } origin && origin.PerformedOn <= revived.ConfirmedOn
                    && record.RelatedEntityIds.Contains(id.Value)))
                throw new InvalidDataException("Chant revival has no matching performance or founding event.");
        }
    }

    private static void ValidateVoiceChoices(WorldState world,int version)
    {
        int count=0;
        if(world.Career is {} person)
        foreach(var ticket in person.Trips.Where(t=>t.Voice!=null))
        {
            var choice=ticket.Voice!;
            var plan=world.ChantPlans.Find(c=>c.Id==choice.Chorus);
            int At(EventId id)=>world.History.FindIndex(h=>h.Id==id);
            int Check(bool rejoin)
            {
                var proof=choice.Paper(person.CharacterId,ticket,rejoin);
                var index=At(proof.Id);
                if(index<0 || world.History[index] is not {RestrictedTo.Count:0} entry ||
                    entry.Type!=proof.Type || entry.Date!=proof.Date || entry.Description!=proof.Description ||
                    entry.Provenance!=proof.Provenance || !entry.RelatedEntityIds.SequenceEqual(proof.RelatedEntityIds) ||
                    ticket.OutcomeId is {} end && At(end)<=index)
                    throw new InvalidDataException("A private chorus choice lost its original ticket or date.");
                count++;
                return index;
            }
            if(version<VoiceChoiceVersion || plan==null || ticket.FixtureId!=plan.FixtureId ||
                choice.Chosen<plan.ConfirmedOn || choice.Chosen<ticket.BookedOn ||
                choice.Rejoined<choice.Chosen || (choice.Rejoined??choice.Chosen)>world.CurrentDate ||
                (choice.Rejoined??choice.Chosen)>=world.Fixtures.Single(f=>f.Id==plan.FixtureId).Date)
                throw new InvalidDataException("Invalid match or date for a personal chorus choice.");
            var start=Check(false);
            if(start<=At(ticket.BookedId) || start<=At(plan.ConfirmationHistoryId) ||
                choice.Rejoined!=null && Check(true)<=start)
                throw new InvalidDataException("Personal chorus choice is out of order.");
        }
        if((count==0 && version==VoiceChoiceVersion) ||
            count!=world.History.Count(e=>e.Type is VoiceChoice.Listening or VoiceChoice.Joining))
            throw new InvalidDataException("A listening choice needs its personal ticket.");
    }

    private static ChantPlan FromChantSnapshot(ChantPlanSnapshot plan, WorldState world)
    {
        var organizationId = new OrganizationId(plan.OrganizationId);
        var fixtureId = new FixtureId(plan.FixtureId);
        var fixture = world.Fixtures.SingleOrDefault(item => item.Id == fixtureId);
        var attendance = world.MatchdayPlans.SingleOrDefault(item => item.Id.Value == plan.AttendancePlanId);
        if (!world.Organizations.ContainsKey(organizationId) || fixture is null || attendance is null
            || attendance.OrganizationId != organizationId || attendance.FixtureId != fixtureId)
            throw new InvalidDataException($"Chant {plan.Id} has no matching organization, fixture, or attendance plan.");
        if (world.ChantPlans.Any(item => item.Id.Value == plan.Id || item.TransactionId == plan.TransactionId
                || (item.OrganizationId == organizationId && item.FixtureId == fixtureId))
            || string.IsNullOrWhiteSpace(plan.MotifId) || string.IsNullOrWhiteSpace(plan.MotifName) || plan.Cost <= 0
            || !ChantTerms.Valid(plan.MotifId, plan.Cost, plan.RehearsalDays, plan.RequiredVoices, plan.EstablishedTradition)
            || plan.ConfirmedOn < attendance.ConfirmedOn || plan.ConfirmedOn > world.CurrentDate
            || fixture.Date.DayNumber - plan.ConfirmedOn.DayNumber < plan.RehearsalDays
            || !world.Transactions.Any(item => item.Id == plan.TransactionId && item.Amount == -plan.Cost
                && item.Date == plan.ConfirmedOn && item.Source == plan.OrganizationId.ToString()
                && item.Category == ChantTerms.Category && item.Destination == plan.MotifName)
            || !world.History.Any(item => item.Id.Value == plan.ConfirmationHistoryId && item.Type == "ChantRehearsalConfirmed"
                && item.Date == plan.ConfirmedOn && item.RelatedEntityIds.Contains(plan.Id)
                && item.RelatedEntityIds.Contains(plan.TransactionId) && item.RelatedEntityIds.Contains(plan.FixtureId)
                && item.RelatedEntityIds.Contains(plan.OrganizationId)))
            throw new InvalidDataException($"Chant {plan.Id} has duplicate or invalid terms, payment, or confirmation.");

        if (attendance.Cancellation is not null)
            throw new InvalidDataException($"Chant {plan.Id} cannot refer to cancelled away travel.");

        ChantOutcome? outcome = null;
        if ((attendance.Outcome is null) != (plan.Outcome is null))
            throw new InvalidDataException($"Chant {plan.Id} must resolve with its matching matchday plan.");
        if (plan.Outcome is { } saved)
        {
            if (saved.Voices is null || !VoiceChoice.Singers(world.Career,new ChantPlanId(plan.Id),fixtureId,
                    attendance.Outcome!.Attendees).Select(id=>id.Value).SequenceEqual(saved.Voices)
                || saved.PerformedOn != attendance.Outcome.ResolvedOn || saved.CrowdIntensity is < 0 or > 100)
                throw new InvalidDataException($"Chant {plan.Id} has an outcome inconsistent with actual attendance.");
            var expected = saved.Voices.Count == 0 ? ChantPerformance.NotPerformed
                : saved.Voices.Count < plan.RequiredVoices ? ChantPerformance.Fragmented : ChantPerformance.Coordinated;
            if (saved.Performance != expected || (saved.CrowdIntensity == 0) != (expected == ChantPerformance.NotPerformed)
                || !world.History.Any(item => item.Id.Value == saved.HistoryId && item.Type == "ChantPerformance"
                    && item.Date == saved.PerformedOn && item.RelatedEntityIds.Contains(plan.Id)
                    && item.RelatedEntityIds.Contains(attendance.Outcome.HistoryId.Value))
                || (saved.TraditionHistoryId is { } record && (expected != ChantPerformance.Coordinated
                    || !world.History.Any(item => item.Id.Value == record && item.Type == "ChantTraditionEstablished"
                        && item.Date == saved.PerformedOn && item.RelatedEntityIds.Contains(plan.Id)
                        && item.RelatedEntityIds.Contains(saved.HistoryId)))))
                throw new InvalidDataException($"Chant {plan.Id} has invalid performance or tradition history.");
            outcome = new ChantOutcome(saved.PerformedOn, saved.Performance, saved.Voices.Select(id => new CharacterId(id)).ToList(),
                saved.CrowdIntensity, new EventId(saved.HistoryId),
                saved.TraditionHistoryId is { } tradition ? new EventId(tradition) : null);
        }

        return new ChantPlan(new ChantPlanId(plan.Id), organizationId, fixtureId, attendance.Id, plan.MotifId,
            plan.MotifName, plan.ConfirmedOn, plan.Cost, plan.RehearsalDays, plan.RequiredVoices, plan.EstablishedTradition,
            plan.TransactionId, new EventId(plan.ConfirmationHistoryId)) { Outcome = outcome };
    }

    private sealed record ChantPlanSnapshot(Guid Id, Guid OrganizationId, Guid FixtureId, Guid AttendancePlanId,
        string MotifId, string MotifName, DateOnly ConfirmedOn, decimal Cost, int RehearsalDays, int RequiredVoices,
        bool EstablishedTradition, Guid TransactionId, Guid ConfirmationHistoryId, ChantOutcomeSnapshot? Outcome);
    private sealed record ChantOutcomeSnapshot(DateOnly PerformedOn, ChantPerformance Performance, List<Guid> Voices,
        int CrowdIntensity, Guid HistoryId, Guid? TraditionHistoryId);
}
