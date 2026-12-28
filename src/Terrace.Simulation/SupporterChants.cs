using Terrace.Core;

namespace Terrace.Simulation;

public sealed record ChantMotif(string Id, string Name, string Description, decimal Cost, int RehearsalDays, int RequiredVoices);

public static class ChantCatalog
{
    public const string NorthBankPulse = ChantTerms.Pulse;
    public const string TwoEndsEcho = ChantTerms.Echo;
    public const string LedgerCategory = ChantTerms.Category;
    public const int TraditionPerformances = 2;

    public static IReadOnlyList<ChantMotif> Motifs { get; } = new[]
    {
        new ChantMotif(NorthBankPulse, "North Bank pulse", "A short unison pulse that a small travelling group can carry.", ChantTerms.StandardPulse.Cost, ChantTerms.StandardPulse.Days, ChantTerms.StandardPulse.Voices),
        new ChantMotif(TwoEndsEcho, "Two Ends echo", "A call and response with alternating groups and more rehearsal.", ChantTerms.StandardEcho.Cost, ChantTerms.StandardEcho.Days, ChantTerms.StandardEcho.Voices)
    };

    public static ChantMotif Find(string id) =>
        Motifs.SingleOrDefault(motif => motif.Id == id) ?? throw new ArgumentException($"Unknown chant '{id}'.", nameof(id));
}

public enum ChantContinuity { Unestablished, Carried, NewVoices, LongAbsence }

public sealed record ChantOption(
    ChantMotif Motif,
    int RequiredVoices,
    int ProjectedVoices,
    bool EstablishedTradition,
    string? UnavailableReason)
{
    public ChantContinuity Continuity { get; init; }
}

public sealed record ChantTradition(string MotifId, string Name, int CoordinatedPerformances, DateOnly EstablishedOn, EventId HistoryId);

public sealed record VoiceOffer(PersonalTripId Ticket,ChantPlanId Chorus,OrganizationId Group,
    CharacterId Holder,FixtureId Match,DateOnly On,bool Rejoin,int Others,int Required);

public sealed partial class CampaignSimulator
{
    public VoiceOffer? VoiceAt(FixtureId id)
    {
        if (_world.Career is not {IsPersonalMode:true} career ||
            career.Trips.Find(t=>t.FixtureId==id && t.Result==null) is not {} ticket ||
            ticket.Voice?.Rejoined!=null || GetFixture(id).Date<=_world.CurrentDate) return null;
        foreach(var plan in _world.ChantPlans.Where(c=>c.FixtureId==id && c.Outcome==null))
        {
            if (ticket.Voice is {} note && note.Chorus!=plan.Id) continue;
            if (MatchdayPlanFor(plan.OrganizationId,id) is not {} booking) continue;
            var eligible=ProjectedMatchdayMembers(plan.OrganizationId,id);
            var expected=eligible.Take(SeatsFor(booking.Capacity,eligible.Count)).ToArray();
            if (ticket.Voice==null && !expected.Contains(career.CharacterId)) continue;
            return new(ticket.Id,plan.Id,plan.OrganizationId,career.CharacterId,id,_world.CurrentDate,
                ticket.Voice!=null,expected.Count(p=>p!=career.CharacterId),plan.RequiredVoices);
        }
        return null;
    }

    public void ChooseVoice(VoiceOffer offer)
    {
        if(offer==null || VoiceAt(offer.Match)!=offer)
            throw new InvalidOperationException("Recheck your ticket and the planned chorus.");
        var person=ActiveCareer();
        int slot=person.Trips.FindIndex(t=>t.Id==offer.Ticket);
        var ticket=person.Trips[slot];
        var choice=offer.Rejoin ? ticket.Voice! with {Rejoined=offer.On} : new VoiceChoice(offer.Chorus,offer.On);
        person.Trips[slot]=ticket with {Voice=choice};
        _world.History.Add(choice.Paper(person.CharacterId,ticket,offer.Rejoin));
    }

    public IReadOnlyList<ChantPlan> ChantsOf(OrganizationId organizationId)
    {
        GetOrganization(organizationId);
        return _world.ChantPlans.Where(plan => plan.OrganizationId == organizationId).ToList();
    }

    public IReadOnlyList<ChantTradition> ChantTraditionsOf(OrganizationId organizationId)
    {
        return ChantsOf(organizationId).Where(plan => plan.Outcome?.Performance == ChantPerformance.Coordinated)
            .GroupBy(plan => plan.MotifId)
            .Select(group => (Performances: group.ToList(), First: group.SingleOrDefault(plan => plan.Outcome!.TraditionHistoryId is not null)))
            .Where(item => item.First is not null)
            .Select(item => new ChantTradition(item.First!.MotifId, item.First.MotifName,
                item.Performances.Count, item.First.Outcome!.PerformedOn, item.First.Outcome.TraditionHistoryId!.Value)).ToList();
    }

