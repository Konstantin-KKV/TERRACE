using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Terrace.Core;

/// <summary>A one-time release from members' gifts against an actual paid and attended club fixture.
/// The original invoice remains a cash outflow on its own date. No refund is due from the carrier.</summary>
public sealed record MatchGrant(OrganizationId Owner, RestrictedFundId Fund, MatchdayPlanId Plan,
    DateOnly On, decimal Available, decimal Invoice, decimal Amount, bool Away)
{
    public const string Evidence = "MatchdayGrantSettled";
    public const string Account = "Matchday reimbursement";
    public const string Prefix = "fixture/";
    public const int Days = 28;
    public string Expense => Prefix + Plan.Value.ToString("N");
    public string Purpose => Away ? "away-travel" : "local-banner";
    public string Source => Away ? "Travel donations" : "Banner donations";
    public string Text => FormattableString.Invariant($"{Source} covered {Amount:0.00} of {Invoice:0.00} after attendance. {Available-Amount:0.00} remains restricted.");

    public static bool LocalProjects(WorldState world,Organization group)
    {
        if (world.CountryOf(group.ClubId) is not { } home) return false;
        // An existing depot branch keeps its own charter even after a change of ground.
        if (world.RegionalBranches.Any(b=>b.BranchOrganizationId==group.Id && b.SiteId=="kalinovka")) return false;
        return !world.Cities.TryGetValue(DepotPlacement.Origin,out var depot) || depot.CountryId!=home.Id;
    }

    public static MatchGrant? Quote(WorldState world, RestrictedFund gifts, decimal held, MatchdayPlan booking,
        DateOnly today)
    {
        if (gifts.Source!=FundSource.Fundraising || gifts.GrantorId!=null || gifts.CreatedOn>today || held<=0 ||
            gifts.HolderId!=booking.OrganizationId || booking.Cancellation!=null || booking.Cost<=0 ||
            booking.Outcome is not {Attendance:>0} outcome || outcome.ResolvedOn>today ||
            today.DayNumber-outcome.ResolvedOn.DayNumber>=Days || booking.ConfirmedOn>=outcome.ResolvedOn ||
            !world.Organizations.TryGetValue(gifts.HolderId,out var owner) || !LocalProjects(world,owner)) return null;
        var away=booking.Venue==MatchdayVenue.Away;
        if (!away && booking.OptionId!="home-banner") return null;
        var claim=new MatchGrant(owner.Id,gifts.Id,booking.Id,today,held,booking.Cost,Math.Min(held,booking.Cost),away);
        if (claim.Purpose!=gifts.PurposeId) return null;
        var fixture=world.Fixtures.FirstOrDefault(f=>f.Id==booking.FixtureId);
        if (fixture?.Result==null || fixture.Kind==FootballFixtureKind.NationalFriendly || fixture.Date!=outcome.ResolvedOn ||
            (away ? fixture.AwayClubId : fixture.HomeClubId)!=owner.ClubId) return null;
        var account=owner.Id.Value.ToString();
        var category=away?"Away travel":"Matchday preparation";
        return world.Transactions.Any(t=>t.Id==booking.TransactionId && t.Source==account && t.Amount==-booking.Cost &&
            t.Category==category && t.Date==booking.ConfirmedOn) ? claim : null;
    }

    // Bind the receipt to the invoice, the actual outcome, the available fund and the transfer date.
    public Guid[] References(MatchdayPlan booking,Guid release)
    {
        var proof=string.Join("/",Owner.Value,Fund.Value,Plan.Value,booking.TransactionId,booking.Outcome!.HistoryId.Value,
            On.DayNumber.ToString(CultureInfo.InvariantCulture),Text,release);
        var seal=new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(proof)).AsSpan(0,16));
        return [Owner.Value,Fund.Value,Plan.Value,booking.FixtureId.Value,booking.TransactionId,
            booking.Outcome.HistoryId.Value,release,seal];
    }
}
