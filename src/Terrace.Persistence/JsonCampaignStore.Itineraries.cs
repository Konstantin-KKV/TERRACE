using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // Called after economy, fixture and access restoration. The paired receipts use the historical tariff.
    private static void ValidatePersonalItineraries(CampaignSnapshot snapshot, WorldState world)
    {
        var receipts = world.Transactions.Where(t =>
            t.Category is "Personal: " + PersonalItinerary.FirstLabel or "Personal: " + PersonalItinerary.LastLabel).ToArray();
        var linked = world.Career?.Trips.Count(t => PersonalItinerary.IsLinked(t.Travel)) ?? 0;
        if ((linked > 0 && snapshot.FormatVersion < ItineraryFormatVersion) ||
            (linked == 0 && snapshot.FormatVersion == ItineraryFormatVersion))
            throw new InvalidDataException("A linked itinerary does not match the save format.");
        if (linked != receipts.Length) throw new InvalidDataException("Missing itinerary or ticket payment.");
        var changed=world.Career?.Trips.Where(t=>t.Morning!=null).ToArray() ?? [];
        if(changed.Length>0 && snapshot.FormatVersion<MorningReturnVersion ||
           changed.Length==0 && snapshot.FormatVersion==MorningReturnVersion ||
           changed.Any(t=>t.Travel!=PersonalTravel.AwayReturn) ||
           world.Transactions.Count(t=>t.Category==MorningReturn.Category)!=changed.Length ||
           world.History.Count(e=>e.Type==MorningReturn.Evidence)!=changed.Length)
            throw new InvalidDataException("Invalid count of rebooked returns.");
        if (linked == 0) return;
        var index = IndexFor(world);
        var career = world.Career!;
        var owner = career.CharacterId;
        var club = world.Characters[owner].ClubAffinity;
        var trips = career.Trips;
        var paid = new HashSet<Guid>();
        var held = new HashSet<DateOnly>();
        var moves = new HashSet<EventId>();
        var positions=changed.Length==0 ? null : world.History.Select((h,i)=>(h.Id,i)).ToLookup(t=>t.Id,t=>t.i);
        int At(EventId id)=>positions![id].Count()==1 ? positions[id].Single() :
            throw new InvalidDataException("Missing or repeated journey record.");
        var singles = trips.Where(t => !PersonalItinerary.IsLinked(t.Travel) && !PersonalRefund.Closed(t))
            .Select(t => index.Fixtures[t.FixtureId].Single().Date).ToHashSet();
        foreach (var answer in career.AwayDays ?? [])
            if (answer != null) singles.UnionWith(answer.ScheduleDates());

        void Check(PersonalTrip ticket, PersonalTrip other, string label, decimal cost, int hours, PersonalItinerary path)
        {
            if (ticket.Cost != cost || ticket.Hours != hours || !paid.Add(ticket.TransactionId)
                || index.Transactions[ticket.TransactionId] is not [{ } payment]
                || payment.Category != "Personal: " + label || payment.Destination != label
                || index.History[ticket.BookedId] is not [{ RestrictedTo.Count: 0 } record]
                || !record.RelatedEntityIds.SequenceEqual(new[] { ticket.Id.Value, owner.Value, ticket.FixtureId.Value,
                    ticket.TransactionId, other.Id.Value, path.Home.Id.Value, path.Stop.Id.Value, path.End.Id.Value }))
                throw new InvalidDataException("Invalid itinerary payment, time or linked cities.");
        }

        for (int i = 0; i < trips.Count; i++)
        {
            var a = trips[i];
            if (!PersonalItinerary.IsLinked(a.Travel)) continue;
            if (a.Travel != PersonalTravel.AwayFirst || ++i >= trips.Count || trips[i].Travel != PersonalTravel.AwayReturn)
                throw new InvalidDataException("Expected two consecutive tickets on one itinerary.");
            var b = trips[i];
            var journey = PersonalItinerary.Between(world, club, index.Fixtures[a.FixtureId].Single(), index.Fixtures[b.FixtureId].Single());
            if (journey == null || a.BookedOn != b.BookedOn || a.BookedOn > journey.Deadline)
                throw new InvalidDataException("Invalid journey dates or venue.");
            for (int j = 0; !PersonalRefund.Closed(a) && b.Result != PersonalTripResult.MissedDeparture && j <= journey.Nights; ++j)
            {
                var day = journey.First.Date.AddDays(j);
                if (singles.Contains(day) || career.MovedHours(day) < 0 || !held.Add(day))
                    throw new InvalidDataException("Overlapping journeys.");
            }
            var fare = journey.Fare(world.EconomyAt(club, a.BookedOn));
            Check(a, b, PersonalItinerary.FirstLabel, fare.First, journey.FirstHours, journey);
            int hours=journey.LastHours;
            if(b.Morning is {} move)
            {
                if(a.Result is not (PersonalTripResult.Attended or PersonalTripResult.AttendedWithGroup) ||
                   a.OutcomeId is not {} stub || move.Changed<journey.First.Date ||
                   move.Changed>=journey.Last.Date || move.Changed>world.CurrentDate ||
                   journey.Nights>=PersonalItinerary.MaximumNights ||
                   move.TravelOn.DayNumber!=journey.Last.Date.DayNumber+1 ||
                   move.Moved!=MorningReturn.HomeHours(journey) || move.Moved<=0 ||
                   singles.Contains(move.TravelOn) || !held.Add(move.TravelOn) || career.SocietyDay(move.TravelOn)!=null ||
                   move.Lodging!=MorningReturn.Room(world.EconomyAt(club,move.Changed),journey.Last.Date) ||
                   move.Payment==Guid.Empty || !paid.Add(move.Payment) ||
                   index.Transactions[move.Payment] is not [var room] || room.Category!=MorningReturn.Category ||
                   room.Date!=move.Changed || room.Amount!= -move.Lodging || room.Source!=owner.Value.ToString() ||
                   room.Destination!=MorningReturn.Label || !moves.Add(move.Entry) ||
                   index.History[move.Entry] is not [{ RestrictedTo.Count:0 } note] ||
                   note.Type!=MorningReturn.Evidence || note.Date!=move.Changed ||
                   !note.RelatedEntityIds.SequenceEqual(MorningReturn.Links(owner,a,b,move.Payment)) ||
                   At(move.Entry)<=At(stub) || b.OutcomeId is {} end && At(move.Entry)>=At(end))
                    throw new InvalidDataException("The return night contradicts the trip, charge or admission.");
                hours-=move.Moved;
            }
            Check(b, a, PersonalItinerary.LastLabel, fare.Last, hours, journey);
        }
    }
}