    public ChantOption PreviewChant(OrganizationId organizationId, FixtureId fixtureId, string motifId, bool pairPractice = false)
    {
        var organization = GetOrganization(organizationId);
        var fixture = GetFixture(fixtureId);
        var motif = ChantCatalog.Find(motifId);
        if (pairPractice)
        {
            if (motifId != ChantCatalog.TwoEndsEcho)
                throw new InvalidOperationException("Only a call and response can be rehearsed in pairs.");
            var terms = ChantTerms.PairEcho;
            motif = motif with { Cost = terms.Cost, RehearsalDays = terms.Days, RequiredVoices = terms.Voices };
        }
        var attendancePlan = MatchdayPlanFor(organizationId, fixtureId);
        var eligible = ProjectedMatchdayMembers(organizationId, fixtureId);
        var projected = attendancePlan is null ? 0 : SeatsFor(attendancePlan.Capacity, eligible.Count);
        var continuity = Continuity(organizationId, motifId, fixture.Date, eligible.Take(projected), out _);
        var familiar = continuity == ChantContinuity.Carried;
        // A second session can substitute for the wider chorus, never for the answering voice.
        var required = motif.RequiredVoices - (familiar && !pairPractice ? 1 : 0);
        return new ChantOption(motif, required, projected, familiar, ChantUnavailableReason(organization, fixture, attendancePlan, motif))
            { Continuity = continuity };
    }

    private ChantContinuity Continuity(OrganizationId group, string motif, DateOnly date, IEnumerable<CharacterId> voices,
        out ChantOutcome? founding)
    {
        founding = null;
        ChantOutcome? last = null;
        foreach (var plan in _world.ChantPlans)
        {
            if (plan.OrganizationId != group || plan.MotifId != motif
                || plan.Outcome is not { Performance: ChantPerformance.Coordinated } performance
                || performance.PerformedOn > date) continue;
            if (performance.TraditionHistoryId is not null) founding = performance;
            if (last is null || last.PerformedOn <= performance.PerformedOn) last = performance;
        }
        if (founding is null) return ChantContinuity.Unestablished;
        if (date >= last!.PerformedOn.AddYears(2)) return ChantContinuity.LongAbsence;
        return voices.Intersect(last.Voices).Any() ? ChantContinuity.Carried : ChantContinuity.NewVoices;
    }

    private string? ChantUnavailableReason(Organization organization, Fixture fixture, MatchdayPlan? attendancePlan, ChantMotif motif)
    {
        if (!IsPlayerControlled(organization.Id)) return "Only the selected organization can schedule a rehearsal.";
        if (attendancePlan is null) return "Confirm a matchday plan so the group has a way to attend.";
        if (fixture.Result is not null || fixture.Date <= _world.CurrentDate) return "The fixture has already started.";
        if (_world.ChantPlans.Any(plan => plan.OrganizationId == organization.Id && plan.FixtureId == fixture.Id))
            return "A rehearsal is already confirmed for this fixture.";
        if (fixture.Date.DayNumber - _world.CurrentDate.DayNumber < motif.RehearsalDays)
            return $"{motif.Name} needs at least {motif.RehearsalDays} day(s) to rehearse.";
        if (organization.Cash < motif.Cost) return $"Rehearsal costs {motif.Cost:0.00} units and exceeds ordinary cash available.";
        return null;
    }

    public ChantPlan PrepareChant(OrganizationId organizationId, FixtureId fixtureId, string motifId, bool pairPractice = false)
    {
        var option = PreviewChant(organizationId, fixtureId, motifId, pairPractice);
        if (option.UnavailableReason is { } reason) throw new InvalidOperationException(reason);
        var organization = GetOrganization(organizationId);
        var fixture = GetFixture(fixtureId);
        var attendance = MatchdayPlanFor(organizationId, fixtureId)!;
        var motif = option.Motif;
        var id = new ChantPlanId(_world.NextDeterministicGuid());
        var transactionId = _world.NextDeterministicGuid();
        _world.Organizations[organizationId] = organization with { Cash = organization.Cash - motif.Cost };
        _world.Transactions.Add(new FinancialTransaction(transactionId, _world.CurrentDate, -motif.Cost, organizationId.Value.ToString(),
            motif.Name, ChantCatalog.LedgerCategory));
        var record = RecordInternal(organization, "ChantRehearsalConfirmed",
            $"{organization.Name} reserved {motif.RehearsalDays} rehearsal day(s) for {motif.Name} at {FixtureLabel(fixture)}. "
            + $"Cost {motif.Cost:0.00} units, with {option.RequiredVoices} voices needed.",
            null, id.Value, organizationId.Value, fixtureId.Value, transactionId);
        var plan = new ChantPlan(id, organizationId, fixtureId, attendance.Id, motifId, motif.Name, _world.CurrentDate,
            motif.Cost, motif.RehearsalDays, option.RequiredVoices, option.EstablishedTradition, transactionId, record.Id);
        _world.ChantPlans.Add(plan);
        return plan;
    }

