using Terrace.Core;

namespace Terrace.Simulation;

public static class PilotWorldGeography
{
    public static readonly CountryId DomesticCountry = new(Guid.Parse("71000000-0000-0000-0000-000000000001"));
    public static readonly CountryId Norhaven = HarbourLease.Norhaven;
    public static readonly ClubId NorthportClub = HarbourLease.Northport;
    public static readonly ClubId DomesticSelect = NationsCup.Domestic;
    public static readonly ClubId NorhavenSelect = NationsCup.Norhaven;
    public static readonly OrganizationId NorthportAssembly = HarbourLease.Assembly;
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
    decimal Cost, int TravelDays, string? UnavailableReason)
{
    /// <summary>Organizer-side trust gain toward the partner if the group actually attends; an empty stand earns nothing.</summary>
    public int ExpectedTrustGain { get; init; }
    public int ExpectedPartnerTrustGain { get; init; }

    /// <summary>Nominal planning days from the current date; <see cref="Date"/> is the actual calendar date after clashes.</summary>
    public int BookingLeadDays { get; init; }
    public CoastAgreement? TravelPermit { get; init; }
    public CoastHold? Hold { get; init; }
}

public sealed partial class CampaignSimulator
{
    public IReadOnlyList<InternationalProgram> InternationalProgramsOf(OrganizationId organizationId)
    {
        GetOrganization(organizationId);
        return _world.InternationalPrograms.Where(item => item.OrganizerId == organizationId || item.PartnerId == organizationId).ToList();
    }

    public InternationalProgramOption PreviewInternationalProgram(OrganizationId organizationId, InternationalProgramKind kind,
        OrganizationId? partner = null) => PreviewInternationalProgram(organizationId, kind, partner, autonomous: false);

