using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateStandReunions(WorldState world, int version)
    {
        var career = world.Career;
        var visits = career?.Commitments.Where(c => c.Reunion != null).ToArray() ?? [];
        var entries = world.History.Where(h => h.Type == "CareerCommitment" &&
            h.Description?.StartsWith(StandReunion.Prefix, StringComparison.Ordinal) == true).ToArray();
        if (visits.Length != entries.Length || (visits.Length > 0 ? version < ReunionVersion : version == ReunionVersion))
            throw new InvalidDataException("A private anniversary requires its own meeting record and save format.");
        if (career == null || visits.Length == 0) return;
        var first = StandReunion.Opening(world,career);
        var unique = new HashSet<DateOnly>();
        var order = world.History.Select((h,i) => (h.Id,i)).ToLookup(a => a.Id, a => a.i);
        int At(EventId id) => order[id].Count() == 1 ? order[id].First() : -1;
        foreach (var (meeting,entry) in visits.Zip(entries))
        {
            var reunion = meeting.Reunion!;
            if (first == null || meeting.OrganizationId is not { } group || meeting.Counterpart is not { } peer ||
                !unique.Add(reunion.Anniversary) || !world.Characters.TryGetValue(peer,out var person) ||
                person.Age(meeting.On) < 18 || world.Characters[career.CharacterId].Age(meeting.On) < 18 ||
                At(reunion.First) < 0 || At(reunion.Later) <= At(reunion.First) || At(reunion.Later) >= At(entry.Id) ||
                At(reunion.Contact) < 0 || At(reunion.Contact) >= At(entry.Id) ||
                StandReunion.From(world,career,first,group,peer,meeting.On) != reunion ||
                meeting != new CareerCommitment(CareerCommitmentKind.MeetSupporter,meeting.On,
                    StandReunion.Hours,entry.Id,group,peer) { Reunion = reunion })
                throw new InvalidDataException("Invalid reunion date, prior conversation or shared attendance.");
            var proof = reunion.Entry(career,meeting.On,group,peer);
            if (entry.Id != proof.Id || entry.Date != proof.Date || entry.Description != proof.Description ||
                entry.Provenance != proof.Provenance || entry.RestrictedTo is not {Count:0} ||
                !entry.RelatedEntityIds.SequenceEqual(proof.RelatedEntityIds))
                throw new InvalidDataException("The private anniversary record changed.");
        }
    }
}
