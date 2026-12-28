using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateAwayDays(CampaignSnapshot snapshot, WorldState world)
    {
        var desk=world.Career?.AwayDays?.Any(d=>d?.Choice==AwayDayChoice.ScoreDesk)==true;
        if(desk && snapshot.FormatVersion<ScoreDeskVersion || !desk && snapshot.FormatVersion==ScoreDeskVersion)
            throw new InvalidDataException("A home score desk needs a decision.");
        var weeks = ValidateTicketShifts(world,snapshot.FormatVersion);
        var timed = world.Career?.AwayDays?.Any(day => day?.Journey != null) == true;
        if (timed && snapshot.FormatVersion < CityReservationFormatVersion ||
            !timed && snapshot.FormatVersion == CityReservationFormatVersion)
            throw new InvalidDataException("A city travel reservation does not match the save format.");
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
        var tickets = career.Trips.ToLookup(t => matches[t.FixtureId].Date);
        // Keep history positions only for returned bookings and their local replacements.
        var order = new Dictionary<EventId, int>();
        if (career.Trips.Any(PersonalRefund.Closed))
            for (int i = 0; i < world.History.Count; ++i)
            {
                var h = world.History[i];
                if ((h.Type == PersonalRefund.Evidence || h.Type.StartsWith("PersonalAway", StringComparison.Ordinal))
                    && !order.TryAdd(h.Id, i))
                    throw new InvalidDataException("A local decision or ticket return has a repeated identifier.");
            }
        var results=desk ? world.History.Where(h=>h.Type=="FixtureResult" && h.RelatedEntityIds.Count==3)
            .ToLookup(h=>h.RelatedEntityIds.First()) : null;
        var plans = world.MatchdayPlans.ToLookup(p => p.FixtureId);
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
                || day.ChosenOn < last || day.ChosenOn > world.CurrentDate
                || day.Day.DayNumber - day.ChosenOn.DayNumber is < 1 or > PersonalAwayDay.NoticeDays
                || (day.Group != null) != (day.Choice == AwayDayChoice.WithGroup)
                || day.Group is { } group && (!world.Organizations.TryGetValue(group, out var org) || org.ClubId != actor.ClubAffinity)
                || day.Choice == AwayDayChoice.StationShift && actor.Age(day.Day) < 18
                || (day.Result == null) != (day.Day > world.CurrentDate)
                || (day.Result == null) != (match.Result == null) || (day.Outcome == null) != (day.Result == null)
                || (day.Wage != null) != (day.Result == AwayDayResult.Worked))
                throw new InvalidDataException("Invalid personal away day, fixture or group.");
            last = day.ChosenOn;
            List<Guid> refs = [actor.Id.Value, day.Fixture.Value];
            if (day.Group.HasValue) refs.Add(day.Group.Value.Value);
            foreach (var ticket in tickets[day.Day])
            {
                if (!PersonalRefund.Closed(ticket) || day.Group != null || ticket.OutcomeId is not { } returned ||
                    !order.TryGetValue(returned, out int release) ||
                    !order.TryGetValue(day.Decision, out int choice) || release >= choice ||
                    world.History[release].Date > day.ChosenOn)
                    throw new InvalidDataException("A local alternative requires a prior ticket return.");
                refs.Add(returned.Value);
            }
            if (day.Journey is { } route)
            {
                if (day.Group == null || route != GroupTravelHours.For(world, actor.ClubAffinity, match))
                    throw new InvalidDataException("A group travel reservation has invalid cities or hours.");
                refs.Add(route.Origin.Value);
                refs.Add(route.Destination.Value);
            }
            if (day.Shift is { } shift)
            {
                if (day.Group == null || day.Journey == null) throw new InvalidDataException("Missing group travel for a moved shift.");
                ValidateAwayShift(world,career,day.ChosenOn,day.Decision,day.Day,day.Journey.Matchday,day.Journey.Outward > 0,shift,weeks);
                refs.Add(shift.Contract.Value);
            }
            Require(day.Decision, day.ChosenOn, day.Shift != null ? AwayShift.Evidence : PersonalAwayDay.DecisionType(day.Choice), refs);
            if (day.Result is not { } result) continue;
            refs = [actor.Id.Value, day.Fixture.Value, day.Decision.Value];
            var went = result == AwayDayResult.Travelled;
            MatchdayOutcome? allocation = null;
            foreach (var plan in plans[day.Fixture])
            {
                if (plan.Outcome is not { } roster) continue;
                var chosen = day.Group == plan.OrganizationId;
                if (chosen) allocation = roster;
                // Access restrictions can exclude an otherwise willing member.
                // Someone working or staying home never entered the seat allocation.
                if (roster.Attendees.Contains(actor.Id) && (!chosen || !went)
                    || roster.LeftBehind.Contains(actor.Id) && (!chosen || result is not (AwayDayResult.NoPlace or AwayDayResult.NoAccess)))
                    throw new InvalidDataException("Group passenger list contradicts the personal away day.");
            }
            if (stamps[day.Fixture].Count() != (went ? 1 : 0) || went && stamps[day.Fixture].Single().OrganizationId != day.Group
                || !Enum.IsDefined(result) || result == AwayDayResult.HealthConflict && day.Choice == AwayDayChoice.AtHome)
                throw new InvalidDataException("Personal result contradicts attendance or eligibility.");
            if (result==AwayDayResult.FiledScore)
            {
                if(day.Choice!=AwayDayChoice.ScoreDesk || results==null ||
                    results[day.Fixture.Value].ToArray() is not [var report] ||
                    report.Date!=day.Day || !report.RelatedEntityIds.SequenceEqual(
                        new[]{day.Fixture.Value,match.HomeClubId.Value,match.AwayClubId.Value}))
                    throw new InvalidDataException("A home score desk lost its fixture result.");
                refs.Add(report.Id.Value);
            }
            else if(day.Choice==AwayDayChoice.ScoreDesk && result!=AwayDayResult.TimeConflict)
                throw new InvalidDataException("An editor at home cannot travel or collect shift pay.");
            else if (result is AwayDayResult.Worked)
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
