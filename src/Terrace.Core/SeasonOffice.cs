namespace Terrace.Core;

/// <summary>Private history identifies the group first. A work order names a person, never a new account.</summary>
public static class SeasonOffice
{
    public const string Appointed = "RotaAppointed", Withdrawn = "RotaWithdrawn";
    public const string Short = "RotaUncovered", Delivered = "RotaDelivered", Delayed = "RotaWaiting",
        Failed = "RotaUnfilled", Refused = "RotaDeclined", FollowUp = "RotaFollowUp", OnShift = "RotaOnShift";
    public const string Joined = "RotaVolunteer", Veteran = "RotaElder", Retired = "RotaRetired",
        Leave = "RotaLeave", Returned = "RotaReturn", Resigned = "RotaResigned";
    public const string Dispute = "RotaGrievance", Repaired = "RotaRepaired";
    public const int ReviewDays = 35;
    public static int ContactLimit(Character person) => person.Skills.Contains(CharacterSkill.Logistics) ? 4 : 2;

    // The travel desk uses spare capacity in the seven days ending at departure.
    // Named prior commitments take precedence. One hour checks two names. The
    // helper's first pair is already included in the committee's forecast.
    public static int OtherWork(WorldState world, CharacterId person, DateOnly departure)
    {
        bool ThisWeek(DateOnly date) => departure.DayNumber - date.DayNumber is >= 0 and < 7;
        var hours = world.ProgrammeHours(person).Count(ThisWeek);
        foreach (var e in world.CommunityEvents)
            if (e.Team is {} team && ThisWeek(e.EventDate))
                foreach (var job in team.Jobs)
                    if (job.Worker == person) hours += CrewJob.Terms(job.Task).Hours;
        return hours;
    }

    public static int ExtraContacts(Character person, int assigned) =>
        Math.Min(ContactLimit(person), Math.Max(0, CrewJob.Limit - assigned - 1) * 2);

    // One callback per supporter waiting on that named lead, across all live
    // shortfalls. A seat left empty through lack of demand creates no case.
    public static IReadOnlyDictionary<Guid, int> PendingContacts(IEnumerable<HistoricalEvent> history,
        OrganizationId group, DateOnly departure)
    {
        var from = departure.AddDays(-ReviewDays);
        var leads = new Dictionary<Guid, Guid>();
        var missed = new List<IReadOnlyCollection<Guid>>();
        foreach (var note in history)
        {
            if (note.Date < from || note.Date >= departure || note.Type is not (Short or Delivered)
                || note.RelatedEntityIds.First() != group.Value) continue;
            var ids = note.RelatedEntityIds;
            if (note.Type == Delivered) leads[ids.ElementAt(2)] = ids.ElementAt(1);
            else missed.Add(ids);
        }
        var calls = new Dictionary<Guid, HashSet<Guid>>();
        foreach (var ids in missed)
            if (leads.TryGetValue(ids.ElementAt(1), out var person))
            {
                if (!calls.TryGetValue(person, out var names)) calls[person] = names = [];
                names.UnionWith(ids.Skip(2));
            }
        return calls.ToDictionary(k => k.Key, k => k.Value.Count);
    }

    public static bool IsOrder(string type) => type is Appointed or Withdrawn;
    public static bool IsOutcome(string type) => type is Delivered or Delayed or Failed or Refused or Short or FollowUp or OnShift;
    public static bool IsReview(string type) => type is Joined or Veteran or Retired or Leave or Returned
        or Resigned or Dispute or Repaired;
}
