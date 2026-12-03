using Terrace.Core;

namespace Terrace.Simulation;

public static class PilotWorldGeography
{
    public static readonly CountryId DomesticCountry = new(Guid.Parse("71000000-0000-0000-0000-000000000001"));
    public static readonly CountryId Norhaven = new(Guid.Parse("71000000-0000-0000-0000-000000000002"));
    public static readonly ClubId NorthportClub = new(Guid.Parse("10000000-0000-0000-0000-000000000005"));
    public static readonly ClubId DomesticSelect = new(Guid.Parse("10000000-0000-0000-0000-000000000006"));
    public static readonly ClubId NorhavenSelect = new(Guid.Parse("10000000-0000-0000-0000-000000000007"));
    public static readonly OrganizationId NorthportAssembly = new(Guid.Parse("20000000-0000-0000-0000-000000000003"));
    public static readonly CityId Kalinovka = CityIdFor(5);
    private static readonly VenueId NorthportGround = VenueIdFor(6);
    private static readonly VenueId NationalGround = VenueIdFor(7);
    private static readonly string[] DomesticCities = { "Moscow", "Saint Petersburg", "Kazan", "Yekaterinburg", "Kalinovka" };
    private static readonly string[] DomesticGrounds = { "North Bank Ground", "White Borough Oval", "River Meadow Ground", "Foundry Park" };

    private static CityId CityIdFor(int index) => new(Guid.Parse($"72000000-0000-0000-0000-{index:x12}"));
    private static VenueId VenueIdFor(int index) => new(Guid.Parse($"73000000-0000-0000-0000-{index:x12}"));
    private static ClubId DomesticClubId(int index) => new(Guid.Parse($"10000000-0000-0000-0000-{index:x12}"));

    public static bool IsDomesticPilotClub(ClubId clubId) => Enumerable.Range(1, DomesticGrounds.Length).Any(index => DomesticClubId(index) == clubId);

    public static void Populate(WorldState world)
    {
        world.Countries.TryAdd(DomesticCountry, new WorldCountry(DomesticCountry, "Russia", DataProvenance.Fictional));
        world.Countries.TryAdd(Norhaven, new WorldCountry(Norhaven, "Norhaven", DataProvenance.Fictional));
        for (var index = 1; index <= DomesticCities.Length; index++)
        {
            var city = CityIdFor(index);
            world.Cities.TryAdd(city, new WorldCity(city, DomesticCountry, DomesticCities[index - 1], DataProvenance.Fictional));
            if (index > DomesticGrounds.Length) continue;
            var ground = VenueIdFor(index);
            var clubId = DomesticClubId(index);
            var name = world.Clubs.TryGetValue(clubId, out var club) ? club.Ground ?? DomesticGrounds[index - 1] : DomesticGrounds[index - 1];
            world.Venues.TryAdd(ground, new WorldVenue(ground, city, name, DataProvenance.Fictional));
            if (club is not null && club.HomeVenueId is null) world.Clubs[clubId] = club with { HomeVenueId = ground };
        }
        var northport = CityIdFor(6);
        world.Cities.TryAdd(northport, new WorldCity(northport, Norhaven, "Northport", DataProvenance.Fictional));
        world.Venues.TryAdd(NorthportGround, new WorldVenue(NorthportGround, northport, "Harbour Field", DataProvenance.Fictional));
        world.Venues.TryAdd(NationalGround, new WorldVenue(NationalGround, CityIdFor(1), "Common Field", DataProvenance.Fictional));
    }

    public static void InviteNorthport(WorldState world)
    {
        if (world.Organizations.ContainsKey(NorthportAssembly)) return;
        world.Clubs.Add(NorthportClub, new FootballClub(NorthportClub, "Northport Athletic", "Northport")
        {
            Ground = "Harbour Field", HomeVenueId = NorthportGround, Provenance = DataProvenance.Fictional
        });
        var partner = new Organization(NorthportAssembly, "Northport Stand Assembly", NorthportClub, 520m, GovernanceKind.CollectiveCouncil)
        {
            Principles = new List<string> { "Reciprocal hospitality", "Local participation" },
            Seat = "the Harbour Field supporters' room", Provenance = DataProvenance.Fictional
        };
        var first = new CharacterId(Guid.Parse("30000000-0000-0000-0000-00000000000c"));
        var second = new CharacterId(Guid.Parse("30000000-0000-0000-0000-00000000000d"));
        world.Characters.Add(first, new Character(first, "Runa Strand", new DateOnly(1998, 2, 15), NorthportClub)
        {
            Skills = new HashSet<CharacterSkill> { CharacterSkill.Strategy }, Provenance = DataProvenance.Fictional
        });
        world.Characters.Add(second, new Character(second, "Erik Vale", new DateOnly(2002, 10, 4), NorthportClub)
        {
            Skills = new HashSet<CharacterSkill> { CharacterSkill.CulturalWork }, Provenance = DataProvenance.Fictional
        });
        partner.Members[first] = MembershipStatus.Organizer;
        partner.Members[second] = MembershipStatus.RegularMember;
        world.Organizations.Add(partner.Id, partner with { LeaderId = first });
    }

