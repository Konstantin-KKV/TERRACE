using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Terrace.Core;

// The domestic pilot is fictional. A ground trial, a league rule and international eligibility
// are different jurisdictions. No association decision is inferred from a character's identity.
public enum AccessScope { Ground, HomeLeague, DomesticLeague, DomesticClubEvents, Suspended, Repealed }
public enum AccessRuling { Retain, Relax, Expand, Suspend, Repeal, Replace, Restore }
public enum AccessClimate { Deliberate, Standard, Volatile }

public sealed record AccessSubmission(OrganizationId Organization, MatchdayPlanId Plan, DateOnly On, EventId Record)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public StandTestimony? Testimony { get; init; }

    public static Guid[] Sources(ClubTransition policy,AccessInquiry hearing,MatchdayPlan paid,StandTestimony? testimony)
    {
        Guid[] ids=[policy.Id.Value, hearing.Record.Value, paid.OrganizationId.Value, paid.Id.Value, paid.Outcome!.HistoryId.Value];
        return testimony==null ? ids : [..ids,testimony.Mandate.Value,testimony.Seat.Value,testimony.Boycott.Value];
    }
}

public sealed record AccessIndicators(int Attendance, int Unserved, decimal Spent, int Protests, int Submissions)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public GateReceipts? Gate { get; init; }
}

public sealed record AccessDecision(AccessScope Before, AccessScope After, AccessRuling Ruling,
    DateOnly AdoptedOn, DateOnly EffectiveOn, DateOnly? RevisitOn, EventId Record, EventId PolicyId,
    EventId Predecessor, AccessIndicators Indicators)
{
    public Guid[] Sources(ClubTransition policy,AccessInquiry hearing) =>
        Indicators?.Gate is { } gate
        ? [policy.Id.Value,policy.CountryId.Value,hearing.Record.Value,Predecessor.Value,gate.Seal]
        : [policy.Id.Value,policy.CountryId.Value,hearing.Record.Value,Predecessor.Value];

    public int DeferredCycles { get; init; }
    public EventId? Implemented { get; init; }
}

/// <summary>Changes to the requirement around a selected ruling. A confirmation
/// of the same terms does not reset them. PolicyId identifies a legal basis,
/// which can survive amendment or repeal, not the preceding change of scope.</summary>
public sealed record AccessContext(AccessDecision? PreviousChange, AccessDecision? NextChange)
{
    public static AccessContext? At(ClubTransition policy, EventId ruling, DateOnly asOf)
    {
        AccessDecision? prior = null;
        bool found = false;
        foreach (var hearing in policy.AccessReviews ?? [])
        {
            if (hearing.Decision is not { } entry || entry.AdoptedOn > asOf) break;
            if (entry.Record == ruling)
            {
                found = true;
                continue;
            }
            if (entry.After == entry.Before) continue;
            if (found) return new(prior, entry);
            if (entry.EffectiveOn <= asOf) prior = entry;
        }
        return found ? new(prior, null) : null;
    }
}

public sealed record AccessInquiry(DateOnly OpenedOn, EventId Record, AccessClimate Climate)
{
    public const string Opened = "StadiumConsultation";
    public const string Submission = "SupporterEvidence";
    public const string Adopted = "StadiumRuling";
    public const string Applied = "StadiumImplementation";
    public const int CommentDays = 21;
    public const int TransitionDays = 14;
    [System.Text.Json.Serialization.JsonIgnore]
    public DateOnly DecisionOn => OpenedOn.AddDays(CommentDays);
    public List<AccessSubmission> Submissions { get; init; } = new();
    public AccessDecision? Decision { get; init; }

    public static bool CanOpen(DateOnly date) => date.DayNumber <= DateOnly.MaxValue.DayNumber - CommentDays - TransitionDays;
}

/// <summary>Frozen version-one calibration for the pilot. Independent draws leave fixture RNG untouched.</summary>
public static class AccessReview
{
    // One deterministic stream per jurisdiction, consultation and purpose. Rereading a save cannot redraw.
    internal static int Draw(int seed, CountryId country, DateOnly date, int purpose, int range)
    {
        Span<byte> data = stackalloc byte[28];
        country.Value.TryWriteBytes(data);
        BinaryPrimitives.WriteInt32LittleEndian(data[16..], seed);
        BinaryPrimitives.WriteInt32LittleEndian(data[20..], date.DayNumber);
        BinaryPrimitives.WriteInt32LittleEndian(data[24..], purpose);
        // Keep the same quantile when a single piece of evidence shifts total weight.
        var sample = BinaryPrimitives.ReadUInt32LittleEndian(SHA256.HashData(data));
        return (int)(((ulong)sample * (uint)range) >> 32);
    }

