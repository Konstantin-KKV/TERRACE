using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateAwayStays(WorldState world,int version)
    {
        var career = world.Career;
        var trips = career?.Trips.Where(t => t.Stay != null).ToArray() ?? [];
        var receipts = world.History.Where(h => h.Type == AwayStay.Evidence).ToArray();
        if (trips.Length != receipts.Length || (trips.Length==0 ? version == AwayStayVersion : version < AwayStayVersion))
            throw new InvalidDataException("Missing overnight ticket, room receipt or save version.");
        if (career == null || trips.Length==0) return;
        var index = IndexFor(world);
        var owner = career.CharacterId;
        var occupied = new HashSet<DateOnly>();
        foreach (var (ticket,note) in trips.Zip(receipts))
        {
            var paid = ticket.BookedOn;
            var fixture = index.Fixtures[ticket.FixtureId].Single();
            var club = world.ClubAtEntry(career,paid,ticket.BookedId);
            int prior = career.Trips.Count(t => t.Venue == MatchdayVenue.Away &&
                t.Result is PersonalTripResult.Attended or PersonalTripResult.AttendedWithGroup &&
                index.Fixtures[t.FixtureId].Single().Date <= paid)
                + (career.AwayDays?.Count(d => d?.Result == AwayDayResult.Travelled && d.Day <= paid) ?? 0);
            if (ticket.OtherSide!=null || ticket.Shift!=null || ticket.Morning!=null || ticket.Passage!=null ||
                ticket.Venue != MatchdayVenue.Away || world.Characters[owner].Age(paid)<18 ||
                AwayStay.For(world,club,fixture,ticket.Travel,paid,prior>=2) is not { } stay ||
                ticket.Stay != stay || paid>stay.Deadline || ticket.Cost!=stay.Total() || ticket.Hours!=stay.Schedule.Matchday ||
                index.History[ticket.BookedId] is not [{ RestrictedTo.Count: 0 } booking] ||
                !booking.RelatedEntityIds.SequenceEqual([ticket.Id.Value,owner.Value,ticket.FixtureId.Value,
                    ticket.TransactionId,stay.Schedule.Destination.Value]))
                throw new InvalidDataException("A regional stay must match the route, both nights and paid travel.");
            var proof = stay.Entry(owner,ticket);
            if (note.Id!=proof.Id || note.Date!=paid || note.RestrictedTo is not {Count:0} ||
                note.Description!=proof.Description || note.Provenance!=proof.Provenance ||
                !note.RelatedEntityIds.SequenceEqual(proof.RelatedEntityIds) || index.History[note.Id].Count!=1)
                throw new InvalidDataException("Invalid private stay receipt.");
            if (PersonalRefund.Closed(ticket)) continue;
            foreach (var (day,_) in stay.Schedule.Stages(stay.Match))
            {
                if (!occupied.Add(day) || career.SundayBooking(day) != null ||
                    career.AwayDays?.Any(d=>d.Day==day || d.ReservedOn(day)>0)==true ||
                    career.Trips.Any(t=>t!=ticket && !PersonalRefund.Closed(t) &&
                        (index.Fixtures[t.FixtureId].Single().Date==day || t.Morning?.TravelOn==day)))
                    throw new InvalidDataException("These dates were already committed to another journey or family visit.");
            }
        }
    }
}