    private void ResolveChants(Fixture fixture, HistoricalEvent resultRecord)
    {
        for (var index = 0; index < _world.ChantPlans.Count; index++)
        {
            var plan = _world.ChantPlans[index];
            if (plan.FixtureId != fixture.Id || plan.Outcome is not null) continue;
            var organization = GetOrganization(plan.OrganizationId);
            var attendance = MatchdayPlanFor(plan.OrganizationId, fixture.Id)!;
            var voices = VoiceChoice.Singers(_world.Career,plan.Id,fixture.Id,attendance.Outcome!.Attendees).ToArray();
            var performance = voices.Length == 0 ? ChantPerformance.NotPerformed
                : voices.Length < plan.RequiredVoices ? ChantPerformance.Fragmented : ChantPerformance.Coordinated;
            var scoreDifference = _world.ScoreForSupporters(organization.ClubId, fixture)!.Value.Margin;
            var intensity = performance == ChantPerformance.NotPerformed ? 0 : Math.Clamp(
                20 + 5 * Math.Min(voices.Length, 12) + (performance == ChantPerformance.Coordinated ? 20 : 0)
                + Math.Sign(scoreDifference) * 8 + (attendance.Venue == MatchdayVenue.Home ? 6 : 0)
                + (plan.EstablishedTradition ? 10 : 0), 0, 100);
            var message = performance switch
            {
                ChantPerformance.Coordinated => $"{voices.Length} voices carried {plan.MotifName}, crowd intensity {intensity}/100.",
                ChantPerformance.Fragmented => $"{voices.Length} of {plan.RequiredVoices} voices tried {plan.MotifName}, crowd intensity {intensity}/100.",
                _ when attendance.Outcome.Attendees.Count>0 => $"{plan.MotifName} stayed silent. Nobody joined in.",
                _ => $"{plan.MotifName} stayed silent because no members attended."
            };
            var history = AddHistory(_world.CurrentDate, "ChantPerformance",
                $"{organization.Name} at {FixtureLabel(fixture)}. {message}",
                plan.Id.Value, organization.Id.Value, fixture.Id.Value, resultRecord.Id.Value, attendance.Outcome.HistoryId.Value);
            AddMemories(voices, history, message, performance == ChantPerformance.Coordinated ? 3 : 2, true);

            var previous = _world.ChantPlans.Count(item => item.OrganizationId == plan.OrganizationId && item.MotifId == plan.MotifId
                && item.Outcome?.Performance == ChantPerformance.Coordinated);
            EventId? traditionId = null;
            if (performance == ChantPerformance.Coordinated && previous == ChantCatalog.TraditionPerformances - 1)
            {
                var tradition = AddHistory(_world.CurrentDate, "ChantTraditionEstablished",
                    $"{plan.MotifName} became a tradition of {organization.Name} after {previous + 1} coordinated performances. "
                    + "A returning singer can carry it to the next group within two years.",
                    plan.Id.Value, organization.Id.Value, fixture.Id.Value, history.Id.Value);
                traditionId = tradition.Id;
                AddMemories(voices, tradition, $"Helped make {plan.MotifName} a tradition.", 4, true);
            }
            else if (performance == ChantPerformance.Coordinated && !plan.EstablishedTradition
                && Continuity(organization.Id, plan.MotifId, fixture.Date, voices, out var founding)
                    is ChantContinuity.LongAbsence or ChantContinuity.NewVoices
                && founding!.PerformedOn <= plan.ConfirmedOn)
            {
                var revived = AddHistory(_world.CurrentDate, "ChantTraditionRevived",
                    $"{organization.Name} brought back {plan.MotifName}, first established on {founding.PerformedOn:yyyy-MM-dd}.",
                    plan.Id.Value, organization.Id.Value, fixture.Id.Value, history.Id.Value, founding.TraditionHistoryId!.Value.Value);
                AddMemories(voices, revived, $"Helped bring back {plan.MotifName}.", 4, true);
            }
            _world.ChantPlans[index] = plan with
            {
                Outcome = new ChantOutcome(_world.CurrentDate, performance, voices, intensity, history.Id, traditionId)
            };
        }
    }
}
