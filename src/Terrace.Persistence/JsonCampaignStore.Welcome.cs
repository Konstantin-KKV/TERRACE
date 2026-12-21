using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateWelcome(WorldState world, int version)
    {
        var trips = world.Career?.Trips.Where(t => t.Welcome != null).ToArray() ?? [];
        int expected = trips.Length + trips.Count(t => t.Welcome!.End != null);
        if (expected == 0 && version == WelcomeVersion || expected > 0 && version < WelcomeVersion ||
            world.History.Count(e => e.Type is WelcomeShift.Signup or WelcomeShift.Settlement) != expected)
            throw new InvalidDataException("Incomplete welcome desk history.");
        if (expected == 0) return;

        var index = IndexFor(world);
        var holder = world.Career!.CharacterId;
        var (At, Check) = MatchRecordOrder(world,trips);

        foreach (var t in trips)
        {
            var shift = t.Welcome!;
            int start = Check(shift.Evidence(holder,t,false));
            if (index.Fixtures[t.FixtureId] is not [{ Kind:FootballFixtureKind.Club } game] ||
                t.Travel != PersonalTravel.HomeTicket || t.Venue != MatchdayVenue.Home || t.OtherSide != null ||
                game.Date != shift.MatchDay || shift.Joined < t.BookedOn || shift.Joined >= game.Date ||
                shift.Joined > world.CurrentDate || At(t.BookedId) >= start)
                throw new InvalidDataException("Invalid volunteer ticket or date.");

            int stop = shift.End == null ? int.MaxValue : Check(shift.Evidence(holder,t,true));
            if (t.Place is { Section:HomeSection.Gallery } place &&
                At(place.Evidence(game.Id,t.BookedId,null).Id) < stop &&
                (place.Released == null || At(place.Evidence(game.Id,t.BookedId,null,true).Id) > start))
                throw new InvalidDataException("Welcome duty overlaps a separate gallery booking.");
            int outcome = t.OutcomeId is { } oid ? At(oid) : int.MaxValue;
            int stay = t.Pledge is { Alone:false } reply ? At(reply.Evidence(holder,t).Id) : int.MaxValue;
            if (shift.End is not { } end)
            {
                if (stay != int.MaxValue || t.Result != null || game.Result != null || game.Date <= world.CurrentDate)
                    throw new InvalidDataException("Unclosed welcome duty.");
                continue;
            }

            if (stop <= start || end.Day < shift.Joined || end.Day > world.CurrentDate ||
                end.Day > game.Date || start >= Math.Min(outcome,stay))
                throw new InvalidDataException("Invalid volunteer record order.");
            bool From(int pos) => pos < stop && world.History[pos].Id == end.Source && world.History[pos].Date == end.Day;
            bool valid = end.Result switch
            {
                WelcomeResult.Released => end.Source == null && end.Day < game.Date && stop < Math.Min(stay,outcome),
                WelcomeResult.Returned => end.Day < game.Date && t.Result == PersonalTripResult.Cancelled && From(outcome),
                WelcomeResult.StayedAway => end.Day < game.Date && From(stay) && stop < outcome,
                WelcomeResult.Missed => end.Day == game.Date && From(outcome) &&
                    t.Result is PersonalTripResult.HealthConflict or PersonalTripResult.TimeConflict or PersonalTripResult.AccessDenied,
                WelcomeResult.Served or WelcomeResult.Rested or WelcomeResult.ShortOfTime =>
                    end.Day == game.Date && From(outcome) && t.Result == PersonalTripResult.Attended &&
                    world.PassportStamps.Any(s => s.FixtureId == t.FixtureId && s.Date == end.Day && s.CharacterId == holder &&
                        s.PersonalTripId == t.Id && s.PlanId == null && s.HistoryId == end.Source),
                _ => false
            };
            if (!valid) throw new InvalidDataException("Volunteer outcome conflicts with the personal ticket.");
        }
    }
}
