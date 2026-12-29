using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void LoadProgrammeOrders(CampaignSnapshot snapshot, WorldState world)
    {
        var count = world.History.Count(h => h.Type is ProgrammeOrder.Signed or ProgrammeOrder.Returned);
        if (snapshot.FormatVersion == ReadingReserveVersion && snapshot.ProgrammeOrders?.Any(o=>o?.Reserve!=null)!=true)
            throw new InvalidDataException("A programme order lost its reserve date.");
        if (snapshot.FormatVersion==BookingReferencesVersion && snapshot.ProgrammeOrders?.Any(o=>o?.References!=null)!=true)
            throw new InvalidDataException("A programme order lost its references.");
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
            if (o.Reserve is {} back && (snapshot.FormatVersion < ReadingReserveVersion || o.AllowLocal ||
                world.ReadingAtRisk(o)?.Record != back.Notice ||
                back.Day.DayNumber - o.Issued.DayNumber - 1 is < NationalInstitutionalProfile.LongestReading or > ReadingReserve.LastDay))
                throw new InvalidDataException("The second reading date exceeds its mandate.");
            last = o.Issued;
            bool Proof(EventId id, DateOnly day, string type, string text, Guid[] sources) =>
                used.Add(id) && index.History[id] is [{ RestrictedTo.Count: 1 } note] &&
                note.RestrictedTo.Contains(o.Group) && note.Date == day && note.Type == type &&
                note.Description == text && note.RelatedEntityIds.SequenceEqual(sources);
            if (o.References is { } proof && (snapshot.FormatVersion<BookingReferencesVersion ||
                BookingReferences.For(world,o.Group,o.Worker,o.Kind,o.Issued)!=proof ||
                new[]{proof.First,proof.Last,proof.Practice}.Any(id=>index.History[id].Count()!=1 ||
                    world.History.FindIndex(h=>h.Id==id)>=world.History.FindIndex(h=>h.Id==o.Minute))))
                throw new InvalidDataException("A booking needs two earlier coordination shifts and the relevant experience.");
            if (!Proof(o.Minute, o.Issued, ProgrammeOrder.Signed, o.OrderText(), o.Parties()))
                throw new InvalidDataException("The private spending instruction has changed.");
            if (o.Answer is not { } a)
            {
                if (o.Issued != world.CurrentDate) throw new InvalidDataException("A booking reply is overdue.");
                continue;
            }

            CommunityEvent? meeting = null;
            if (a.On.DayNumber - o.Issued.DayNumber != 1 || a.On > world.CurrentDate || !Enum.IsDefined(a.Reply) ||
                (a.Reply is BookingReply.Placed or BookingReply.Smaller or BookingReply.Moved) != a.Booking.HasValue)
                throw new InvalidDataException("The booking reply disagrees with the order.");
            if (a.Booking is { } booking)
            {
                if ((a.Reply == BookingReply.Moved) != (o.Reserve != null && world.MissedReadingDeadline(o) != null))
                    throw new InvalidDataException("Only a new filing deadline can move a reading.");
                meeting = world.CommunityEvents.FirstOrDefault(e => e.Id == booking);
                if (meeting == null || !projects.Add(booking) || meeting.OrganizationId != o.Group ||
                    meeting.Kind != o.Kind || meeting.EventDate != o.ProgrammeDay() || meeting.ScheduledOn != a.On ||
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
        world.ProgrammeOrders.AddRange(orders);
    }

    private static void ValidateOfficeHours(int version, WorldState world)
    {
        if (world.FinancialReviews.Count == 0 && world.ProgrammeOrders.Count == 0 && version != ReviewMandateVersion) return;
        var index = IndexFor(world);
        var used = new HashSet<EventId>();
        var officials = world.ProgrammeOrders.Select(o => o.Worker).ToHashSet();
        foreach (var review in world.FinancialReviews)
        {
            if (review.Mandate is not { } m)
            {
                if (index.History[review.HistoryId].Any(h => h.Type == "FinancialReview" && h.RelatedEntityIds.Count > 1))
                    throw new InvalidDataException("A signed review is missing its mandate.");
                continue;
            }

            // Reconstruct from the closed projects. Current membership, ties and
            // office holders can all have changed since the signature.
            if (version < ReviewMandateVersion || m.Owner != review.ReviewerId || m.On != review.On ||
                m.On > world.CurrentDate || m.Clerk != review.TreasurerId || !world.Characters.ContainsKey(m.Chair) ||
                world.Characters[m.Clerk].Age(m.On) < 18 ||
                index.History[review.HistoryId] is not [{ RestrictedTo.Count: 1, Type: "FinancialReview" } receipt] ||
                !receipt.RestrictedTo.Contains(m.Owner) || receipt.Date != m.On ||
                !receipt.RelatedEntityIds.SequenceEqual(m.Sources()) ||
                !ReviewMandate.Pairs(world, m.Owner, m.Chair, m.On, used).Contains(m) ||
                world.FinancialReviews.Any(r => r.Id != review.Id && r.ReviewerId == m.Owner &&
                    Math.Abs(r.On.DayNumber - m.On.DayNumber) < FinancialReview.CooldownDays))
                throw new InvalidDataException("Invalid one-review mandate, interval or source shifts.");
            used.Add(m.First);
            used.Add(m.Second);
            officials.Add(m.Clerk);
        }
        if (version == ReviewMandateVersion && used.Count == 0)
            throw new InvalidDataException("Missing examiner signature.");
        if (officials.Count == 0) return;
        var jobs = world.CommunityEvents.Where(e => e.Team != null)
            .SelectMany(e => e.Team!.Jobs.Select(j => (Day: e.EventDate, Job: j))).ToLookup(x => x.Job.Worker);
        foreach (var worker in officials)
        {
            var days = world.ProgrammeHours(worker).ToArray();
            if (days.Distinct().Count() != days.Length)
                throw new InvalidDataException("Two office duties on one day.");
            foreach (var day in days)
                if (jobs[worker].Any(e => e.Day == day) || EventTeam.Load(jobs[worker], day, days) > CrewJob.Limit)
                    throw new InvalidDataException("An office duty overlaps another shift or exceeds four hours.");
        }
    }
}
