using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateSportingMemories(WorldState world,int version)
    {
        var career = world.Career;
        var memories = career?.SportingMemories;
        if (memories is { Count: 0 } || memories != null && version < SportingMemoryVersion ||
            memories == null && version == SportingMemoryVersion)
            throw new InvalidDataException("Incompatible sporting memories.");
        var settled = new Dictionary<EventId,CourtSession>();
        if (memories != null)
            foreach (var session in career!.Sport ?? [])
                if (session is { Result: CourtResult.Completed, Record: { } source } && !settled.TryAdd(source,session))
                    throw new InvalidDataException("A sporting record is duplicated.");
        var seen = new HashSet<EventId>();
        var prior = new Dictionary<SportingFigure,SportingMemory>();
        int n = 0;
        foreach (var note in world.History)
        {
            if (note.Type == CourtSession.Settled && memories != null) seen.Add(note.Id);
            if (note.Type != SportingMemory.Evidence) continue;
            if (career == null || memories == null || n >= memories.Count || memories[n] is not { } memory ||
                memory.Sequence != n || memory.Day < career.StartedOn || memory.Day > world.CurrentDate ||
                n > 0 && memory.Day < memories[n-1].Day || !seen.Contains(memory.Source) ||
                !settled.TryGetValue(memory.Source,out var session) || !memory.CanFollow(prior.GetValueOrDefault(memory.Figure),session))
                throw new InvalidDataException("Missing, invalid or out-of-order sporting memory.");
            var proof = memory.Entry(career);
            if (proof.Id != note.Id || proof.Date != note.Date || proof.Description != note.Description ||
                proof.Provenance != note.Provenance || note.RestrictedTo is not { Count: 0 } ||
                note.RelatedEntityIds == null || !note.RelatedEntityIds.SequenceEqual(proof.RelatedEntityIds))
                throw new InvalidDataException("Altered private sporting receipt.");
            prior[memory.Figure] = memory;
            ++n;
        }
        if (n != (memories?.Count ?? 0)) throw new InvalidDataException("Incomplete sporting memory register.");
    }
}
