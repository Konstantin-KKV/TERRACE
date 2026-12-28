using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void LoadGuestSectors(CampaignSnapshot snapshot, WorldState world)
    {
        var pairs = world.MatchdayPlans.Where(p=>p.OptionId==RailPair.Id).ToHashSet();
        if (pairs.Count>0 && (snapshot.FormatVersion<RailPairVersion || snapshot.GuestSectors==null) ||
            pairs.Count==0 && snapshot.FormatVersion==RailPairVersion)
            throw new InvalidDataException("A rail pair requires its guest order and matching save version.");
        bool platforms=snapshot.GuestSectors?.Any(p=>p?.Orders?.Exists(o=>o?.Platform!=null)==true)==true;
        if(platforms && snapshot.FormatVersion<StepFreeVersion || !platforms && snapshot.FormatVersion==StepFreeVersion)
            throw new InvalidDataException("Level-access places do not match the campaign format.");
        bool names=snapshot.GuestSectors?.Any(s=>s?.Orders?.Exists(o=>o?.Change!=null)==true)==true;
        if(names && snapshot.FormatVersion<GuestReissueVersion || !names && snapshot.FormatVersion==GuestReissueVersion)
            throw new InvalidDataException("A change of name has the wrong save version.");
        var changes=new Dictionary<EventId,int>();
        var passes=new Dictionary<EventId,int>();
        for(int i=0;i<world.History.Count;i++)
            if(world.History[i].Type==GuestReissue.EvidenceType)
            {
                if(!names || !changes.TryAdd(world.History[i].Id,i))
                    throw new InvalidDataException("Duplicate or stray name change.");
            }
            else if(world.History[i].Type is StepFreePlace.Assigned or StepFreePlace.Surrendered &&
               (!platforms || !passes.TryAdd(world.History[i].Id,i)))
                throw new InvalidDataException("Duplicate or stray platform receipt.");
        bool hearings=snapshot.GuestSectors?.Any(s=>s?.Petition!=null)==true;
        if(hearings && snapshot.FormatVersion<GuestPetitionVersion || !hearings && snapshot.FormatVersion==GuestPetitionVersion)
            throw new InvalidDataException("The guest application requires its own edition.");
        var charges=world.Transactions.Where(t=>t.Category==GuestPetition.Category).Select(t=>t.Id).ToHashSet();
        var minutes=new Dictionary<EventId,int>();
        for(int i=0;i<world.History.Count;i++)
            if(world.History[i].Type is GuestPetition.FiledType or GuestPetition.DecisionType &&
               !minutes.TryAdd(world.History[i].Id,i))
                throw new InvalidDataException("Repeated guest decision.");
        if(!hearings && (charges.Count>0 || minutes.Count>0))
            throw new InvalidDataException("Guest petition was removed.");
        if (snapshot.GuestSectors is not { Count: > 0 } saved)
        {
            if (snapshot.GuestSectors != null || snapshot.FormatVersion == GuestAdmissionFormatVersion ||
                world.History.Any(h => h.Type == GuestOrder.Evidence))
                throw new InvalidDataException("Missing guest admissions.");
            return;
        }
        if (snapshot.FormatVersion < GuestAdmissionFormatVersion)
            throw new InvalidDataException("The save predates guest admissions.");

        var index = IndexFor(world);
        var issues = new Dictionary<EventId, int>();
        var cancelled = new Dictionary<EventId, int>();
        for (int i = 0; i < world.History.Count; ++i)
        {
            var item = world.History[i];
            if (item.Type == GuestOrder.Evidence && !issues.TryAdd(item.Id, i) ||
                item.Type is MatchdayPlanCancellation.HistoryType or PersonalRefund.Evidence && !cancelled.TryAdd(item.Id, i))
                throw new InvalidDataException("Repeated admission or cancellation.");
        }
        var plans = world.MatchdayPlans.Where(p => p.Venue == MatchdayVenue.Away).ToLookup(p => p.FixtureId);
        var tickets = (world.Career?.Trips ?? []).Where(t => t.Venue == MatchdayVenue.Away).ToLookup(t => t.FixtureId);
        var used = new HashSet<Guid>();

        foreach (var pool in saved)
        {
            if (pool == null || pool.Orders is not { Count: > 0 } || !world.GuestSectors.TryAdd(pool.Match, pool)
                || index.Fixtures[pool.Match] is not [{ } fixture] || GuestSector.For(world, fixture) is not { } replay
                || pool.Ground != replay.Ground || pool.Capacity != replay.Capacity || pool.Release != replay.Release
                || plans[pool.Match].Count() + tickets[pool.Match].Count() != pool.Orders.Count)
                throw new InvalidDataException("Invalid guest block or missing order.");

            // The grant becomes effective only on the date of the club letter.
            // Reconstruct both queues below from the receipt order, including
            // any same-day cancellations that happened before the vote.
            replay.Petition=pool.Petition;
            bool converted=pool.Orders.Exists(o=>o?.Platform!=null);
            bool renamed=pool.Orders.Exists(o=>o?.Change!=null);
            Dictionary<Guid,int>? stamps=pool.Petition==null && !converted && !renamed ? null : new();
            int previous = -1;
            var returns = new Dictionary<Guid, int>();
            var attended = new HashSet<CharacterId>();
            foreach (var order in pool.Orders)
            {
                if (order == null || order.Payment == Guid.Empty || !used.Add(order.Payment)
                    || order.PaidOn >= fixture.Date || order.PaidOn > world.CurrentDate
                    || index.Transactions[order.Payment] is not [{ } payment] || payment.Date != order.PaidOn || payment.Amount >= 0)
                    throw new InvalidDataException("Invalid guest payment or order date.");

                Guid owner;
                if (order.Group is { } group)
                {
                    if (index.Bookings[(group, pool.Match)] is not [{ Venue: MatchdayVenue.Away } booking] ||
                        booking.TransactionId != order.Payment || booking.ConfirmedOn != order.PaidOn ||
                        booking.Capacity == null || order.Requested < 1 || order.Requested > booking.Capacity ||
                        payment.Amount != -booking.Cost || payment.Category != "Away travel" ||
                        booking.Cancellation?.CancelledOn != order.ReturnedOn ||
                        (booking.Outcome != null) != (fixture.Result != null && booking.Cancellation == null))
                        throw new InvalidDataException("Invalid travelling group or original payment.");
                    if (booking.OptionId == RailPair.Id)
                    {
                        if (!pairs.Remove(booking) || booking.Capacity!=2 || order.Requested!=2 || order.Guaranteed!=2 ||
                            payment.Destination!=RailPair.Label || LeagueCalendar.IsTurnaFinal(fixture) ||
                            !world.Organizations.TryGetValue(group,out var partyOwner) ||
                            CityJourneyRegistry.RegularBus(world,partyOwner.ClubId,fixture) ||
                            CityJourneyRegistry.ForVisitor(world,partyOwner.ClubId,fixture) is not { } pair ||
                            pair.Origin.CountryId!=pair.Destination.CountryId ||
                            fixture.Date.DayNumber-booking.ConfirmedOn.DayNumber<pair.Journey.BookingDays ||
                            world.EconomyAt(partyOwner.ClubId,booking.ConfirmedOn,group)
                                .Quote(RailPair.Fare(pair.Journey.Kilometres),true)!=booking.Cost)
                            throw new InvalidDataException("Invalid route, price or places for a rail pair.");
                    }
                    else if (payment.Destination==RailPair.Label)
                        throw new InvalidDataException("A paid pair cannot change fare.");
                    if (booking.Cancellation is { } refund)
                    {
                        if (!cancelled.TryGetValue(refund.HistoryId, out var when))
                            throw new InvalidDataException("Missing ticket return.");
                        returns.Add(order.Payment, when);
                    }
                    var held = pool.Availability(world.CurrentDate, group).Allocated;
                    if (booking.Outcome is { } attendance && (attendance.Attendance > held ||
                        attendance.Attendees.Any(a => !attended.Add(a))))
                        throw new InvalidDataException("Attendance exceeds the guest allotment.");
                    owner = group.Value;
                }
                else
                {
                    if (world.Career is not { } career || order.Requested != 1
                        || tickets[pool.Match].ToArray() is not [{ } trip] || trip.TransactionId != order.Payment
                        || trip.BookedOn != order.PaidOn || trip.Result == PersonalTripResult.AttendedWithGroup ||
                        trip.Result == PersonalTripResult.Attended && !attended.Add(career.CharacterId))
                        throw new InvalidDataException("Invalid personal guest admission.");
                    if (PersonalRefund.Closed(trip))
                    {
                        if (trip.OutcomeId is not { } receipt || !cancelled.TryGetValue(receipt, out var when) ||
                            order.ReturnedOn != world.History[when].Date)
                            throw new InvalidDataException("A private guest return has no corresponding cancellation.");
                        returns.Add(order.Payment, when);
                    }
                    else if (order.ReturnedOn != null)
                        throw new InvalidDataException("A paid personal ticket cannot silently release its place.");
                    owner = career.CharacterId.Value;
                }
                var key = order.Receipt(pool.Match, pool.Ground);
                if (payment.Source != owner.ToString() || !issues.Remove(key, out int position) || position <= previous ||
                    index.History[key] is not [{ RestrictedTo: { } scope } note] || note.Date != order.PaidOn
                    || !note.RelatedEntityIds.SequenceEqual(new[] { owner, pool.Match.Value, pool.Ground.Value, order.Payment })
                    || (order.Group is { } party ? scope.Count != 1 || !scope.Contains(party) : scope.Count != 0)
                    || returns.TryGetValue(order.Payment, out var done) && done <= position)
                    throw new InvalidDataException("Missing or altered guest ticket proof.");

                // A cancellation earlier on the same day frees seats. A later one cannot justify an earlier purchase.
                for (int i = 0; i < replay.Orders.Count; ++i)
                    if (returns.TryGetValue(replay.Orders[i].Payment, out var returned) && returned < position)
                        replay.Orders[i] = pool.Orders[i];
                var available = replay.Availability(order.PaidOn).OpenTo(order.Group);
                if (order.Guaranteed < 1 || order.Guaranteed != Math.Min(order.Requested, available))
                    throw new InvalidDataException("Overbooked guest sector.");
                replay.Orders.Add(order with { ReturnedOn = null });
                stamps?.Add(order.Payment,position);
                previous = position;
            }
            if(converted) ValidateLevelAccess(world,pool,fixture,stamps!,returns,passes);
            if(pool.Petition is { } motion)
                LoadGuestMotion(world,pool,fixture,motion,stamps!,returns,charges,minutes);
            if(renamed) ValidateGuestReissues(world,pool,fixture,stamps!,returns,changes);
        }
        if (pairs.Count!=0) throw new InvalidDataException("Missing two-person admission.");
        if (charges.Count!=0 || minutes.Count!=0) throw new InvalidDataException("Unmatched guest motion.");
        if (changes.Count!=0) throw new InvalidDataException("Unmatched change of name.");
        if (passes.Count!=0) throw new InvalidDataException("Unmatched step-free exchange.");
        if (issues.Count != 0) throw new InvalidDataException("Unclaimed ticket receipts.");
    }
}
