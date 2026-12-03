using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>A foreign supporter organization a domestic group may visit or host in a club exchange.</summary>
public sealed record InternationalExchangePartner(OrganizationId Id, string Name, string City, string Country);

/// <summary>
/// Stable identifiers for the second exchange circuit (Breakwater, Veyland). The country, city, venue and club are seeded by the
/// content pack in new two-division campaigns; the supporters' union and its three fictional supporters are created lazily on the
/// first valid booking, like <see cref="PilotWorldGeography.InviteNorthport"/>.
/// </summary>
public static class InternationalExchangeCatalogue
{
    public static readonly CountryId VeylandCountry = new(Guid.Parse("71000000-0000-0001-0000-000000000001"));
    public static readonly CityId BreakwaterCity = new(Guid.Parse("72000000-0000-0001-0000-000000000001"));
    public static readonly VenueId BreakwaterVenue = new(Guid.Parse("73000000-0000-0001-0000-000000000001"));
    public static readonly ClubId BreakwaterClub = new(Guid.Parse("10000000-0000-0001-0000-000000000001"));
    public static readonly OrganizationId BreakwaterUnion = new(Guid.Parse("20000000-0000-0002-0000-000000000001"));
    public const string BreakwaterUnionName = "Breakwater Supporters' Union";
    public const string NorthportAssemblyName = "Northport Stand Assembly";

    private static readonly CharacterId[] BreakwaterSupporters =
    {
        new(Guid.Parse("30000000-0000-0002-0000-000000000001")),
        new(Guid.Parse("30000000-0000-0002-0000-000000000002")),
        new(Guid.Parse("30000000-0000-0002-0000-000000000003"))
    };

    /// <summary>True when the seeded Veyland/Breakwater country, city, venue and club are present and consistent.</summary>
    public static bool IsSeeded(WorldState world) =>
        world.Countries.ContainsKey(VeylandCountry) && VeylandCountry != PilotWorldGeography.DomesticCountry
        && world.Cities.TryGetValue(BreakwaterCity, out var city) && city.CountryId == VeylandCountry
        && world.Venues.TryGetValue(BreakwaterVenue, out var venue) && venue.CityId == BreakwaterCity
        && world.Clubs.TryGetValue(BreakwaterClub, out var club) && club.HomeVenueId == BreakwaterVenue;

    /// <summary>Expanded exchange mode: a two-division campaign that carries the seeded Breakwater catalogue.</summary>
    public static bool IsExpanded(WorldState world) => PilotPyramid.IsEnrolled(world) && IsSeeded(world);

    /// <summary>
    /// True when the union already exists for the Breakwater club, or when none of its identifiers is taken so that it can be
    /// created without overwriting anything.
    /// </summary>
    public static bool UnionCanTakePart(WorldState world) =>
        world.Organizations.TryGetValue(BreakwaterUnion, out var union)
            ? union.ClubId == BreakwaterClub
            : BreakwaterSupporters.All(id => !world.Characters.ContainsKey(id));

    public static InternationalExchangePartner? BreakwaterPartner(WorldState world)
    {
        if (!IsExpanded(world) || !UnionCanTakePart(world)) return null;
        var city = world.Cities[BreakwaterCity];
        var country = world.Countries[VeylandCountry];
        return new InternationalExchangePartner(BreakwaterUnion, BreakwaterUnionName, city.Name, country.Name);
    }

