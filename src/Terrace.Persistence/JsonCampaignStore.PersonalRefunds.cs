using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // Linked fare and ticket provenance have been checked before reaching this point.
    private static void ValidatePersonalRefunds(CampaignSnapshot snapshot, WorldState world)
    {
        var trips = world.Career?.Trips ?? [];
        bool returns=trips.Exists(t=>t.Venue==MatchdayVenue.Home && PersonalRefund.Closed(t));
        bool pilot=snapshot.PersonalCareer?.HomeBooks!=null && snapshot.CircuitOrigin==null;
        if((returns || pilot) && snapshot.FormatVersion<HomeAccessVersion ||
           !(returns || pilot) && snapshot.FormatVersion==HomeAccessVersion)
            throw new InvalidDataException("Missing home access change or pilot season.");
        int expected = trips.Count(PersonalRefund.Closed);
        if (world.Transactions.Count(t => t.Category == PersonalRefund.Category) != expected
            || world.History.Count(e => e.Type == PersonalRefund.Evidence) != expected
            || expected > 0 && snapshot.FormatVersion < PersonalRefundFormatVersion
            || expected == 0 && snapshot.FormatVersion == PersonalRefundFormatVersion)
            throw new InvalidDataException("Missing private cancellation, credit or save format.");
        if (expected == 0) return;
        var index = IndexFor(world);
        var owner = world.Career!.CharacterId;
        var stamps = world.PassportStamps.Where(s => s.CharacterId == owner).Select(s => s.FixtureId).ToHashSet();
        for (int i = 0; i < trips.Count; ++i)
        {
            var ticket = trips[i];
            if (!PersonalRefund.Closed(ticket)) continue;
            var date = index.Fixtures[ticket.FixtureId].Single().Date;
            if (ticket.Stay != null)
            {
                if (date == DateOnly.MinValue) throw new InvalidDataException("A stay requires an outward date.");
                date = date.AddDays(-1);
            }
            if (stamps.Contains(ticket.FixtureId)
                || ticket.OutcomeId is not { } receipt || index.History[receipt] is not [{ RestrictedTo.Count: 0 } note]
                || note.Type != PersonalRefund.Evidence || note.Date < ticket.BookedOn || note.Date >= date || note.Date > world.CurrentDate)
                throw new InvalidDataException("Invalid private trip return date or attendance.");
            bool missed = ticket.Result == PersonalTripResult.MissedDeparture;
            bool underway = false;
            if (missed && ticket.Travel != PersonalTravel.AwayReturn)
                throw new InvalidDataException("Only a missed outward departure can release a connecting leg.");
            if (ticket.Travel == PersonalTravel.AwayFirst && trips[i + 1].Result != PersonalTripResult.Cancelled)
                throw new InvalidDataException("A cancelled outward ticket must release both places.");
            if (ticket.Travel == PersonalTravel.AwayReturn)
            {
                var first = trips[i - 1];
                date = index.Fixtures[first.FixtureId].Single().Date;
                if (first.OutcomeId is not { } start || index.History[start] is not [{ } origin]
                    || first.Result == PersonalTripResult.Cancelled && note.Date != origin.Date
                    || first.Result != PersonalTripResult.Cancelled && note.Date < date
                    || missed && (note.Date != date || first.Result is not (PersonalTripResult.HealthConflict or PersonalTripResult.TimeConflict)))
                    throw new InvalidDataException("Unpaired return or invalid missed departure.");
                underway = first.Result != PersonalTripResult.Cancelled && !missed;
            }
            bool home=ticket.Venue==MatchdayVenue.Home;
            var item=home ? world.HomeAccessReturn(ticket,index.Fixtures[ticket.FixtureId].Single(),note.Date,receipt)
                ?? throw new InvalidDataException("No change of home access before the refund.")
                : new PersonalRefund(ticket,note.Date,underway,missed);
            if (item.Receipt != receipt || !note.RelatedEntityIds.SequenceEqual(item.References(owner))
                || index.Transactions[item.Credit] is not [{ } money] || money.Date != note.Date || money.Amount != item.Amount(date)
                || money.Destination != owner.Value.ToString() || money.Source != "Personal income"
                || money.Category != PersonalRefund.Category || money.Amount <= 0 || !home && money.Amount >= ticket.Cost)
                throw new InvalidDataException("Missing or altered private refund.");
        }
    }
}
