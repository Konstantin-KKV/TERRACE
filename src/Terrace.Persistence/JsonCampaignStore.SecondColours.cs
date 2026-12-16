using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateFollowing(WorldState world,int version)
    {
        var entries = world.History.Where(h => h.Type == ClubFollowing.Evidence).ToArray();
        if (world.Career is not { OtherClubs:{ } list } career)
        {
            if (version == FollowingVersion || entries.Length > 0 || world.Career?.Trips.Any(t => t.OtherSide != null) == true)
                throw new InvalidDataException("A club following is missing its original declaration.");
            return;
        }
        if (version < FollowingVersion || list.Count == 0 || list.Count != entries.Length)
            throw new InvalidDataException("Invalid club affiliation version or declaration count.");
        var index = IndexFor(world);
        var order = world.History.Select((h,i) => (h.Id,i)).ToLookup(a => a.Id,a => a.i);
        int At(EventId id) => order[id].Count() == 1 ? order[id].Single() : -1;
        var active = new Dictionary<ClubId,ClubFollowing>();
        for (int i=0;i<list.Count;++i)
        {
            var item = list[i];
            var note = entries[i];
            if (item == null || item.On < career.StartedOn || item.On > world.CurrentDate ||
                i > 0 && item.On < list[i-1].On || item.Record.Value == Guid.Empty || note.Id != item.Record ||
                note.Date != item.On || note.RestrictedTo is not { Count:0 } || note.Provenance != DataProvenance.Simulated ||
                !note.RelatedEntityIds.SequenceEqual(item.References(career.CharacterId)) || note.Description != item.Caption() ||
                At(item.Home) < 0 || At(item.Away) < 0 || At(note.Id) <= Math.Max(At(item.Home),At(item.Away)) ||
                ClubFollowing.Choice(world,career,item.Other,item.On,active.GetValueOrDefault(item.Other)) != item with { Record=default })
                throw new InvalidDataException("Invalid private club entry, passport pair or chronology.");
            active[item.Other] = item;
        }
        var issued = new HashSet<EventId>();
        foreach (var trip in career.Trips.Where(t => t.OtherSide != null))
        {
            var game = index.Fixtures[trip.FixtureId].Single();
            var booked = At(trip.BookedId);
            var prior = list.LastOrDefault(c => c.Other == game.AwayClubId && At(c.Record) < booked);
            if (prior == null || !prior.Active() || prior.Record != trip.OtherSide || prior.On > trip.BookedOn ||
                !ClubFollowing.ThirdGround(world,prior,game) || trip.Shift != null || trip.Hours != 4 ||
                trip.Cost != world.EconomyAt(prior.Primary,trip.BookedOn).Quote(75,true) ||
                trip.Result == PersonalTripResult.AttendedWithGroup || !issued.Add(trip.BookedId) ||
                !world.History[booked].RelatedEntityIds.SequenceEqual(new[]{trip.Id.Value,career.CharacterId.Value,
                    trip.FixtureId.Value,trip.TransactionId,prior.Record.Value}) ||
                world.History[booked].RestrictedTo is not { Count:0 } ||
                index.Transactions[trip.TransactionId].Count != 1 ||
                index.Transactions[trip.TransactionId].Single().Category != "Personal: Away express ticket" ||
                list.Any(c => c.Other == prior.Other && At(c.Record) > booked &&
                    (trip.OutcomeId == null || At(c.Record) < At(trip.OutcomeId.Value))) ||
                !PersonalRefund.Closed(trip) && career.Trips.Any(u => u.Id != trip.Id && !PersonalRefund.Closed(u) &&
                    index.Fixtures[u.FixtureId].Single().Date == game.Date))
                throw new InvalidDataException("A second-club journey requires one active declaration and a free matchday.");
        }
    }
}