    private InternationalProgramOption PreviewInternationalProgram(OrganizationId organizationId, InternationalProgramKind kind,
        OrganizationId? partner, bool autonomous)
    {
        var organization = GetOrganization(organizationId);
        if (kind is not (InternationalProgramKind.VisitAbroad or InternationalProgramKind.HostExchange or InternationalProgramKind.NationalMatch))
            throw new ArgumentOutOfRangeException(nameof(kind));
        if(_world.RegisterFor(organization.ClubId)!=null)
            return new InternationalProgramOption(kind,"No club invitation",string.Empty,_world.CurrentDate,0,0,
                "The pilot exchange invitation is for domestic associations.");
        var city = _world.Clubs[organization.ClubId].City;
        var expanded = InternationalExchangeCatalogue.IsExpanded(_world);
        var national = kind == InternationalProgramKind.NationalMatch;
        // Reverse route: a Veyland group visits or hosts an existing domestic group on the Breakwater schedule.
        var reverse = !national && IsForeignLeagueExchangeOrganizer(organization);
        var chosen = ChosenExchangePartner(organization, kind, partner);
        var breakwater = !national && chosen == InternationalExchangeCatalogue.BreakwaterUnion;
        var counterpart = national ? null : ExchangePartnersOf(organization).FirstOrDefault(item => item.Id == chosen);
        string? partnerReason = null;
        if (national && partner is not null) partnerReason = "The national friendly does not take an exchange partner.";
        else if (!national && counterpart is null)
            partnerReason = "That exchange partner is not available to this organization.";
        // The domestic group on a valid reverse route; null on every classic route.
        var domestic = reverse && partnerReason is null ? counterpart : null;

        var successor = !national && counterpart != null && _world.IsSuccessorGroup(chosen);
        string label, destination;
        int lead, travel;
        decimal cost;
        if ((breakwater || domestic is not null) && partnerReason is null && counterpart is not null)
        {
            // Breakwater schedule. Reverse routes name the actual host city and country; classic Breakwater hosting keeps its text.
            var home = domestic is not null && ClubPlace(organization.ClubId) is { } place ? $"{place.City}, {place.Country}" : $"{city}, Russia";
            (label, destination, lead, cost, travel) = kind == InternationalProgramKind.VisitAbroad
                ? ($"Visit {counterpart.Name}", $"{counterpart.City}, {counterpart.Country}", 15, 95m, BreakwaterVisitBookingDays)
                : ($"Host {counterpart.Name}", home, 11, 55m, 0);
        }
        else
        {
            (label, destination, lead, cost) = kind switch
            {
                InternationalProgramKind.VisitAbroad => ("Visit Northport Stand Assembly", "Northport, Norhaven", 10, 60m),
                InternationalProgramKind.HostExchange => ("Host Northport Stand Assembly", $"{city}, Russia", 8, 40m),
                _ => ("Organize at the national friendly", "Common Field, Moscow", 7, 25m)
            };
            travel = kind == InternationalProgramKind.VisitAbroad ? NorthportVisitBookingDays : 0;
        }
        if (successor)
        {
            label = kind == InternationalProgramKind.VisitAbroad ? $"Visit {counterpart!.Name}" : $"Host {counterpart!.Name}";
            if (kind == InternationalProgramKind.VisitAbroad) destination = $"{counterpart!.City}, {counterpart.Country}";
        }
        if (_world.CountryOf(organization.ClubId)?.SimulatedEconomy is { } regionalPrices)
            cost = regionalPrices.Quote(cost, transport: kind == InternationalProgramKind.VisitAbroad);
        var coast = !national && _world.IsHarbourPartner(chosen) ? _world.CoastOn(_world.CurrentDate) : null;
        if (coast != null)
        {
            cost += coast.Fee(kind);
            lead += coast.Processing(kind);
        }
        // The national friendly keeps the classic calendar, which also steps around Northport fixtures.
        var partnerClub = successor ? _world.Organizations[counterpart!.Id].ClubId
            : domestic is not null ? _world.Organizations[domestic.Id].ClubId
            : breakwater && partnerReason is null ? InternationalExchangeCatalogue.BreakwaterClub : PilotWorldGeography.NorthportClub;
        // Reverse routes also step around the domestic counterpart's own community events.
        var calendarPartner = successor ? counterpart!.Id : domestic?.Id;

        var day = (long)_world.CurrentDate.DayNumber + lead;
        while (day <= DateOnly.MaxValue.DayNumber && (_world.Fixtures.Any(fixture => fixture.Date.DayNumber == day
                && (fixture.HomeClubId == organization.ClubId || fixture.AwayClubId == organization.ClubId
                    || fixture.HomeClubId == partnerClub || fixture.AwayClubId == partnerClub
                    || fixture.Kind == FootballFixtureKind.NationalFriendly))
            || _world.CommunityEvents.Any(item => (item.OrganizationId == organizationId || item.OrganizationId == calendarPartner)
                && item.EventDate.DayNumber == day)))
            day++;
        var date = DateOnly.FromDayNumber((int)Math.Min(day, DateOnly.MaxValue.DayNumber));
        // The invitation is costed today. The rail deadline must also respect
        // changes announced for the final fixture date after calendar clashes.
        var permit = coast != null && kind == InternationalProgramKind.VisitAbroad
            ? _world.CoastPermitSource(_world.CurrentDate,date) : null;
        if (permit != null) travel = Math.Max(travel,CoastAgreement.PermitDays);
        var sameKind = _world.InternationalPrograms.Where(program => program.OrganizerId == organizationId && program.Kind == kind).ToList();
        var yearly = (expanded || coast != null || successor) && !national;
        var noun = kind == InternationalProgramKind.VisitAbroad ? "visit abroad" : "hosted exchange";

        string? reason = null;
        CoastHold? hold = null;
        if (autonomous ? !CanSimulateMembershipFor(organization) : !IsPlayerControlled(organizationId)) reason = OnlySelected;
        else if (!reverse && !IsDomesticExchangeOrganizer(organization)) reason = "The pilot exchange invitation is for domestic associations.";
        else if (partnerReason is not null) reason = partnerReason;
        else if (!national && chosen==PilotWorldGeography.NorthportAssembly &&
            _world.NorthportLease is {Ruling:null or {Renewed:false}} lease)
            reason=lease.Ruling==null ? LeasePending : LeaseLost;
        else if(successor && _world.NorthportLease?.Review is {} file && file.Ruling==null)
            reason=PortPaused;
        else if(successor && _world.NorthportLease?.Review is {} done && chosen==done.Terms.Short.End &&
            done.Ends(done.Terms.Short.Club,_world.CurrentDate))
            reason=PortEnded;
        else if (coast != null && _world.CoastHoldAt(_world.CurrentDate,date) is { } legal)
        {
            hold=legal;
            reason=legal.Reason;
        }
        else if (!national && _world.ClubCompetitionSuspended(organization.ClubId, date))
            reason = "The domestic federation has suspended international club licensing. National fixtures remain available.";
        else if ((domestic is not null || successor) && _world.ClubCompetitionSuspended(partnerClub, date))
            reason = "The partner club's federation has suspended international club licensing.";
        else if (day > DateOnly.MaxValue.DayNumber) reason = "There is no date available in the calendar.";
        else if (yearly && sameKind.Any(program => program.Outcome is null))
            reason = $"An earlier {noun} is still pending. It must be played before another is arranged.";
        else if (yearly && sameKind.Any(program => FixtureYearOf(program) == date.Year))
            reason = $"This organization already arranged a {noun} for {date.Year}.";
        else if (!yearly && sameKind.Count > 0)
            reason = "This organization already arranged this program.";
        else if (national && _world.InternationalPrograms.Any(program => program.Kind == kind))
            reason = "The national friendly is already on the world calendar. You can make a matchday plan for it.";
        else if (MatchdayRoster(organization).Count < 2) reason = "The exchange needs at least two active supporters.";
        else if (cost > organization.Cash) reason = $"The program costs {cost:0.00} units to arrange, before matchday preparation.";

        return new InternationalProgramOption(kind, label, destination, date, cost, travel, reason)
        {
            ExpectedTrustGain = OrganizerTrustGainFor(kind, national ? null : chosen),
            ExpectedPartnerTrustGain = PartnerTrustGainFor(kind, national ? null : chosen),
            TravelPermit = permit,
            Hold = hold,
            BookingLeadDays = lead
        };
    }

