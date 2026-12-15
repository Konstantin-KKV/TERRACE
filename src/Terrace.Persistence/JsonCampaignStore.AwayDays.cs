using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateAwayDays(CampaignSnapshot snapshot, WorldState world)
    {
        var records = world.History.Where(r => r.Type.StartsWith("PersonalAway", StringComparison.Ordinal)).ToArray();
        var wages = world.Transactions.Where(t => t.Category == "Personal: " + PersonalAwayDay.WageCategory).ToArray();
        if (world.Career is not { AwayDays: { Count: > 0 } days } career)
        {
            if (world.Career?.AwayDays != null || snapshot.FormatVersion == AwayDayFormatVersion || records.Length + wages.Length > 0)
                throw new InvalidDataException("Missing away day decisions.");
            return;
        }
        var actor = world.Characters[career.CharacterId];
        var used = new HashSet<DateOnly>();
        var index = IndexFor(world);
        var paid = new HashSet<Guid>();
        var links = new HashSet<EventId>();
        var stamps = world.PassportStamps.Where(s => s.CharacterId == actor.Id).ToLookup(s => s.FixtureId);
        var matches = world.Fixtures.ToDictionary(f => f.Id);
        var tickets = career.Trips.Select(t => matches[t.FixtureId].Date).ToHashSet();
        var plans = world.MatchdayPlans.ToLookup(p => (p.FixtureId, p.OrganizationId));
        var last = career.StartedOn;
        void Require(EventId id, DateOnly on, string type, List<Guid> refs)
        {
            if (id.Value == Guid.Empty || !links.Add(id) || index.History[id] is not [{ RestrictedTo.Count: 0 } record]
                || record.Date != on || record.Type != type || !record.RelatedEntityIds.SequenceEqual(refs))
                throw new InvalidDataException("Missing, repeated or misattributed private away day record.");
        }

        foreach (var day in days)
        {
            if (snapshot.FormatVersion < AwayDayFormatVersion || day is null || !Enum.IsDefined(day.Choice)
                || !matches.TryGetValue(day.Fixture, out var match) || match.Kind != FootballFixtureKind.Club
                || day.Day != match.Date || actor.ClubAffinity != match.AwayClubId || !used.Add(day.Day)
                || tickets.Contains(day.Day) || day.ChosenOn < last || day.ChosenOn > world.CurrentDate
                || day.Day.DayNumber - day.ChosenOn.DayNumber is < 1 or > PersonalAwayDay.NoticeDays
                || (day.Group != null) != (day.Choice == AwayDayChoice.WithGroup)
                || day.Group is { } group && (!world.Organizations.TryGetValue(group, out var org) || org.ClubId != actor.ClubAffinity)
                || day.Choice == AwayDayChoice.StationShift && actor.Age(day.Day) < 18
                || (day.Result == null) != (match.Result == null) || (day.Outcome == null) != (day.Result == null)
                || (day.Wage != null) != (day.Result == AwayDayResult.Worked))
                throw new InvalidDataException("Invalid personal away day, fixture or group.");
            last = day.ChosenOn;
            List<Guid> refs = [actor.Id.Value, day.Fixture.Value];
            if (day.Group.HasValue) refs.Add(day.Group.Value.Value);
            Require(day.Decision, day.ChosenOn, PersonalAwayDay.DecisionType(day.Choice), refs);
            if (day.Result is not { } result) continue;
            refs = [actor.Id.Value, day.Fixture.Value, day.Decision.Value];
            var allocation = day.Group is { } owner ? plans[(day.Fixture, owner)].SingleOrDefault()?.Outcome : null;
            var went = result == AwayDayResult.Travelled;
            if (stamps[day.Fixture].Count() != (went ? 1 : 0) || went && stamps[day.Fixture].Single().OrganizationId != day.Group
                || !Enum.IsDefined(result) || result == AwayDayResult.HealthConflict && day.Choice == AwayDayChoice.AtHome)
                throw new InvalidDataException("Personal result contradicts attendance or eligibility.");
            if (result is AwayDayResult.Worked)
            {
                if (day.Choice != AwayDayChoice.StationShift || day.Wage is not { } wage || wage == Guid.Empty || !paid.Add(wage)
                    || index.Transactions[wage] is not [{ Category: "Personal: " + PersonalAwayDay.WageCategory } transfer]
                    || transfer.Amount != PersonalAwayDay.ShiftPay(career.LogisticsCourseBefore(day.Day))
                    || transfer.Date != day.Day || transfer.Source != "Personal income" || transfer.Destination != actor.Id.Value.ToString())
                    throw new InvalidDataException("Invalid station shift receipt.");
                refs.Add(wage);
            }
            else if (result is AwayDayResult.NoPlace or AwayDayResult.Travelled)
            {
                if (allocation == null || allocation.Attendees.Count(c => c == actor.Id) != (went ? 1 : 0)
                    || allocation.LeftBehind.Count(c => c == actor.Id) != (went ? 0 : 1))
                    throw new InvalidDataException("Missing away group allocation.");
                refs.Add(allocation.HistoryId.Value);
            }
            else if (result == AwayDayResult.FamilyTime && day.Choice != AwayDayChoice.AtHome
                || result == AwayDayResult.NoTransport && (day.Group == null || allocation != null)
                || result == AwayDayResult.NoAccess && day.Group == null)
                throw new InvalidDataException("Wrong outcome for the selected away day.");
            Require(day.Outcome!.Value, day.Day, PersonalAwayDay.ResultType(result), refs);
        }
        if (links.Count != records.Length || paid.Count != wages.Length)
            throw new InvalidDataException("Unlinked away day record or payment.");
    }
}