    public sealed record Options(IReadOnlyList<(AccessRuling Ruling,AccessScope To,int Weight)> Choices,int Deferral)
    {
        public decimal Percent(params AccessRuling[] motions)=>
            decimal.Round(100m*Choices.Where(c=>motions.Contains(c.Ruling)).Sum(c=>c.Weight)/Choices.Sum(c=>c.Weight),1);
    }

    // One calculation for the public estimate and the eventual seeded draw.
    // The preview never draws an outcome or creates an evidence identifier.
    public static Options Weigh(int seed,CountryId country,DateOnly since,AccessScope prior,AccessInquiry hearing,
        AccessIndicators inputs,NationalInstitutionalProfile? context=null)
    {
        var date = hearing.DecisionOn;
        var days = date.DayNumber - since.DayNumber;
        var strain = (int)Math.Min(18, 18L * inputs.Unserved / Math.Max(1L, (long)inputs.Attendance + inputs.Unserved));
        var voices = Math.Min(8, inputs.Submissions * 4) + Math.Min(8, inputs.Protests * 2);
        var cost = inputs.Unserved == 0 ? 0 : (int)Math.Min(6m, inputs.Spent / 100m);
        // Refund pressure is bounded relative to the small observed sample.
        // An admitted independent visitor restores one visit, never a group signature.
        var relief = strain + voices + cost + Math.Clamp(days / 730, 0, 7) + (inputs.Gate?.Pressure() ?? 0);
        var continuity = hearing.Climate switch { AccessClimate.Deliberate => 190, AccessClimate.Volatile => 22, _ => 75 };
        // Institutions vary in resistance to change, even for equal attendance records.
        var inertia = Draw(seed, country, DateOnly.MinValue, 0, 65);
        var stable = continuity + inertia;
        var reform = 5 + relief;
        var growth = 6 + (inputs.Attendance > inputs.Unserved ? 5 : 0) + inertia / 12;
        // A civic mandate is an agenda signal at the start of consultation.
        // It cannot override the association, reopen a hearing or change the
        // terms of an already adopted ruling. Unconfigured worlds are v1.
        switch (context?.Priority())
        {
            case PublicPriority.Interim:
                stable += 50;
                break;
            case PublicPriority.Oversight:
                growth += 10 + (43-context.Consultation)/2;
                break;
            case PublicPriority.Consultation:
                relief += 6 + (context.Consultation-57)/3;
                reform = 5 + relief + Math.Min(8,voices);
                break;
            case PublicPriority.Administration:
                stable += context.Stability/5;
                break;
        }
        var choices = new List<(AccessRuling Ruling, AccessScope To, int Weight)> { (AccessRuling.Retain, prior, stable) };
        switch (prior)
        {
            case AccessScope.Repealed:
                choices.Add((AccessRuling.Restore, AccessScope.HomeLeague, growth / 2));
                break;
            case AccessScope.Suspended:
                choices.Add((AccessRuling.Restore, AccessScope.HomeLeague, growth + 9));
                choices.Add((AccessRuling.Repeal, AccessScope.Repealed, reform + 8));
                break;
            default:
                choices.Add((AccessRuling.Suspend, AccessScope.Suspended, reform));
                choices.Add((AccessRuling.Repeal, AccessScope.Repealed, 2 + relief / 2));
                if (prior != AccessScope.HomeLeague)
                    choices.Add((AccessRuling.Relax, AccessScope.HomeLeague, reform + 8));
                if (prior != AccessScope.DomesticClubEvents)
                    choices.Add((AccessRuling.Expand, prior == AccessScope.DomesticLeague
                        ? AccessScope.DomesticClubEvents : AccessScope.DomesticLeague, growth));
                choices.Add((AccessRuling.Replace, prior == AccessScope.DomesticLeague
                    ? AccessScope.Ground : AccessScope.DomesticLeague, 5 + relief / 3));
                break;
        }
        return new(choices,Math.Clamp(stable/5-voices-strain,0,55));
    }