    private int FixtureYearOf(InternationalProgram program) =>
        _world.Fixtures.FirstOrDefault(fixture => fixture.Id == program.FixtureId)?.Date.Year ?? program.AgreedOn.Year;

    public InternationalProgram ArrangeInternationalProgram(OrganizationId organizationId, InternationalProgramKind kind,
        OrganizationId? partner = null)
    {
        var option = PreviewInternationalProgram(organizationId, kind, partner);
        if (option.UnavailableReason is { } reason) throw new InvalidOperationException(reason);
        return RecordInternationalProgram(organizationId, kind, partner, option);
    }

    private InternationalProgram RecordInternationalProgram(OrganizationId organizationId, InternationalProgramKind kind,
        OrganizationId? partner, InternationalProgramOption option)
    {
        var organization = GetOrganization(organizationId);
        // Resolved exactly as the preview resolved it, before any reference data is filled in.
        OrganizationId? reversePartner = kind != InternationalProgramKind.NationalMatch && IsForeignLeagueExchangeOrganizer(organization)
            ? ChosenExchangePartner(organization, kind, partner) : null;
        PilotWorldGeography.Populate(_world);
        OrganizationId? counterpart = null;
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
            ClubId partnerClub;
            if (reversePartner is { } domestic)
            {
                counterpart = domestic;
                partnerClub = GetOrganization(domestic).ClubId;
            }
            else if (partner is { } group && _world.IsSuccessorGroup(group))
            {
                counterpart = group;
                partnerClub = GetOrganization(group).ClubId;
            }
            else if (partner == InternationalExchangeCatalogue.BreakwaterUnion)
            {
                InternationalExchangeCatalogue.InviteBreakwater(_world);
                counterpart = InternationalExchangeCatalogue.BreakwaterUnion;
                partnerClub = InternationalExchangeCatalogue.BreakwaterClub;
            }
            else
            {
                PilotWorldGeography.InviteNorthport(_world);
                counterpart = PilotWorldGeography.NorthportAssembly;
                partnerClub = PilotWorldGeography.NorthportClub;
            }
            home = kind == InternationalProgramKind.VisitAbroad ? partnerClub : organization.ClubId;
            away = kind == InternationalProgramKind.VisitAbroad ? organization.ClubId : partnerClub;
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
            _world.IsHarbourPartner(counterpart) && _world.CoastOn(_world.CurrentDate) is { } terms
                ? [id.Value,organizationId.Value,fixtureId.Value,transactionId,terms.Record.Value]
                : [id.Value,organizationId.Value,fixtureId.Value,transactionId]);
        var program = new InternationalProgram(id, organizationId, counterpart, fixtureId, kind, _world.CurrentDate,
            option.Cost, transactionId, record.Id);
        _world.InternationalPrograms.Add(program);
        return program;
    }

    public const string ExchangeTravelWithdrawalHistoryType = "ExchangeTravelWithdrawal";

    private void RecordExchangeTravelWithdrawal(Organization organization, Fixture fixture)
    {
        var agreement = _world.InternationalPrograms.FirstOrDefault(program => program.FixtureId == fixture.Id);
        if (agreement?.PartnerId is not { } partner || (organization.Id != agreement.OrganizerId && organization.Id != partner))
            return;

        AddRestrictedHistory(ExchangeTravelWithdrawalHistoryType,
            FormattableString.Invariant($"{organization.Name} withdrew its group travel for {FixtureLabel(fixture)} on {fixture.Date:yyyy-MM-dd}."),
            new[] { agreement.OrganizerId, partner },
            organization.Id.Value, agreement.Id.Value, fixture.Id.Value);
    }

    private void ResolveInternationalProgram(Fixture fixture, HistoricalEvent fixtureHistory)
    {
        var index = _world.InternationalPrograms.FindIndex(program => program.FixtureId == fixture.Id && program.Outcome is null);
        if (index < 0) return;
        var program = _world.InternationalPrograms[index];
        var organizer = GetOrganization(program.OrganizerId);
        // Attendance comes only from a standing plan's outcome. Cancelled travel has no outcome and is not a standing plan, so the
        // organizer is recorded with no participants and the attendance-based trust gains below are not applied. The arrangement
        // itself was paid when it was agreed and is left as it is.
        var withdrawal = CancelledMatchdayPlanFor(organizer.Id, fixture.Id)?.Cancellation;
        var participants = withdrawal is null
            ? MatchdayPlanFor(organizer.Id, fixture.Id)?.Outcome?.Attendees.ToArray() ?? Array.Empty<CharacterId>()
            : Array.Empty<CharacterId>();
        var (ground, city) = _world.VenueOf(fixture);
        var message = participants.Length > 0
            ? $"{participants.Length} of {organizer.Name}'s supporters attended at {ground}, {city}."
            : withdrawal is not null
                ? FormattableString.Invariant(
                    $"{organizer.Name} cancelled its group travel on {withdrawal.CancelledOn:yyyy-MM-dd} and sent no participants to {ground}, {city}. The exchange arrangement stayed paid.")
                : $"{organizer.Name} sent no participants to {ground}, {city}.";
        if (program.PartnerId is { } partnerId) message += $" Exchange partner: {OrganizationNameOf(partnerId)}.";
        var related = new List<Guid> { program.Id.Value, organizer.Id.Value, fixture.Id.Value, fixtureHistory.Id.Value };
        if (withdrawal is not null) related.Add(withdrawal.HistoryId.Value);
        var record = AddHistory(_world.CurrentDate, "InternationalProgramResolved",
            $"{FixtureLabel(fixture)}. {message}", related.ToArray());
        if (participants.Length > 0 && program.PartnerId is { } counterpart)
        {
            var partner = GetOrganization(counterpart);
            ShiftOrganizationRelationship(organizer, partner, OrganizerTrustGainFor(program.Kind, counterpart), 6, 3, record.Id);
            ShiftOrganizationRelationship(partner, organizer, PartnerTrustGainFor(program.Kind, counterpart), 4, 4, record.Id);
        }
        AddMemories(participants, record, message, 4, true);
        _world.InternationalPrograms[index] = program with { Outcome = new InternationalProgramOutcome(_world.CurrentDate, participants, record.Id) };
        SettleFestival(_world.InternationalPrograms[index]);
    }
}