    public static void AddNationalSides(WorldState world)
    {
        world.Clubs.TryAdd(DomesticSelect, new FootballClub(DomesticSelect, "Domestic Select", "Moscow")
        {
            Ground = "Common Field", HomeVenueId = NationalGround, Provenance = DataProvenance.Fictional
        });
        world.Clubs.TryAdd(NorhavenSelect, new FootballClub(NorhavenSelect, "Norhaven Select", "Northport")
        {
            Ground = "Harbour Field", HomeVenueId = NorthportGround, Provenance = DataProvenance.Fictional
        });
    }
}

public sealed record InternationalProgramOption(InternationalProgramKind Kind, string Label, string Destination, DateOnly Date,
    decimal Cost, int TravelDays, string? UnavailableReason);

public sealed partial class CampaignSimulator
{
    public IReadOnlyList<InternationalProgram> InternationalProgramsOf(OrganizationId organizationId)
    {
        GetOrganization(organizationId);
        return _world.InternationalPrograms.Where(item => item.OrganizerId == organizationId || item.PartnerId == organizationId).ToList();
    }

    public InternationalProgramOption PreviewInternationalProgram(OrganizationId organizationId, InternationalProgramKind kind)
    {
        var organization = GetOrganization(organizationId);
        var city = _world.Clubs[organization.ClubId].City;
        var (label, destination, lead, cost) = kind switch
        {
            InternationalProgramKind.VisitAbroad => ("Visit Northport Stand Assembly", "Northport, Norhaven", 10, 60m),
            InternationalProgramKind.HostExchange => ("Host Northport Stand Assembly", $"{city}, Russia", 8, 40m),
            InternationalProgramKind.NationalMatch => ("Organize at the national friendly", "Common Field, Moscow", 7, 25m),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        var day = (long)_world.CurrentDate.DayNumber + lead;
        while (day <= DateOnly.MaxValue.DayNumber && (_world.Fixtures.Any(fixture => fixture.Date.DayNumber == day
                && (fixture.HomeClubId == organization.ClubId || fixture.AwayClubId == organization.ClubId
                    || fixture.HomeClubId == PilotWorldGeography.NorthportClub || fixture.AwayClubId == PilotWorldGeography.NorthportClub
                    || fixture.Kind == FootballFixtureKind.NationalFriendly))
            || _world.CommunityEvents.Any(item => item.OrganizationId == organizationId && item.EventDate.DayNumber == day)))
            day++;
        var date = DateOnly.FromDayNumber((int)Math.Min(day, DateOnly.MaxValue.DayNumber));

        string? reason = null;
        if (!IsPlayerControlled(organizationId)) reason = OnlySelected;
        else if (_world.CountryOf(organization.ClubId)?.Id != PilotWorldGeography.DomesticCountry
            && !PilotWorldGeography.IsDomesticPilotClub(organization.ClubId)) reason = "The pilot exchange invitation is for domestic associations.";
        else if (kind != InternationalProgramKind.NationalMatch && _world.ClubCompetitionSuspended(organization.ClubId, date))
            reason = "The domestic federation has suspended international club licensing. National fixtures remain available.";
        else if (day > DateOnly.MaxValue.DayNumber) reason = "There is no date available in the calendar.";
        else if (_world.InternationalPrograms.Any(program => program.OrganizerId == organizationId && program.Kind == kind))
            reason = "This organization already arranged this program.";
        else if (kind == InternationalProgramKind.NationalMatch && _world.InternationalPrograms.Any(program => program.Kind == kind))
            reason = "The national friendly is already on the world calendar. You can make a matchday plan for it.";
        else if (MatchdayRoster(organization).Count < 2) reason = "The exchange needs at least two active supporters.";
        else if (cost > organization.Cash) reason = $"The program costs {cost:0.00} units to arrange, before matchday preparation.";

        return new InternationalProgramOption(kind, label, destination, date, cost, kind == InternationalProgramKind.VisitAbroad ? 2 : 0, reason);
    }

    public InternationalProgram ArrangeInternationalProgram(OrganizationId organizationId, InternationalProgramKind kind)
    {
        var option = PreviewInternationalProgram(organizationId, kind);
        if (option.UnavailableReason is { } reason) throw new InvalidOperationException(reason);
        var organization = GetOrganization(organizationId);
        PilotWorldGeography.Populate(_world);
        OrganizationId? partner = null;
        ClubId home;
        ClubId away;
        if (kind == InternationalProgramKind.NationalMatch)
        {
            PilotWorldGeography.AddNationalSides(_world);
            home = PilotWorldGeography.DomesticSelect;
            away = PilotWorldGeography.NorhavenSelect;
        }
        else
        {
            PilotWorldGeography.InviteNorthport(_world);
            partner = PilotWorldGeography.NorthportAssembly;
            home = kind == InternationalProgramKind.VisitAbroad ? PilotWorldGeography.NorthportClub : organization.ClubId;
            away = kind == InternationalProgramKind.VisitAbroad ? organization.ClubId : PilotWorldGeography.NorthportClub;
        }

        var fixtureId = new FixtureId(_world.NextDeterministicGuid());
        var fixture = new Fixture(fixtureId, home, away, option.Date)
        {
            Kind = kind == InternationalProgramKind.NationalMatch ? FootballFixtureKind.NationalFriendly : FootballFixtureKind.InternationalClubFriendly,
            VenueId = _world.Clubs[home].HomeVenueId,
            Provenance = DataProvenance.Simulated
        };
        var id = new InternationalProgramId(_world.NextDeterministicGuid());
        var transactionId = _world.NextDeterministicGuid();
        _world.Organizations[organizationId] = organization with { Cash = organization.Cash - option.Cost };
        _world.Transactions.Add(new FinancialTransaction(transactionId, _world.CurrentDate, -option.Cost, organizationId.Value.ToString(),
            option.Label, "International program"));
        _world.Fixtures.Add(fixture);
        var record = AddHistory(_world.CurrentDate, "InternationalProgramAgreed",
            $"{organization.Name} arranged {option.Label.ToLowerInvariant()} in {option.Destination} on {option.Date:yyyy-MM-dd}. "
            + "Matchday attendance requires a separate plan.",
            id.Value, organizationId.Value, fixtureId.Value, transactionId);
        var program = new InternationalProgram(id, organizationId, partner, fixtureId, kind, _world.CurrentDate,
            option.Cost, transactionId, record.Id);
        _world.InternationalPrograms.Add(program);
        return program;
    }

    private void ResolveInternationalProgram(Fixture fixture, HistoricalEvent fixtureHistory)
    {
        var index = _world.InternationalPrograms.FindIndex(program => program.FixtureId == fixture.Id && program.Outcome is null);
        if (index < 0) return;
        var program = _world.InternationalPrograms[index];
        var organizer = GetOrganization(program.OrganizerId);
        var participants = MatchdayPlanFor(organizer.Id, fixture.Id)?.Outcome?.Attendees.ToArray() ?? Array.Empty<CharacterId>();
        var (ground, city) = _world.VenueOf(fixture);
        var message = participants.Length > 0
            ? $"{participants.Length} of {organizer.Name}'s supporters attended at {ground}, {city}."
            : $"{organizer.Name} sent no participants to {ground}, {city}.";
        if (program.PartnerId is { } partnerId) message += $" Exchange partner: {OrganizationNameOf(partnerId)}.";
        var record = AddHistory(_world.CurrentDate, "InternationalProgramResolved",
            $"{FixtureLabel(fixture)}. {message}", program.Id.Value, organizer.Id.Value, fixture.Id.Value, fixtureHistory.Id.Value);
        if (participants.Length > 0 && program.PartnerId is { } counterpart)
        {
            var partner = GetOrganization(counterpart);
            ShiftOrganizationRelationship(organizer, partner, 5, 6, 3, record.Id);
            ShiftOrganizationRelationship(partner, organizer, 6, 4, 4, record.Id);
        }
        AddMemories(participants, record, message, 4, true);
        _world.InternationalPrograms[index] = program with { Outcome = new InternationalProgramOutcome(_world.CurrentDate, participants, record.Id) };
    }
}
