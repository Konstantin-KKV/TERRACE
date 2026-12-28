namespace Terrace.Core;

// Regional branches, splits, restricted funds, and financial oversight (master specification sections 6, 21, 23, 27, 48-52, 56, 80).
//
// A branch is an ordinary Organization (its own roster, leader, cash, ledger entries, events, and history) linked to the
// organization that founded it by a RegionalBranch record. A split only closes that link: the branch organization keeps its
// ID and everything recorded under it, and the founding organization keeps its own. Nothing is copied.
//
// Restricted money is held in RestrictedFund records, outside Organization.Cash. Organization.Cash is therefore always the
// ordinary, unrestricted balance, and every existing affordability check keeps working unchanged. An organization's total
// funds are its cash plus the balances of the open funds it holds.

public readonly record struct RegionalBranchId(Guid Value);

public readonly record struct RestrictedFundId(Guid Value);

public readonly record struct FinancialReviewId(Guid Value);

/// <summary>How much local authority a branch has. It changes remittances and what the branch may do with allocated money.</summary>
public enum BranchAutonomy
{
    /// <summary>Remits half its dues to the founding organization; allocated money may only be spent on its stated purpose.</summary>
    Supervised,
    /// <summary>Remits a fifth of its dues; may redirect allocated money on its own responsibility, and answers for it at review.</summary>
    SelfGoverning
}

public enum BranchStatus { Affiliated, Independent }

/// <summary>How a split was reached: with the founding organization's consent, or over its objection.</summary>
public enum SplitKind { Negotiated, Contested }

/// <summary>What happens at a split to money the founding organization allocated to the branch and the branch has not spent.</summary>
public enum AllocationSettlement
{
    /// <summary>The unspent balance goes back to the founding organization on the day of the split.</summary>
    ReturnUnspent,
    /// <summary>The branch keeps the money as ordinary cash and owes the same amount, repayable by a due date (an ordinary obligation).</summary>
    RepayLater,
    /// <summary>The branch keeps the money as ordinary cash and owes nothing.</summary>
    KeepAsFinalGrant
}

public sealed record BranchAutonomyChange(DateOnly On, BranchAutonomy From, BranchAutonomy To, EventId HistoryId);

/// <summary>A branch asked its founding organization to let allocated money be spent on another purpose. The answer is kept.</summary>
public sealed record FundRedesignationRequest(
    DateOnly On,
    RestrictedFundId FundId,
    string FromPurposeId,
    string ToPurposeId,
    bool Granted,
    int Consent,
    int Required,
    IReadOnlyList<CharacterId> Withheld,
    EventId HistoryId);

/// <summary>A proposal to break away that the branch's own members did not back. The branch stays affiliated.</summary>
public sealed record BranchIndependenceAttempt(DateOnly On, AllocationSettlement Settlement, int LocalSupport, int LocalRequired, EventId HistoryId);

/// <summary>How the branch left. <see cref="FormerName"/> is the name it had while affiliated; history keeps that name too.</summary>
public sealed record BranchSplit(
    DateOnly On,
    SplitKind Kind,
    AllocationSettlement Settlement,
    string FormerName,
    int LocalSupport,
    int LocalRequired,
    int ParentConsent,
    int ParentRequired,
    decimal SettledAmount,
    RelationshipFactId? ObligationId,
    EventId HistoryId);

/// <summary>
/// The link between a founding organization (<see cref="ParentId"/>) and a branch organization at a named locality distinct
/// from the founder's. Requests and refused proposals are appended; <see cref="Split"/> is set once and ends the affiliation.
/// </summary>
public sealed record RegionalBranch(
    RegionalBranchId Id,
    OrganizationId ParentId,
    OrganizationId BranchOrganizationId,
    string SiteId,
    string Locality,
    string Venue,
    DateOnly FoundedOn,
    EventId FoundingHistoryId)
{
    public BranchAutonomy Autonomy { get; init; } = BranchAutonomy.Supervised;
    public IReadOnlyList<BranchAutonomyChange> AutonomyChanges { get; init; } = Array.Empty<BranchAutonomyChange>();
    public IReadOnlyList<FundRedesignationRequest> Requests { get; init; } = Array.Empty<FundRedesignationRequest>();
    public IReadOnlyList<BranchIndependenceAttempt> FailedIndependence { get; init; } = Array.Empty<BranchIndependenceAttempt>();
    public BranchSplit? Split { get; init; }
    public DataProvenance Provenance { get; init; } = DataProvenance.Simulated;

    public BranchStatus Status => Split is null ? BranchStatus.Affiliated : BranchStatus.Independent;
    public bool IsAffiliated => Split is null;
}

/// <summary>A proposal to found a branch that did not go ahead: too few local supporters came forward, or the founders' organization withheld consent.</summary>
public sealed record BranchFoundingAttempt(
    OrganizationId ParentId,
    string SiteId,
    CharacterId LocalLeaderId,
    BranchAutonomy Autonomy,
    DateOnly On,
    int Founders,
    int FoundersRequired,
    int Consent,
    int Required,
    EventId HistoryId);

