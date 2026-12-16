namespace Terrace.Core;

public enum TrustDecision { Shortfall, NoDelegation, Disbanded, Seated }
public enum TrustPosition { MutualAid, SoleBacker, KeepReserve, Independent }
public sealed record TrusteeBallot(CharacterId Voter, int Weight, TrustPosition Position)
{
    public bool Supports(bool guarantee) =>
        Position == TrustPosition.MutualAid || (guarantee ? Position == TrustPosition.SoleBacker : Position == TrustPosition.KeepReserve);
}

public sealed record PrivateSubscription(CharacterId Donor, DateOnly PaidOn, Guid Debit, EventId Receipt);
public sealed record TrustRuling(TrustDecision Decision, EventId? Report, EventId Record,
    Guid? ReturnToGroup, Guid? ReturnToDonor, EventId? PrivateReturn, Guid? Licence, Guid? Share);

/// <summary>One non-transferable community seat at the cooperative. The founding register
/// and ballot are historical snapshots. They never convey ownership of the football club.</summary>
public sealed record SupporterTrust(ClubTransitionId Transfer, ClubId Club, OrganizationId Founder,
    CharacterId Delegate, GovernanceKind Rule, int Threshold, List<TrusteeBallot> Roll,
    DateOnly Opened, FixtureId Fixture, DateOnly Match, bool Guarantee, EventId Minutes, Guid? Deposit)
{
    public PrivateSubscription? Subscription { get; init; }
    public TrustRuling? Ruling { get; init; }
    public const int Stake = 15, LicenceCost = 35, Required = Stake + LicenceCost;
    public const string Ballot = "ClubTrustBallot", Judgement = "ClubTrustRuling",
        PrivatePledge = "ClubTrustPledge", PrivateRefund = "ClubTrustReturn",
        Fund = "Club preservation deposit", Returned = "Club preservation refund",
        Gift = "Preservation subscription", Rebate = "Preservation refund",
        Licence = "Trust licensing payment", Equity = "Cooperative community share";
    public static bool IsRecord(string kind) => kind is Ballot or Judgement or PrivatePledge or PrivateRefund;
    public static bool IsPayment(string kind) => kind is Fund or Returned or Licence or Equity or
        "Personal: " + Gift or "Personal: " + Rebate;
    public DateOnly Hearing() => Match.AddDays(1);
    public string Account() => $"club-trust/{Transfer.Value:N}";
    public int Support() => Roll.Where(v => v.Supports(Guarantee)).Sum(v => v.Weight);
    public IEnumerable<CharacterId> Members() => Roll.Where(v => v.Supports(Guarantee)).Select(v => v.Voter);
    public bool Approved() => Support() >= Threshold && Members().Contains(Delegate) && Members().Count() >= 2;
    public int Pledge() => Guarantee ? Required : LicenceCost;
    public int Collected() => (Deposit.HasValue ? Pledge() : 0) + (Subscription == null ? 0 : Stake);
    public int Balance() => Ruling == null ? Collected() : 0;
    public static Fixture? HomeDate(WorldState world, ClubId club, DateOnly opened) => world.Fixtures
        .Where(f => f.HomeClubId == club && f.Kind == FootballFixtureKind.Club &&
            f.Date.DayNumber - opened.DayNumber is >= 3 and <= 45 && f.Date < DateOnly.MaxValue)
        .OrderBy(f => f.Date).ThenBy(f => f.Id.Value).FirstOrDefault();

    public (TrustDecision Verdict, EventId? Evidence) Evaluate(WorldState world)
    {
        var report = world.MatchdayPlans.SingleOrDefault(p => p.OrganizationId == Founder && p.FixtureId == Fixture)?.Outcome;
        var last = world.History.LastOrDefault(h => h.Date <= Match &&
            h.Type is OrganizationLifecycle.DissolvedHistoryType or OrganizationLifecycle.RevivedHistoryType &&
            h.RelatedEntityIds.FirstOrDefault() == Founder.Value);
        var decision = last?.Type == OrganizationLifecycle.DissolvedHistoryType ? TrustDecision.Disbanded :
            Collected() < Required ? TrustDecision.Shortfall :
            report == null || !report.Attendees.Contains(Delegate) || Members().Intersect(report.Attendees).Count() < 2
                ? TrustDecision.NoDelegation : TrustDecision.Seated;
        return (decision, report?.HistoryId);
    }

    public string MotionText() => FormattableString.Invariant(
        $"Club trust · {Opened:yyyy-MM-dd} · {Rule} · {Support()}/{Threshold} · {Pledge()} of {Required} · {Match:yyyy-MM-dd} · {Approved()} · {string.Join(",",Roll.Select(v => $"{v.Weight}/{v.Position}"))}");
    public Guid[] BallotLinks() => [Founder.Value,Club.Value,Transfer.Value,Delegate.Value,Fixture.Value,
        ..Roll.Select(v => v.Voter.Value), ..Deposit.HasValue ? new[]{Deposit.Value} : []];
    public string ResultText(TrustDecision result) => FormattableString.Invariant(
        $"Club trust · {result} · {Collected()}/{Required} · {(result == TrustDecision.Seated ? "35 + 15" : "refunded")}");
    public Guid[] ClosingLinks(TrustRuling r) => [Founder.Value,Club.Value,Transfer.Value,Minutes.Value,Fixture.Value,
        ..new Guid?[]{r.Report?.Value,r.ReturnToGroup,r.Licence,r.Share}.OfType<Guid>()];
    public string PrivateText(bool refund) => refund ? "Community share · 15 returned" : "Community share · 15 in escrow";
    public Guid[] PrivateLinks(CharacterId donor, Guid payment) => [donor.Value,Club.Value,Minutes.Value,payment];
}

public sealed partial class WorldState
{
    public SupporterTrust? ClubTrust { get; set; }
    public bool TrustCleared(ClubTransition item, DateOnly on) =>
        ClubTrust is { Ruling.Decision: TrustDecision.Seated } t && t.Transfer == item.Id && t.Hearing() <= on;
}
