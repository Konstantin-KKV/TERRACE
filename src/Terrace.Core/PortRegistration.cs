namespace Terrace.Core;

public enum HarbourClaim { Dockers, Printers }

/// <summary>Two public bids in the fictional port. The association issues a new
/// registration for friendlies. Neither bid transfers an existing identity.</summary>
public sealed record HarbourBid(HarbourClaim Claim, string ClubName, string End, string Field,
    GovernanceKind Rules, string Principle, decimal Fee, string Convenor, string Steward)
{
    public static readonly HarbourBid Dockers = new(HarbourClaim.Dockers, "Tideway Athletic", "Quay Members",
        "Tideway Ground", GovernanceKind.Democratic, "One member, one vote", 60m, "Liv Larsen", "Jon Holm");
    public static readonly HarbourBid Printers = new(HarbourClaim.Printers, "Northport Printworks", "Ink End",
        "Press Yard", GovernanceKind.CollectiveCouncil, "Passing on the matchday press", 40m, "Mira Dahl", "Eli Vik");
    public static IEnumerable<HarbourBid> Bids()
    {
        yield return Dockers;
        yield return Printers;
    }

    // Reserved pilot IDs are checked before spending and again on load. The
    // order in which the communities register cannot change their identities.
    private Guid Key(int part) => Guid.Parse($"7408b112-0000-0000-000{(int)Claim}-00000000000{part}");
    public ClubId Club => new(Key(1));
    public VenueId Venue => new(Key(2));
    public OrganizationId Group => new(Key(3));
    public CharacterId First => new(Key(4));
    public CharacterId Second => new(Key(5));

    public bool Unclaimed(WorldState world) => !world.Clubs.ContainsKey(Club) && !world.Venues.ContainsKey(Venue)
        && !world.Organizations.ContainsKey(Group) && !world.Characters.ContainsKey(First) && !world.Characters.ContainsKey(Second);
}

public sealed record PortRegistration(HarbourClaim Claim, ClubId Club, VenueId Venue, OrganizationId Group,
    CountryId Association, ClubId Predecessor, EventId Ruling, OrganizationId Sponsor, DateOnly Filed, Guid Payment, EventId Record)
{
    public const string Registered = "HarbourSuccessorRegistered", Purpose = "New club registration";
    public FinancialTransaction Fee(HarbourBid bid) => new(Payment, Filed, -bid.Fee, Sponsor.Value.ToString(),
        Association.Value.ToString(), Purpose);

    public HistoricalEvent Entry(HarbourBid bid) => new(Record, Filed, Registered, FormattableString.Invariant(
        $"{bid.End} registered {bid.ClubName} at {bid.Field} for friendlies in Norhaven. Their claim on Northport Athletic's heritage is cultural. {bid.Principle}. Filing fee {bid.Fee}."),
        [Predecessor.Value, Ruling.Value, Club.Value, Group.Value, Association.Value, Venue.Value, bid.First.Value,
            bid.Second.Value, Sponsor.Value, Payment]) {Provenance=DataProvenance.Simulated};
}

public sealed partial class WorldState
{
    public List<PortRegistration> PortRegistrations { get; } = new();
    public bool IsSuccessorGroup(OrganizationId? id) => id.HasValue && PortRegistrations.Any(c=>c.Group==id);
    public bool IsHarbourPartner(OrganizationId? id) => id==HarbourLease.Assembly || IsSuccessorGroup(id);
}