    // Version 1 intentionally counts unmet demand, including capacity limits, separately from
    // paid bookings with evidence of a specific ID shortfall. Spending is not a gate-revenue proxy.
    public static AccessDecision Decide(int seed, CountryId country, DateOnly since, AccessScope prior, EventId priorId,
        AccessInquiry hearing, AccessIndicators inputs, EventId decisionId, NationalInstitutionalProfile? context = null)
    {
        var date=hearing.DecisionOn;
        var options=Weigh(seed,country,since,prior,hearing,inputs,context);
        var choices=options.Choices;
        var pick = Draw(seed, country, date, 1, choices.Sum(c => c.Weight));
        var selected = choices.First(option => (pick -= option.Weight) < 0);
        // Competing business can keep ordinary cases off the agenda. A suspension always gets a prompt follow-up.
        var interval = hearing.Climate switch { AccessClimate.Deliberate => 1060, AccessClimate.Volatile => 180, _ => 450 };
        var delay = interval + Draw(seed, country, date, 2, interval * 2);
        var skip=options.Deferral;
        var deferrals = 0;
        while (selected.To != AccessScope.Suspended && deferrals < 3 &&
               Draw(seed, country, date, 3 + deferrals, 100) < skip)
        {
            deferrals++;
            delay += interval;
        }
        if (selected.To == AccessScope.Suspended) delay = Math.Min(365, delay);
        if (selected.To == AccessScope.Repealed) delay += 730;
        var effective = date.AddDays(AccessInquiry.TransitionDays);
        DateOnly? next = effective.DayNumber + delay <= DateOnly.MaxValue.DayNumber
            && AccessInquiry.CanOpen(effective.AddDays(delay)) ? effective.AddDays(delay) : null;
        return new AccessDecision(prior, selected.To, selected.Ruling, date, effective, next, decisionId,
            selected.Ruling is AccessRuling.Replace or AccessRuling.Restore ? decisionId : priorId, priorId, inputs)
            { DeferredCycles = deferrals };
    }
}

public sealed partial class WorldState
{
    public static AccessDecision? AdoptedAccessOn(ClubTransition policy, DateOnly date) =>
        policy.AccessReviews?.LastOrDefault(h => h.Decision?.EffectiveOn <= date)?.Decision;

    public AccessScope AccessOn(ClubTransition policy, DateOnly date)
    {
        if (date < policy.TransferOn) return AccessScope.Suspended;
        if (AdoptedAccessOn(policy, date) is { } ruling) return ruling.After;
        return policy.Boycotts.Any(b => b.Result?.AccessSimplified == true &&
            Fixtures.Any(f => f.Id == b.FixtureId && f.Date < date)) ? AccessScope.Suspended : AccessScope.Ground;
    }

    public AccessDecision DecideAccess(ClubTransition policy, AccessInquiry inquiry, EventId ruling)
    {
        var before = AccessOn(policy, inquiry.DecisionOn);
        var previous = AdoptedAccessOn(policy, inquiry.DecisionOn);
        return AccessReview.Decide(RandomSeed, policy.CountryId, policy.TransferOn, before,
            previous?.PolicyId ?? policy.AnnouncementId, inquiry, AccessFacts(policy, inquiry), ruling,
            CivicOn(policy.CountryId,inquiry.OpenedOn));
    }

    public VenueId? TrialVenue(ClubTransition policy)=>policy.TrialSite??Clubs[policy.ClubId].HomeVenueId;

    public bool RegistrationCoversHome(ClubTransition policy,AccessScope scope,DateOnly day) => scope switch
    {
        AccessScope.DomesticClubEvents or AccessScope.DomesticLeague => true,
        AccessScope.Ground or AccessScope.HomeLeague => TrialVenue(policy) is {} site &&
            site==HomeGroundOn(Clubs[policy.ClubId],day),
        _=>false
    };

    public bool RegistrationRelevant(ClubTransition policy)
    {
        var active = AccessOn(policy, CurrentDate);
        if (RegistrationCoversHome(policy,active,CurrentDate)) return true;
        return policy.AccessReviews?.LastOrDefault()?.Decision is { } decision && decision.EffectiveOn > CurrentDate
            && RegistrationCoversHome(policy,decision.After,decision.EffectiveOn);
    }

    private bool CoversFixture(ClubTransition policy, Fixture fixture)
    {
        if (fixture.Kind == FootballFixtureKind.NationalFriendly || fixture.Date < policy.TransferOn) return false;
        return CoversFixture(policy,fixture,AccessOn(policy,fixture.Date));
    }

    private bool CoversFixture(ClubTransition policy,Fixture fixture,AccessScope scope)
    {
        if (scope is AccessScope.Repealed or AccessScope.Suspended) return false;
        if (scope is AccessScope.Ground or AccessScope.HomeLeague)
            return fixture.HomeClubId == policy.ClubId && GroundIdOf(fixture) == TrialVenue(policy)
                && (scope == AccessScope.Ground || fixture.Kind == FootballFixtureKind.Club);
        return CountryOf(fixture)?.Id == policy.CountryId &&
            (scope == AccessScope.DomesticClubEvents || fixture.Kind == FootballFixtureKind.Club);
    }

