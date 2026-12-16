namespace Terrace.Core;

/// <summary>Private history identifies the group first. A work order names a person, never a new account.</summary>
public static class SeasonOffice
{
    public const string Appointed = "RotaAppointed", Withdrawn = "RotaWithdrawn";
    public const string Short = "RotaUncovered", Delivered = "RotaDelivered", Delayed = "RotaWaiting",
        Failed = "RotaUnfilled", Refused = "RotaDeclined", FollowUp = "RotaFollowUp";
    public const string Joined = "RotaVolunteer", Veteran = "RotaElder", Retired = "RotaRetired",
        Leave = "RotaLeave", Returned = "RotaReturn", Resigned = "RotaResigned";
    public const string Dispute = "RotaGrievance", Repaired = "RotaRepaired";
    public const int ReviewDays = 35;
    public static int ContactLimit(Character person) => person.Skills.Contains(CharacterSkill.Logistics) ? 4 : 2;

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
    public static bool IsOutcome(string type) => type is Delivered or Delayed or Failed or Refused or Short or FollowUp;
    public static bool IsReview(string type) => type is Joined or Veteran or Retired or Leave or Returned
        or Resigned or Dispute or Repaired;
}
