using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateAmateurSport(WorldState world, int version)
    {
        bool travelling = world.Career?.Sport?.Exists(s => s?.Meet != null) == true;
        if (travelling && version < HallInvitationVersion || !travelling && version == HallInvitationVersion)
            throw new InvalidDataException("Incompatible sports invitation format.");
        bool assessed = world.Career?.Sport?.Exists(s => s?.Assessment != null) == true;
        if (assessed && version < HallAssessmentVersion || !assessed && version == HallAssessmentVersion)
            throw new InvalidDataException("Incompatible hall assessment format.");
        DateOnly? resume = null;
        bool hall = world.Career?.Sport?.Exists(s => s?.Hall != null) == true;
        if (hall && version < SportsHallVersion || !hall && version == SportsHallVersion)
            throw new InvalidDataException("Incompatible sports hall agreement format.");
        var progress = new Dictionary<CourtClass, HallProgress>();
        const string category = "Personal: " + CourtSession.Payment;
        var notes = world.History.Where(h => h.Type is CourtSession.Booked or CourtSession.Settled).ToArray();
        int fees = world.Transactions.Count(t => t.Category == category);
        if (world.Career is not { Sport: { } sessions } career)
        {
            if (version == CourtFormatVersion || notes.Length != 0 || fees != 0)
                throw new InvalidDataException("A court receipt has no registration.");
            return;
        }
        if (version < CourtFormatVersion || sessions.Count == 0)
            throw new InvalidDataException("Incompatible court register.");

        var player = world.Characters[career.CharacterId];
        var club = world.Clubs[player.ClubAffinity];
        var index = IndexFor(world);
        var sessionsByDay = new HashSet<DateOnly>();
        var charges = new HashSet<Guid>();
        var available = career.StartedOn;
        var cursor = 0;
        bool Receipt(EventId id, DateOnly on, string type, string text, Guid[] links) =>
            cursor < notes.Length && notes[cursor++].Id == id &&
            index.History[id] is [{ RestrictedTo.Count: 0 } note] && note.Type == type &&
            note.Date == on && note.Description == text && note.RelatedEntityIds.SequenceEqual(links);

        for (int i = 0; i < sessions.Count; ++i)
        {
            var s = sessions[i];
            if (s == null || s.BookedOn < available || s.BookedOn > world.CurrentDate ||
                s.Day.DayNumber - s.BookedOn.DayNumber is < 0 or >= CourtSlot.Window ||
                (s.Meet == null && s.Venue != club.HomeVenueId) || !world.Venues.ContainsKey(s.Venue) ||
                player.Age(s.Day) < CourtSlot.MinimumAge || !sessionsByDay.Add(s.Day) ||
                (s.Meet?.Slot(s.Day) ?? CourtSlot.At(s.Venue, s.Day) ?? CourtSlot.HallAt(s.Venue, s.Day)) is not { } slot || !slot.Instructor.Present || slot.Taken >= slot.Places ||
                s.Rate is <= 0m or > 10m || slot.Fee(s.Rate) <= 0m ||
                slot.IsShift != (s.Shift != null) || s.Shift is { Volunteers: null } ||
                !slot.IsShift && s.Result == CourtResult.ParticipantUnavailable ||
                !Receipt(s.Reservation, s.BookedOn, CourtSession.Booked, CourtSession.BookingText(slot, s.Rate, s.Shift, s.Hall, s.Assessment),
                    CourtSession.BookingLinks(player.Id, s.Venue, s.Entered, s.Shift, s.Meet)))
                throw new InvalidDataException("Invalid court registration, site or schedule.");

            if (s.Meet is { } entry)
            {
                if (s.Venue != entry.Host ||
                    HallInvitation.Offer(world,player,s.BookedOn,s.Day,entry.Sport,sessions,i) != entry ||
                    s.Day.DayNumber - s.BookedOn.DayNumber < entry.LeadDays ||
                    entry.BlockedCrossing(world,s.BookedOn,s.Day) ||
                    s.Result == CourtResult.BorderClosed && !entry.ClosedOnArrival(world,s.Day) ||
                    s.Result == CourtResult.Completed && entry.ClosedOnArrival(world,s.Day) ||
                    s.Placement != (s.Result == CourtResult.Completed ? entry.Judge(world.RandomSeed,s.Day) : null))
                    throw new InvalidDataException("Invalid invitation, route or tournament standings.");
            }
            else if (s.Placement != null || s.Result == CourtResult.BorderClosed)
                throw new InvalidDataException("A placement or border decision needs an entry.");
            if (s.Day < resume)
                throw new InvalidDataException("Court activity during a sports recovery period.");
            if (s.Assessment is { } test)
            {
                var quote = HallAssessment.Quote(slot, sessions, i);
                if (quote == null || test != (s.Result == CourtResult.Completed
                        ? quote with { Decision = quote.Resolve(world.RandomSeed, slot) } : quote))
                    throw new InvalidDataException("Invalid hall assessment schedule, workload or decision.");
                resume = s.ReturnDate();
                if (resume != null && career.CityVisits?.Any(v =>
                        v.Activity == CityActivity.Training && v.On >= s.Day && v.On < resume) == true)
                    throw new InvalidDataException("A city workout overlaps an assessment recovery period.");
            }
            if (slot.IsHall != (s.Hall != null))
                throw new InvalidDataException("Missing or unexpected hall consent.");
            if (s.Hall is { } agreement)
            {
                var prior = progress.GetValueOrDefault(slot.Class);
                if (agreement != prior.TermsFor(slot) || slot.ReturningOnly && prior.Visits < HallAgreement.RequiredVisits)
                    throw new InvalidDataException("Hall category, coach or skill credit disagrees with earlier attendance.");
                if (s.Result == CourtResult.Completed)
                    progress[slot.Class] = prior.Attend(agreement, s.Day);
            }

            if (slot.IsCup != (s.Entered != null) || (slot.IsCup && s.Result == CourtResult.Completed) != (s.Round != null) ||
                s.Round is { Partners: null } || !slot.IsCup && s.Result is CourtResult.TeamUnavailable or CourtResult.Weather)
                throw new InvalidDataException("A cup result needs a genuine entry and a played round.");

            if (s.Result == null)
            {
                if (i != sessions.Count - 1 || s.Day <= world.CurrentDate || s.ClosedOn != null || s.Record != null || s.Charge != null)
                    throw new InvalidDataException("Only a single future court booking can remain open.");
                continue;
            }

            var result = s.Result.Value;
            if (!Enum.IsDefined(result) || s.ClosedOn is not { } closed || closed < s.BookedOn || closed > world.CurrentDate ||
                (result == CourtResult.Withdrawn ? closed >= s.Day : closed != s.Day) ||
                s.Record is not { } record || !Receipt(record, closed, CourtSession.Settled, s.OutcomeText(), s.References(player.Id)) ||
                (result == CourtResult.Completed) != s.Charge.HasValue)
                throw new InvalidDataException("Invalid court result, date or participant evidence.");
            available = closed;
            if (s.Charge is { } id && (!charges.Add(id) || index.Transactions[id] is not [var charge] ||
                charge.Category != category || charge.Date != s.Day || charge.Source != player.Id.Value.ToString() ||
                charge.Amount != -slot.Fee(s.Rate) || charge.Destination != CourtSession.Payment))
                throw new InvalidDataException("Invalid or duplicate court fee.");
        }
        if (cursor != notes.Length || charges.Count != fees)
            throw new InvalidDataException("Unattached court history or charges.");

        // All session shapes and links are now known to be safe. Reconstruct the bracket from
        // earlier records, never from the current date or a player's current condition.
        foreach (var s in sessions.Where(s => s.Shift != null))
            ValidateCourtVolunteer(world, career, player, s);
        foreach (var s in sessions.Where(s => s.Entered != null))
        {
            var slot = s.Slot();
            bool Resident(CharacterId id) => id != player.Id && world.Characters.TryGetValue(id, out var partner) &&
                partner.ClubAffinity == player.ClubAffinity && CupPartners.Available(partner, s.Day);
            bool Valid(CupPartners team) => team.First != team.Second && Resident(team.First) && Resident(team.Second);
            bool weather = LocalCupRound.ClosedByWeather(world.RandomSeed, slot);
            var qualifier = career.Qualifier(s.Day);
            var entered = career.Conditioning(player, s.BookedOn == s.Day ? s.Day.AddDays(-1) : s.BookedOn);
            if (!Valid(s.Entered!) || entered.FootballClasses < LocalCupRound.RequiredClasses ||
                entered.FootballSkill < LocalCupRound.RequiredSkill ||
                slot.Class == CourtClass.CupPlaces && (qualifier == null || qualifier.Day > s.BookedOn) ||
                s.Result == CourtResult.Weather && !weather || weather && s.Round != null)
                throw new InvalidDataException("Invalid cup eligibility, entry or weather closure.");
            if (s.Round is { } round && (!Valid(round.Partners) ||
                round != LocalCupRound.Play(world.RandomSeed, slot, career.Conditioning(player, s.Day.AddDays(-1)),
                    round.Partners, qualifier?.Round)))
                throw new InvalidDataException("The saved cup scores and seeding disagree.");
        }
    }
}
