using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void LoadProgrammeOrders(CampaignSnapshot snapshot, WorldState world)
    {
        var count = world.History.Count(h => h.Type is ProgrammeOrder.Signed or ProgrammeOrder.Returned);
        if (snapshot.ProgrammeOrders == null && snapshot.FormatVersion != ProgrammeOrderVersion && count == 0) return;
        if (snapshot.FormatVersion < ProgrammeOrderVersion || snapshot.ProgrammeOrders is not { Count: > 0 } orders)
            throw new InvalidDataException("A programme order needs its signed instructions.");
        var index = IndexFor(world);
        var used = new HashSet<EventId>();
        var projects = new HashSet<CommunityEventId>();
        var rooms = new HashSet<(OrganizationId, DateOnly)>();
        var workers = new HashSet<(CharacterId, DateOnly)>();
        DateOnly last = default;
        foreach (var o in orders)
        {
            if (o == null || !world.Organizations.ContainsKey(o.Group) || o.Chair == o.Worker ||
                !world.Characters.ContainsKey(o.Chair) || !world.Characters.TryGetValue(o.Worker, out var signer) ||
                o.Issued == DateOnly.MaxValue || signer.Age(o.Issued.AddDays(1)) < 18 || !Enum.IsDefined(o.Kind) || !Enum.IsDefined(o.Scale) ||
                o.Issued < last || o.Issued > world.CurrentDate || o.Day.DayNumber - o.Issued.DayNumber is < 2 or > 30 ||
                o.Limit <= 0 || o.AllowLocal && o.Scale != CommunityEventScale.Open ||
                !rooms.Add((o.Group, o.Issued)) || !workers.Add((o.Worker, o.Issued)))
                throw new InvalidDataException("Invalid volunteer, scope or date for a programme order.");
            last = o.Issued;
            bool Proof(EventId id, DateOnly day, string type, string text, Guid[] sources) =>
                used.Add(id) && index.History[id] is [{ RestrictedTo.Count: 1 } note] &&
                note.RestrictedTo.Contains(o.Group) && note.Date == day && note.Type == type &&
                note.Description == text && note.RelatedEntityIds.SequenceEqual(sources);
            if (!Proof(o.Minute, o.Issued, ProgrammeOrder.Signed, o.OrderText(), o.Parties()))
                throw new InvalidDataException("The private spending instruction has changed.");
            if (o.Answer is not { } a)
            {
                if (o.Issued != world.CurrentDate) throw new InvalidDataException("A booking reply is overdue.");
                continue;
            }

            CommunityEvent? meeting = null;
            if (a.On.DayNumber - o.Issued.DayNumber != 1 || a.On > world.CurrentDate || !Enum.IsDefined(a.Reply) ||
                (a.Reply is BookingReply.Placed or BookingReply.Smaller) != a.Booking.HasValue)
                throw new InvalidDataException("The booking reply disagrees with the order.");
            if (a.Booking is { } booking)
            {
                meeting = world.CommunityEvents.FirstOrDefault(e => e.Id == booking);
                if (meeting == null || !projects.Add(booking) || meeting.OrganizationId != o.Group ||
                    meeting.Kind != o.Kind || meeting.EventDate != o.Day || meeting.ScheduledOn != a.On ||
                    meeting.Cost <= 0 || meeting.Cost > o.Limit || meeting.FundId != null ||
                    (a.Reply == BookingReply.Smaller ? !o.AllowLocal || meeting.Scale != CommunityEventScale.Local
                        : meeting.Scale != o.Scale) ||
                    index.Transactions[meeting.TransactionId] is not [var debit] || debit.Date != a.On ||
                    debit.Amount != -meeting.Cost || debit.Source != o.Group.Value.ToString() ||
                    index.History[meeting.SchedulingHistoryId] is not [{ Type: "CommunityEventScheduled" } filed] ||
                    !filed.RelatedEntityIds.SequenceEqual([booking.Value, o.Group.Value, meeting.TransactionId]))
                    throw new InvalidDataException("A booking exceeds or contradicts the delegated authority.");
            }
            if (!Proof(a.Minute, a.On, ProgrammeOrder.Returned, a.Reply.ToString(), o.Sources(meeting)))
                throw new InvalidDataException("The booking reply has different sources.");
        }
        if (used.Count != count) throw new InvalidDataException("Unattached programme order.");
        var jobs = world.CommunityEvents.Where(e=>e.Team!=null)
            .SelectMany(e=>e.Team!.Jobs.Select(j=>(Day:e.EventDate, Job:j))).ToLookup(x=>x.Job.Worker);
        foreach (var worker in orders.GroupBy(o=>o.Worker))
        {
            var days = worker.Select(o=>o.Issued.AddDays(1)).ToArray();
            foreach (var day in days)
                if (jobs[worker.Key].Any(e=>e.Day==day) || EventTeam.Load(jobs[worker.Key],day,days)>CrewJob.Limit)
                    throw new InvalidDataException("A programme order overlaps another shift or exceeds four hours.");
        }
        world.ProgrammeOrders.AddRange(orders);
    }
}