public enum FundSource
{
    /// <summary>Money a founding organization allocated to a branch for a stated purpose. It stays answerable to the grantor.</summary>
    Allocation,
    /// <summary>Money members donated for a stated purpose. Donors' restriction is binding: it can only be spent on that purpose.</summary>
    Fundraising
}

public enum FundMovementKind
{
    Credit,
    /// <summary>Spent on the fund's purpose.</summary>
    PurposeSpend,
    /// <summary>Spent on something else, on the holder's own responsibility. Internal review can find it.</summary>
    OffPurposeSpend,
    /// <summary>Paid back to the grantor.</summary>
    Returned,
    /// <summary>The restriction was lifted and the balance became the holder's ordinary cash.</summary>
    Released
}

/// <summary>One movement on a restricted fund, with the ledger entry and record that explain it. Amounts are positive.</summary>
public sealed record FundMovement(DateOnly On, FundMovementKind Kind, decimal Amount, string Description, Guid TransactionId, EventId HistoryId)
{
    public string? ExpenseId { get; init; }
    /// <summary>The purpose agreed when a credit was posted. Later re-designation does not change it.</summary>
    public string? FundingPurposeId { get; init; }
}

/// <summary>The purpose of a fund was changed with the grantor's consent.</summary>
public sealed record FundRedesignation(DateOnly On, string FromPurposeId, string ToPurposeId, EventId HistoryId);

/// <summary>
/// A restricted balance held by one organization for one purpose. Movements are appended; the balance is derived. A fund is
/// closed when its balance has been returned or released, or has run out.
/// </summary>
public sealed record RestrictedFund(
    RestrictedFundId Id,
    OrganizationId HolderId,
    string PurposeId,
    FundSource Source,
    OrganizationId? GrantorId,
    DateOnly CreatedOn)
{
    public IReadOnlyList<FundMovement> Movements { get; init; } = Array.Empty<FundMovement>();
    public IReadOnlyList<FundRedesignation> Redesignations { get; init; } = Array.Empty<FundRedesignation>();
    public DateOnly? ClosedOn { get; init; }

    public decimal Balance => Movements.Sum(movement => movement.Kind == FundMovementKind.Credit ? movement.Amount : -movement.Amount);
    public bool IsOpen => ClosedOn is null;
}

public enum PaymentSource { OrdinaryCash, RestrictedFund }

/// <summary>A budget expense an organization committed to and paid. Each catalog expense is paid at most once per organization.</summary>
public sealed record ExpensePayment(
    OrganizationId OrganizationId,
    string ExpenseId,
    DateOnly PaidOn,
    decimal Amount,
    PaymentSource Source,
    RestrictedFundId? FundId,
    bool OffPurpose,
    Guid TransactionId,
    EventId HistoryId);

/// <summary>
/// An irregularity a review turned up: restricted money spent off purpose. <see cref="Established"/> is true only when a member
/// who keeps accounts examined it; otherwise it is an indication the organization cannot act on.
/// </summary>
public sealed record ReviewFinding(RestrictedFundId FundId, OrganizationId HolderId, Guid TransactionId, decimal Amount, bool Established);

/// <summary>An organization's internal review of the restricted money it holds or granted.</summary>
public sealed record FinancialReview(
    FinancialReviewId Id,
    OrganizationId ReviewerId,
    DateOnly On,
    CharacterId? TreasurerId,
    IReadOnlyList<ReviewFinding> Findings,
    EventId HistoryId)
{
    public const int CooldownDays = 28;
    public ReviewMandate? Mandate { get; init; }
}

/// <summary>Two completed accounts shifts underwrite just one restricted review.</summary>
public sealed record ReviewMandate(OrganizationId Owner, CharacterId Chair, CharacterId Clerk, DateOnly On,
    EventId First, DateOnly Started, EventId Second, DateOnly Finished)
{
    public Guid[] Sources() => [Owner.Value, Chair.Value, Clerk.Value, First.Value, Second.Value];

    public static IEnumerable<ReviewMandate> Pairs(WorldState world, OrganizationId owner, CharacterId chair,
        DateOnly today, IReadOnlySet<EventId> used)
    {
        var shifts = EventTeam.Credits(world, owner, today)
            .Where(s => s.Job.Task == CrewTask.Accounts && !used.Contains(s.Report) &&
                today.DayNumber - s.Meeting.EventDate.DayNumber is >= 1 and <= 365)
            .OrderByDescending(s => s.Meeting.EventDate).ThenBy(s => s.Report.Value);
        foreach (var group in shifts.GroupBy(s => s.Job.Worker))
        {
            var second = group.First();
            var first = group.FirstOrDefault(s => second.Meeting.EventDate.DayNumber - s.Meeting.EventDate.DayNumber >= 7);
            if (first != null && group.Key != chair)
                yield return new(owner, chair, group.Key, today, first.Report, first.Meeting.EventDate,
                    second.Report, second.Meeting.EventDate);
        }
    }
}
