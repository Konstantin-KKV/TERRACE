using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void LoadGeography(CampaignSnapshot snapshot, WorldState world)
    {
        if (snapshot.FormatVersion < 12 && (snapshot.Countries is { Count: > 0 } || snapshot.Cities is { Count: > 0 }
                || snapshot.Venues is { Count: > 0 } || snapshot.InternationalPrograms is { Count: > 0 }
                || snapshot.Clubs.Any(item => item.HomeVenueId is not null)
                || snapshot.Fixtures.Any(item => item.Kind != FootballFixtureKind.Club || item.VenueId is not null)
                || snapshot.PassportStamps?.Any(item => item.Country is not null) == true))
            throw new InvalidDataException($"Format version {snapshot.FormatVersion} cannot contain geographic references or international programs.");

        foreach (var country in snapshot.Countries ?? [])
        {
            var id = new CountryId(country.Id);
            if (country.SimulatedEconomy is { } rates && (snapshot.FormatVersion < RegionalEconomyFormatVersion || !rates.IsValidBaseline()))
                throw new InvalidDataException($"Country {country.Id} has unsupported simulated economic rates.");
            var restored = new WorldCountry(id, country.Name, country.Provenance) { SimulatedEconomy = country.SimulatedEconomy };
            if (string.IsNullOrWhiteSpace(country.Name) || !world.Countries.TryAdd(id, restored))
                throw new InvalidDataException($"Country {country.Id} is incomplete or duplicated.");
        }
        foreach (var city in snapshot.Cities ?? [])
        {
            var country = new CountryId(city.CountryId);
            var id = new CityId(city.Id);
            if (string.IsNullOrWhiteSpace(city.Name) || !world.Countries.ContainsKey(country)
                || !world.Cities.TryAdd(id, new WorldCity(id, country, city.Name, city.Provenance)))
                throw new InvalidDataException($"City {city.Id} is incomplete, duplicated, or refers to a missing country.");
        }
        foreach (var venue in snapshot.Venues ?? [])
        {
            var city = new CityId(venue.CityId);
            var id = new VenueId(venue.Id);
            if (string.IsNullOrWhiteSpace(venue.Name) || !world.Cities.ContainsKey(city)
                || !world.Venues.TryAdd(id, new WorldVenue(id, city, venue.Name, venue.Provenance)))
                throw new InvalidDataException($"Venue {venue.Id} is incomplete, duplicated, or refers to a missing city.");
        }
    }

    private static InternationalProgramSnapshot ToInternationalSnapshot(InternationalProgram program) =>
        new(program.Id.Value, program.OrganizerId.Value, program.PartnerId?.Value, program.FixtureId.Value, program.Kind,
            program.AgreedOn, program.Cost, program.TransactionId, program.AgreementHistoryId.Value,
            program.Outcome is { } outcome ? new InternationalOutcomeSnapshot(outcome.On,
                outcome.Participants.Select(id => id.Value).ToList(), outcome.HistoryId.Value) : null);

    private static void LoadInternationalPrograms(CampaignSnapshot snapshot, WorldState world)
    {
        foreach (var saved in snapshot.InternationalPrograms ?? [])
        {
            var organizer = new OrganizationId(saved.OrganizerId);
            OrganizationId? partner = saved.PartnerId is { } other ? new OrganizationId(other) : null;
            var fixtureId = new FixtureId(saved.FixtureId);
            var fixture = world.Fixtures.SingleOrDefault(item => item.Id == fixtureId);
            var national = saved.Kind == InternationalProgramKind.NationalMatch;
            if (!Enum.IsDefined(saved.Kind) || !world.Organizations.TryGetValue(organizer, out var group)
                || fixture is null || fixture.Date <= saved.AgreedOn || saved.Cost <= 0
                || (partner is { } id && (id == organizer || !world.Organizations.ContainsKey(id)))
                || world.InternationalPrograms.Any(program => program.Id.Value == saved.Id || program.FixtureId == fixtureId
                    || program.TransactionId == saved.TransactionId
                    || (program.OrganizerId == organizer && program.Kind == saved.Kind
                        && (national || snapshot.FormatVersion < YearlyExchangeFormatVersion
                            || world.Fixtures.First(item => item.Id == program.FixtureId).Date.Year == fixture.Date.Year
                            || program.Outcome is null && saved.Outcome is null))))
                throw new InvalidDataException($"International program {saved.Id} has duplicate or invalid participants, dates, or fixture.");

            var expectedVenue = saved.Kind == InternationalProgramKind.VisitAbroad ? MatchdayVenue.Away : MatchdayVenue.Home;
            if ((national ? FootballFixtureKind.NationalFriendly : FootballFixtureKind.InternationalClubFriendly) != fixture.Kind
                || (partner is null) != national || world.SupporterVenueOf(group, fixture) != expectedVenue
                || (partner is { } partnerId && world.SupporterVenueOf(world.Organizations[partnerId], fixture)
                    != (expectedVenue == MatchdayVenue.Home ? MatchdayVenue.Away : MatchdayVenue.Home))
                || !world.Transactions.Any(item => item.Id == saved.TransactionId && item.Source == saved.OrganizerId.ToString()
                    && item.Amount == -saved.Cost && item.Date == saved.AgreedOn)
                || !world.History.Any(item => item.Id.Value == saved.AgreementHistoryId && item.Type == "InternationalProgramAgreed"))
                throw new InvalidDataException($"International program {saved.Id} lacks its fixture, partnership, or payment.");

            if ((fixture.Result is null) != (saved.Outcome is null))
                throw new InvalidDataException($"International program {saved.Id} must resolve when the fixture is played.");
            InternationalProgramOutcome? outcome = null;
            if (saved.Outcome is { } result)
            {
                var attendance = world.MatchdayPlans.SingleOrDefault(item => item.OrganizationId == organizer && item.FixtureId == fixtureId)?.Outcome;
                var actual = attendance?.Attendees.Select(id => id.Value) ?? Enumerable.Empty<Guid>();
                if (result.Participants is null || !actual.SequenceEqual(result.Participants) || result.On != fixture.Date
                    || !world.History.Any(item => item.Id.Value == result.HistoryId && item.Type == "InternationalProgramResolved"))
                    throw new InvalidDataException($"International program {saved.Id} has no matching attendance or record.");
                outcome = new InternationalProgramOutcome(result.On, result.Participants.Select(id => new CharacterId(id)).ToList(), new EventId(result.HistoryId));
            }

            world.InternationalPrograms.Add(new InternationalProgram(new InternationalProgramId(saved.Id), organizer, partner, fixtureId,
                saved.Kind, saved.AgreedOn, saved.Cost, saved.TransactionId, new EventId(saved.AgreementHistoryId)) { Outcome = outcome });
        }
    }

    private sealed record CountrySnapshot(Guid Id, string Name, DataProvenance Provenance,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] EconomyRates? SimulatedEconomy = null);
    private sealed record CitySnapshot(Guid Id, Guid CountryId, string Name, DataProvenance Provenance);
    private sealed record VenueSnapshot(Guid Id, Guid CityId, string Name, DataProvenance Provenance);
    private sealed record InternationalProgramSnapshot(Guid Id, Guid OrganizerId, Guid? PartnerId, Guid FixtureId, InternationalProgramKind Kind,
        DateOnly AgreedOn, decimal Cost, Guid TransactionId, Guid AgreementHistoryId, InternationalOutcomeSnapshot? Outcome);
    private sealed record InternationalOutcomeSnapshot(DateOnly On, List<Guid> Participants, Guid HistoryId);
}