    public static void InviteBreakwater(WorldState world)
    {
        if (world.Organizations.ContainsKey(BreakwaterUnion)) return;
        var union = new Organization(BreakwaterUnion, BreakwaterUnionName, BreakwaterClub, 480m, GovernanceKind.Democratic)
        {
            Principles = new List<string> { "Reciprocal hospitality", "Mutual support" },
            Seat = "a net loft above the Harbour Steps terrace", Provenance = DataProvenance.Fictional
        };
        var supporters = new[]
        {
            (Name: "Maren Holloway", Born: new DateOnly(1991, 5, 12), Status: MembershipStatus.Organizer, Skill: CharacterSkill.Logistics),
            (Name: "Tobias Wren", Born: new DateOnly(1986, 9, 3), Status: MembershipStatus.ActiveMember, Skill: CharacterSkill.CommunityWork),
            (Name: "Ilse Brandvik", Born: new DateOnly(2003, 1, 27), Status: MembershipStatus.RegularMember, Skill: CharacterSkill.CulturalWork)
        };
        for (var index = 0; index < supporters.Length; index++)
        {
            var id = BreakwaterSupporters[index];
            var supporter = supporters[index];
            world.Characters.Add(id, new Character(id, supporter.Name, supporter.Born, BreakwaterClub)
            {
                Skills = new HashSet<CharacterSkill> { supporter.Skill }, Provenance = DataProvenance.Fictional
            });
            union.Members[id] = supporter.Status;
        }
        world.Organizations.Add(union.Id, union with { LeaderId = BreakwaterSupporters[0] });
    }
}

public sealed partial class CampaignSimulator
{
    /// <summary>
    /// Exchange partners the organizer may name when previewing or arranging a visit or hosted exchange. Northport is always
    /// listed (classic behaviour); Breakwater joins it for domestic groups in expanded two-division campaigns with the seeded
    /// catalogue. Eligibility of the organizer itself is still reported by <see cref="PreviewInternationalProgram"/>.
    /// </summary>
    public IReadOnlyList<InternationalExchangePartner> InternationalExchangePartners(OrganizationId organizer)
    {
        var organization = GetOrganization(organizer);
        var partners = new List<InternationalExchangePartner>();
        if (organizer != PilotWorldGeography.NorthportAssembly)
            partners.Add(new InternationalExchangePartner(PilotWorldGeography.NorthportAssembly,
                InternationalExchangeCatalogue.NorthportAssemblyName, "Northport", "Norhaven"));
        if (organizer != InternationalExchangeCatalogue.BreakwaterUnion && IsDomesticExchangeOrganizer(organization)
            && InternationalExchangeCatalogue.BreakwaterPartner(_world) is { } breakwater)
            partners.Add(breakwater);
        return partners;
    }

    /// <summary>
    /// Minimum matchday booking lead for the organizer's own registered visit abroad: 2 days for Northport, 4 days for
    /// Breakwater in expanded mode; zero for any other fixture, organization or program.
    /// </summary>
    public int InternationalVisitBookingDays(FixtureId fixtureId, OrganizationId organizationId)
    {
        var program = _world.InternationalPrograms.FirstOrDefault(item => item.FixtureId == fixtureId
            && item.OrganizerId == organizationId && item.Kind == InternationalProgramKind.VisitAbroad);
        if (program?.PartnerId is not { } partner) return 0;
        if (partner == PilotWorldGeography.NorthportAssembly) return NorthportVisitBookingDays;
        return partner == InternationalExchangeCatalogue.BreakwaterUnion && InternationalExchangeCatalogue.IsExpanded(_world)
            ? BreakwaterVisitBookingDays : 0;
    }

    private const int NorthportVisitBookingDays = 2;
    private const int BreakwaterVisitBookingDays = 4;
    private const int NorthportOrganizerTrustGain = 5;
    private const int BreakwaterOrganizerTrustGain = 10;

    private bool IsDomesticExchangeOrganizer(Organization organization) =>
        _world.CountryOf(organization.ClubId)?.Id == PilotWorldGeography.DomesticCountry
        || PilotWorldGeography.IsDomesticPilotClub(organization.ClubId);

    private static int OrganizerTrustGainFor(InternationalProgramKind kind, OrganizationId? partner) =>
        partner == InternationalExchangeCatalogue.BreakwaterUnion
            ? kind == InternationalProgramKind.HostExchange ? 7 : BreakwaterOrganizerTrustGain
        : partner is null ? 0 : NorthportOrganizerTrustGain;

    private int PartnerTrustGainFor(InternationalProgramKind kind, OrganizationId? partner)
    {
        if (partner is null) return 0;
        if (kind != InternationalProgramKind.HostExchange || !InternationalExchangeCatalogue.IsExpanded(_world)) return 6;
        return partner == InternationalExchangeCatalogue.BreakwaterUnion ? 9 : 7;
    }
}