    // Reconstruct the information available at the time of return. A later
    // credential, changed ruling or successful boycott must not erase a credit.
    public PersonalRefund? HomeAccessReturn(PersonalTrip ticket,Fixture game,DateOnly on,EventId? receipt=null)
    {
        if(Career is not { } career || ticket.Travel!=PersonalTravel.HomeTicket || game.Id!=ticket.FixtureId ||
           game.Kind!=FootballFixtureKind.Club || ticket.BookedOn>on || on>=game.Date || ClubTransitions.Count==0)
            return null;
        int Place(EventId entry)=>History.FindIndex(h=>h.Id==entry);
        int cutoff=receipt is { } later ? Place(later) : History.Count;
        bool Known(DateOnly day,EventId entry)=>day<on || day==on && Place(entry)<cutoff;
        bool Changed(DateOnly day,EventId entry)=>day>ticket.BookedOn ||
            day==ticket.BookedOn && Place(ticket.BookedId)<Place(entry);
        foreach(var policy in ClubTransitions)
        {
            if(!Known(policy.AnnouncedOn,policy.AnnouncementId) || policy.Credentials.Any(c=>
               c.CharacterId==career.CharacterId && Known(c.IssuedOn,c.RecordId))) continue;
            var atReturn=policy with
            {
                AccessReviews=policy.AccessReviews?.Where(r=>r.Decision is { } d && Known(d.AdoptedOn,d.Record)).ToList(),
                Boycotts=policy.Boycotts.Where(b=>b.Result is {AccessSimplified:true} done &&
                    Fixtures.Any(f=>f.Id==b.FixtureId && Known(f.Date,done.RecordId))).ToList()
            };
            if(!CoversFixture(atReturn,game)) continue;
            var ruling=AdoptedAccessOn(atReturn,game.Date);
            var notice=ruling?.Record ?? policy.AnnouncementId;
            if(!Changed(ruling?.AdoptedOn ?? policy.AnnouncedOn,notice)) continue;
            var price=ticket.Cost;
            if(price==0)
            {
                var pass=career.HomeBooks?.Find(b=>b.Holder==career.CharacterId && b.Club==game.HomeClubId &&
                    b.Pass?.Payment==ticket.TransactionId)?.Pass;
                if(pass?.Places is not {Length:>0} || !HomeBook.Covers(pass,this,game)) return null;
                price=pass.Cost/pass.Places.Length;
            }
            if(price<=0) return null;
            return new PersonalRefund(ticket,on,false,false)
                {Home=new(notice,ruling?.EffectiveOn ?? policy.TransferOn,price)};
        }
        return null;
    }

    public bool CanSubmitAccessEvidence(ClubTransition policy, MatchdayPlan plan, DateOnly on)
    {
        if (plan.Outcome is not { } outcome || outcome.ResolvedOn > on || on.DayNumber - outcome.ResolvedOn.DayNumber >= 365)
            return false;
        var game = Fixtures.FirstOrDefault(f => f.Id == plan.FixtureId);
        return game != null && CoversFixture(policy, game)
            && outcome.LeftBehind.Any(member => RequiresIdentification(game, member));
    }

    // Called at the hearing, never on a frame. Only already settled plans may affect this decision.
    public AccessIndicators AccessFacts(ClubTransition policy, AccessInquiry hearing)
    {
        var end = hearing.DecisionOn;
        var games = Fixtures.Where(f => f.Result != null && f.Date < end && end.DayNumber - f.Date.DayNumber <= 365
                && f.Kind != FootballFixtureKind.NationalFriendly && CountryOf(f)?.Id == policy.CountryId)
            .Select(f => f.Id).ToHashSet();
        var plans = MatchdayPlans.Where(p => p.Outcome != null && games.Contains(p.FixtureId)).ToArray();
        // Pre-157 decisions retain their original calculation during replay.
        var gate=hearing.Decision is not null && hearing.Decision.Indicators?.Gate==null ? null :
            GateReceipts.Read(this,policy,end,games);
        return new AccessIndicators(plans.Sum(p => p.Outcome!.Attendance)+(gate?.Independent ?? 0),
            plans.Sum(p => p.Outcome!.LeftBehind.Count),
            plans.Sum(p => p.Cost), policy.Boycotts.Where(b => games.Contains(b.FixtureId)).Sum(b => b.Result?.Participation.Count ?? 0),
            hearing.Submissions.Count) {Gate=gate};
    }
}
