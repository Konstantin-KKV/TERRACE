using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>A receipt can support several stamps. In particular a home book
/// has one original debit, not one charge each time it is used.</summary>
public enum StampCharge { Ticket, SeasonBook, Shuttle, ExtraNight }
public sealed record StampDebit(StampCharge Kind, Guid Id, DateOnly PaidOn, decimal Amount);
public sealed record StampJourney(PassportStamp Stamp, FixtureId? LinkedVisit, bool AlsoBooked,
    IReadOnlyList<StampDebit> Receipts, bool MissingReceipt)
{
    public PassportStamp? EarlierVisit { get; init; }
}

public sealed record PersonalJourneyBook(IReadOnlyDictionary<FixtureId,StampJourney> Stamps,
    int AwayJourneys, int AwayMatches, int GroupEntries, int WithoutCountry)
{
    public IEnumerable<StampDebit> DistinctReceipts =>
        Stamps.Values.SelectMany(s=>s.Receipts).DistinctBy(r=>r.Id);
}

public sealed partial class CampaignSimulator
{
    /// <summary>Private ticket drawer, built on demand. A traveller can have
    /// a paid ticket and travel with a group. The party stamp wins for entry,
    /// the original personal debit remains a separate fact. No group charges
    /// or non-attended tickets are attributed to the visitor.</summary>
    public PersonalJourneyBook? PersonalJourneys()
    {
        if (_world.Career is not { IsPersonalMode:true } career) return null;
        var owner = career.CharacterId;
        var visits = _world.PassportStamps.Where(s=>s.CharacterId==owner).ToDictionary(s=>s.FixtureId);
        var account = owner.Value.ToString();
        var purchases = (career.HomeBooks ?? []).Where(b=>b.Holder==owner && b.Pass!=null)
            .Select(b=>b.Pass!).ToDictionary(p=>p.Payment);
        var booked = new Dictionary<FixtureId,PersonalTrip>();
        var needed = new HashSet<Guid>();
        var pairs = new Dictionary<FixtureId,FixtureId>();
        PersonalTrip? previous = null;
        foreach (var t in career.Trips)
        {
            if (visits.TryGetValue(t.FixtureId,out var stamp) &&
                (stamp.PersonalTripId==t.Id && t.Result==PersonalTripResult.Attended ||
                 stamp.PlanId!=null && t.Result==PersonalTripResult.AttendedWithGroup))
            {
                booked.Add(t.FixtureId,t);
                needed.Add(t.TransactionId);
                if (t.Crossing?.Payment is { } bus) needed.Add(bus);
                if (t.Morning is { } night) needed.Add(night.Payment);
                // Only an actual pair of independent admissions can collapse
                // two stamps to one journey. A missed leg adds nothing.
                if (t.Travel==PersonalTravel.AwayReturn && previous is {Travel:PersonalTravel.AwayFirst} first &&
                    first.BookedOn==t.BookedOn && booked.ContainsKey(first.FixtureId) &&
                    stamp.PersonalTripId==t.Id && visits[first.FixtureId].PersonalTripId==first.Id)
                {
                    pairs.Add(first.FixtureId,t.FixtureId);
                    pairs.Add(t.FixtureId,first.FixtureId);
                }
            }
            previous=t;
        }

        var debits = _world.Transactions.Where(t=>needed.Contains(t.Id) && t.Source==account && t.Amount<0)
            .ToDictionary(t=>t.Id);
        var earlier = MatchMemorySource.EarlierTrips(_world,career);
        var entries = new Dictionary<FixtureId,StampJourney>();
        foreach (var (fixture,stamp) in visits)
        {
            var records = new List<StampDebit>();
            bool missing = false;
            void Find(StampCharge kind, Guid id, DateOnly day, decimal amount)
            {
                if (debits.TryGetValue(id,out var debit) && debit.Date==day && -debit.Amount==amount)
                    records.Add(new(kind,id,day,amount));
                else missing=true;
            }
            if (booked.GetValueOrDefault(fixture) is { } ticket)
            {
                if (ticket.Cost>0) Find(StampCharge.Ticket,ticket.TransactionId,ticket.BookedOn,ticket.Cost);
                else if (purchases.TryGetValue(ticket.TransactionId,out var pass) &&
                    pass.Places.Any(p=>p.Game==fixture))
                    Find(StampCharge.SeasonBook,pass.Payment,pass.On,pass.Cost);
                else missing=true;
                if (ticket.Crossing?.Payment is { } bus)
                    Find(StampCharge.Shuttle,bus,ticket.BookedOn,WharfCrossing.Fare);
                if (ticket.Morning is { } extra)
                    Find(StampCharge.ExtraNight,extra.Payment,extra.Changed,extra.Lodging);
            }
            else missing = stamp.PersonalTripId!=null;
            entries.Add(fixture,new(stamp,pairs.TryGetValue(fixture,out var pair) ? pair : null,
                stamp.PlanId!=null && booked.ContainsKey(fixture),records,missing) { EarlierVisit=earlier.GetValueOrDefault(fixture) });
        }
        var away = visits.Values.Count(s=>s.Venue==MatchdayVenue.Away);
        return new(entries,away-pairs.Count/2,away,visits.Values.Count(s=>s.PlanId!=null),
            visits.Values.Count(s=>string.IsNullOrWhiteSpace(s.Country)));
    }
}
