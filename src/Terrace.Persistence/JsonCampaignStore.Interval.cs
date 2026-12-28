using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static (Func<EventId,int> At, Func<HistoricalEvent,int> Check) MatchRecordOrder(
        WorldState world, PersonalTrip[] trips)
    {
        var index = IndexFor(world);
        // Calendar dates alone cannot order a release, a change of end and a refund filed on the same day.
        var receipts = trips.Select(t => t.BookedId).ToHashSet();
        foreach (var t in trips)
            if (t.OutcomeId is { } receipt) receipts.Add(receipt);
        foreach (var plan in world.MatchdayPlans)
            receipts.Add(plan.ConfirmationHistoryId);
        var positions = new Dictionary<EventId, int>();
        for (int i = 0; i < world.History.Count; i++)
        {
            var e = world.History[i];
            if (e.Type is StepFreeRequest.Asked or CoastTicket.Receipt or WharfCrossing.Issued or ScarfTrip.Signup or ScarfTrip.Settlement or ScarfMend.Receipt or GoodsRun.Paid or GoodsRun.Delivered or GoodsRun.Sold or GoodsThanks.Evidence or
                IntervalMeeting.Invitation or IntervalMeeting.Settlement or "PassportKeepsakeFiled" or
                WelcomeShift.Signup or WelcomeShift.Settlement or SectionSwap.Taken or
                SectionSwap.GivenBack or BoycottReply.EvidenceType || receipts.Contains(e.Id))
                positions.TryAdd(e.Id, i);
        }
        int At(EventId id) => positions.TryGetValue(id, out int pos) && index.History[id] is [_]
            ? pos : throw new InvalidDataException("Missing or repeated matchday reference.");
        int Check(HistoricalEvent paper)
        {
            int pos = At(paper.Id);
            var e = world.History[pos];
            if (e.Date != paper.Date || e.Type != paper.Type || e.Description != paper.Description ||
                e.Provenance != paper.Provenance || e.RestrictedTo is not { Count:0 } ||
                !e.RelatedEntityIds.SequenceEqual(paper.RelatedEntityIds))
                throw new InvalidDataException("Invalid private matchday record.");
            return pos;
        }

        return (At, Check);
    }

    private static void ValidateIntervals(WorldState w, int version)
    {
        var trips = w.Career?.Trips.Where(t => t.Interval != null).ToArray() ?? [];
        int expected = trips.Length + trips.Count(t => t.Interval!.End != null);
        if (expected == 0 && version == IntervalVersion || expected > 0 && version < IntervalVersion ||
            w.History.Count(e => e.Type is IntervalMeeting.Invitation or IntervalMeeting.Settlement) != expected)
            throw new InvalidDataException("Incomplete interval records.");
        int shared = trips.Count(t => t.Interval!.Programme != null);
        if (shared > 1 || shared == 1 && version < NationalPageVersion || shared == 0 && version == NationalPageVersion)
            throw new InvalidDataException("The private match page has no unique home invitation.");
        if (expected == 0) return;

        var index = IndexFor(w);
        var person = w.Career!.CharacterId;
        var (At, Check) = MatchRecordOrder(w,trips);
        var plans = w.MatchdayPlans.ToLookup(p => p.Id);
        var entries = w.PassportStamps.ToLookup(s => (s.FixtureId,s.CharacterId));
        foreach (var ticket in trips)
        {
            var talk = ticket.Interval!;
            int start = Check(talk.Evidence(person,ticket,false));
            if (ticket.Venue != MatchdayVenue.Home || ticket.Travel != PersonalTravel.HomeTicket || ticket.OtherSide != null ||
                index.Fixtures[ticket.FixtureId] is not [{ Kind:FootballFixtureKind.Club } game] ||
                plans[talk.Plan].ToArray() is not [{ Venue:MatchdayVenue.Home, Cost:>0, Cancellation:null } plan] ||
                plan.OrganizationId != talk.Group || plan.FixtureId != ticket.FixtureId ||
                !w.Organizations.TryGetValue(talk.Group,out var group) || group.ClubId != game.HomeClubId ||
                talk.Peer == person || !w.Characters.TryGetValue(talk.Peer,out var peer) ||
                peer.Age(talk.Invited)<18 || w.Characters[person].Age(talk.Invited)<18 ||
                talk.Invited < ticket.BookedOn || talk.Invited < plan.ConfirmedOn ||
                talk.Invited > w.CurrentDate || talk.Invited >= game.Date || talk.MatchDay != game.Date ||
                At(ticket.BookedId) >= start || At(plan.ConfirmationHistoryId) >= start)
                throw new InvalidDataException("Invalid interval participant or home booking.");

            if (talk.Programme is { } page &&
                (page != NationalPage.From(w,talk.Peer,talk.Group,talk.Invited,talk.MatchDay) || At(page.Page) >= start))
                throw new InvalidDataException("The national memory needs two admissions and a prior personal page.");

            HomeSection? AtInvitation(SectionSwap? place, EventId receipt, OrganizationId? owner) =>
                place != null && At(place.Evidence(ticket.FixtureId,receipt,owner).Id) < start &&
                (place.Released == null || At(place.Evidence(ticket.FixtureId,receipt,owner,true).Id) > start)
                    ? place.Section : null;
            if (AtInvitation(ticket.Place,ticket.BookedId,null) != AtInvitation(plan.Place,plan.ConfirmationHistoryId,talk.Group))
                throw new InvalidDataException("Invitation was issued across separate home ends.");
            if (talk.End is not { } end)
            {
                if (ticket.Result != null || game.Result != null || game.Date <= w.CurrentDate || ticket.Pledge?.Alone == false)
                    throw new InvalidDataException("Unresolved interval invitation.");
                continue;
            }

            int stop = Check(talk.Evidence(person,ticket,true));
            int source = At(end.Source);
            if (start >= source || source >= stop || end.Day < talk.Invited || end.Day > w.CurrentDate ||
                end.Day != w.History[source].Date)
                throw new InvalidDataException("Out-of-order interval record.");
            if (end.Result == IntervalResult.Cancelled)
            {
                var cause = ticket.Pledge is { Alone:false } reply ? reply.Evidence(person,ticket).Id :
                    ticket.Result == PersonalTripResult.Cancelled ? ticket.OutcomeId : null;
                if (cause != end.Source || end.Day >= game.Date || end.HolderStamp != null ||
                    end.PeerStamp != null || end.Energy != null)
                    throw new InvalidDataException("Invalid meeting cancellation.");
                continue;
            }

            PassportStamp? Stamp(CharacterId c) => entries[(game.Id,c)].FirstOrDefault(s =>
                s.Date == game.Date && s.Venue == MatchdayVenue.Home);
            if (game.Result == null || end.Day != game.Date || ticket.OutcomeId != end.Source ||
                ticket.Result is null or PersonalTripResult.Cancelled or PersonalTripResult.StayedAway ||
                end.Energy is not (>=0 and <=100) ||
                end != talk.Resolve(ticket,plan,Stamp(person),Stamp(talk.Peer),end.Energy.Value))
                throw new InvalidDataException("Interval result does not match the two entry records.");
        }
    }
}
