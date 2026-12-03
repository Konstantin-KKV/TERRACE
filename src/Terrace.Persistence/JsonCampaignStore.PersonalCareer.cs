using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void LoadPersonalCareer(CampaignSnapshot snapshot, WorldState world)
    {
        if (snapshot.FormatVersion < 15 && (snapshot.PersonalCareer is not null || snapshot.PassportStamps?.Any(item => item.PersonalTripId is not null) == true))
            throw new InvalidDataException($"Format version {snapshot.FormatVersion} cannot contain a personal career.");
        if (snapshot.PersonalCareer is not { } career) return;
        var id = career.CharacterId;
        if (!world.Characters.TryGetValue(id, out var character) || !Enum.IsDefined(career.Employment)
            || career.StartedOn > world.CurrentDate || character.Age(career.StartedOn) < 16
            || career.Health is < 0 or > 100 || career.FamilySupport is < 0 or > 100 || career.Reputation is < 0 or > 100
            || career.EducationSessions is < 0 or > PersonalCareer.EducationTarget || career.Trips is null || career.Activities is null
            || career.Activities.Any(item => item is null) || career.Trips.Any(item => item is null)
            || !InstitutionRecord(world, career.StartedId, "PersonalCareerStarted", career.StartedOn, id.Value)
            || world.Transactions.Count(item => item.Category == "Personal: Starting savings" && item.Date == career.StartedOn
                && item.Amount == PersonalCareer.OpeningSavings && item.Destination == id.Value.ToString()) != 1
            || world.PersonalBalance(id) < 0)
            throw new InvalidDataException("A personal career has an invalid supporter, opening account or current circumstances.");

        var activities = new HashSet<(PersonalActionKind, DateOnly)>();
        foreach (var action in career.Activities)
        {
            if (!Enum.IsDefined(action.Kind) || !activities.Add((action.Kind, action.On)) || action.On < career.StartedOn
                || action.On > world.CurrentDate || action.Hours <= 0
                || !InstitutionRecord(world, action.RecordId, "PersonalActivity", action.On, id.Value)
                || (action.TransactionId is not null) != (action.Kind is PersonalActionKind.Family or PersonalActionKind.Study)
                || (action.TransactionId is { } payment && !PersonalDebit(world, id, action.On, payment,
                    action.Kind == PersonalActionKind.Family ? 5m : 12m)))
                throw new InvalidDataException("A personal activity has an invalid date, cost, or history record.");
        }
        if (career.EducationSessions != career.Activities.Count(item => item.Kind == PersonalActionKind.Study)
            || (career.EducationSessions == PersonalCareer.EducationTarget && !character.Skills.Contains(CharacterSkill.Logistics)))
            throw new InvalidDataException("A supporter has inconsistent education progress.");

        var trips = new HashSet<PersonalTripId>();
        var fixtures = new HashSet<FixtureId>();
        foreach (var trip in career.Trips)
        {
            var fixture = world.Fixtures.SingleOrDefault(item => item.Id == trip.FixtureId);
            if (fixture is null || trip.Id.Value == Guid.Empty || !trips.Add(trip.Id) || !fixtures.Add(trip.FixtureId)
                || trip.BookedOn < career.StartedOn || trip.BookedOn > world.CurrentDate || trip.BookedOn >= fixture.Date
                || !Enum.IsDefined(trip.Travel) || world.SupporterVenueOf(character.ClubAffinity, fixture) != trip.Venue
                || (trip.Venue == MatchdayVenue.Home) != (trip.Travel == PersonalTravel.HomeTicket)
                || trip.Hours <= 0 || trip.Cost <= 0 || !PersonalDebit(world, id, trip.BookedOn, trip.TransactionId, trip.Cost)
                || !InstitutionRecord(world, trip.BookedId, "PersonalTripBooked", trip.BookedOn, trip.Id.Value, id.Value, fixture.Id.Value, trip.TransactionId)
                || (trip.Result is not null) != (fixture.Result is not null) || (trip.OutcomeId is not null) != (trip.Result is not null)
                || (trip.Result is { } result && (!Enum.IsDefined(result) || !InstitutionRecord(world, trip.OutcomeId!.Value,
                    "PersonalTripResolved", fixture.Date, trip.Id.Value, id.Value, fixture.Id.Value))))
                throw new InvalidDataException("A personal trip has an invalid fixture, payment or attendance record.");
        }
        world.StartPersonalCareer(career);
    }

    private static bool PersonalDebit(WorldState world, CharacterId id, DateOnly on, Guid transactionId, decimal cost) =>
        world.Transactions.Any(item => item.Id == transactionId && item.Date == on && item.Amount == -cost
            && item.Source == id.Value.ToString() && item.Category.StartsWith("Personal: ", StringComparison.Ordinal));

    private static void ValidatePersonalAttendance(WorldState world)
    {
        if (world.Career is not { } career) return;
        foreach (var trip in career.Trips)
        {
            var stamp = world.PassportStamps.SingleOrDefault(item => item.CharacterId == career.CharacterId && item.FixtureId == trip.FixtureId);
            if ((trip.Result == PersonalTripResult.Attended && stamp?.PersonalTripId != trip.Id)
                || (trip.Result == PersonalTripResult.AttendedWithGroup && stamp?.PlanId is null))
                throw new InvalidDataException($"Personal trip {trip.Id.Value} lacks the corresponding passport stamp.");
        }
    }
}
