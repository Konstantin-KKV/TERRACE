using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void RestoreReadingRoom(WorldState world, CampaignSnapshot snapshot)
    {
        var payments = world.Transactions.Where(t => ReadingRoom.IsPayment(t.Category)).ToList();
        var reports = world.History.Where(h => h.Type is ReadingRoom.FiledType or ReadingRoom.AwardType).ToList();
        var nights = world.CommunityEvents.Where(e => e.Venue == ReadingRoom.Site && e.Kind == CommunityEventKind.Culture
            && e.Cost == ReadingRoom.Rent).ToArray();
        if (snapshot.NorthRoom is not { } r)
        {
            if (snapshot.FormatVersion == RoomVersion || payments.Count + reports.Count + nights.Length != 0)
                throw new InvalidDataException("A club room cannot exist without a project.");
            return;
        }

        if (snapshot.FormatVersion < RoomVersion || world.ClubTrust is not { Ruling: { Decision: TrustDecision.Seated } ruling } t ||
            !GroundTransfer.Pilot(world) || t.Club != GroundTransfer.Club || r.Group != t.Founder || r.Mandate != ruling.Record ||
            r.Filed.Year >= 9999 || r.Filed < t.Hearing() || r.Filed > world.CurrentDate ||
            r.ReviewOn().DayNumber - r.Filed.DayNumber < 30 ||
            (world.CurrentDate >= r.ReviewOn()) != (r.Outcome != null) || r.Nights == null ||
            !r.Nights.SequenceEqual(nights.Select(n => n.Id)) ||
            r.Nights.Count != r.Nights.Distinct().Count() || r.Outcome?.Decision != RoomDecision.Open && r.Nights.Count > 0 ||
            payments.Count != (r.Outcome == null ? 2 : 3) || reports.Count != (r.Outcome == null ? 1 : 2))
            throw new InvalidDataException("Invalid community-room mandate or season.");

        var index = IndexFor(world);
        var seen = new HashSet<Guid>();
        bool Unique(Guid key) => key != Guid.Empty && seen.Add(key);
        bool Cash(int i, Guid id, DateOnly on, int amount, string from, string to, string label) =>
            Unique(id) && index.Transactions[id].Count == 1 && payments[i] == new FinancialTransaction(id,on,amount,from,to,label);
        bool Entry(int i, EventId key, DateOnly on, string kind, string text, Guid[] refs)
        {
            var h = reports[i];
            return Unique(key.Value) && index.History[key].Count == 1 && h.Id == key && h.Date == on && h.Type == kind &&
                h.Provenance == DataProvenance.Simulated && h.RelatedEntityIds.SequenceEqual(refs) && h.Description == text &&
                (i == 0 ? h.RestrictedTo is { Count:1 } && h.RestrictedTo.Contains(r.Group) : h.RestrictedTo == null);
        }
        var payer = r.Group.Value.ToString();
        if (!Cash(0,r.Survey,r.Filed,-ReadingRoom.Study,payer,ReadingRoom.Office,ReadingRoom.SurveyCharge) ||
            !Cash(1,r.Deposit,r.Filed,-ReadingRoom.Works,payer,r.Account(),ReadingRoom.Pledge) ||
            !Entry(0,r.Application,r.Filed,ReadingRoom.FiledType,r.OpeningText(),r.OpeningLinks()) ||
            !world.History.TakeWhile(h => h.Id != r.Application).Any(h => h.Id == r.Mandate))
            throw new InvalidDataException("The survey and restricted works deposit require a prior cooperative seat.");

        if (r.Outcome is { } result)
        {
            var built = result.Decision == RoomDecision.Open;
            if (r.Evidence(world,t) != (result.Decision,result.Session,result.Dues) ||
                !Cash(2,result.Settlement,r.ReviewOn(),built ? -ReadingRoom.Works : ReadingRoom.Works,r.Account(),
                    built ? ReadingRoom.Office : payer,built ? ReadingRoom.Contract : ReadingRoom.Refund) ||
                !Entry(1,result.Entry,r.ReviewOn(),ReadingRoom.AwardType,r.ClosingText(result),r.ClosingLinks(result)))
                throw new InvalidDataException("Invalid venue evidence, contract or refund.");
        }

        if (nights.GroupBy(e => ReadingRoom.Season(e.EventDate)).Any(g => g.Count() > ReadingRoom.NightsPerSeason))
            throw new InvalidDataException("Too many nights consumed on this season's concession.");
        foreach (var e in nights)
        {
            var source = index.History[e.SchedulingHistoryId];
            if (e.OrganizationId != r.Group || e.ScheduledOn < r.ReviewOn() || e.ScheduledOn > world.CurrentDate ||
                e.EventDate.DayNumber - e.ScheduledOn.DayNumber is < 2 or > 30 ||
                e.Scale != CommunityEventScale.Local || e.FundId != null || e.RequiredParticipants != 2 ||
                e.Outcome?.Participants.Count > ReadingRoom.Places || index.Transactions[e.TransactionId].Count != 1 ||
                !Unique(e.TransactionId) || !Unique(e.SchedulingHistoryId.Value) || source.Count != 1 ||
                !source.Single().RelatedEntityIds.SequenceEqual(new[]{e.Id.Value,r.Group.Value,e.TransactionId,r.Outcome!.Entry.Value}))
                throw new InvalidDataException("A reading-room night lost its provenance, capacity or paid booking.");
        }
        world.NorthRoom = r;
    }
}
