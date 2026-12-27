using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateSelfRecords(WorldState world, int version)
    {
        var career = world.Career;
        var changes = career?.Descriptions;
        if (changes is { Count: 0 } || changes != null && version < SelfRecordVersion ||
            changes == null && version == SelfRecordVersion)
            throw new InvalidDataException("Incompatible personal reflection register.");
        var extended=changes?.Any(r=>r?.Description?.HasOrigins==true)==true;
        if (extended ? version<FormerHomeVersion : version==FormerHomeVersion)
            throw new InvalidDataException("Incompatible former residence register.");
        var names=changes?.Any(r=>r?.Description?.PrivateNames!=null)==true;
        if (names ? version<PersonalNamesVersion : version==PersonalNamesVersion)
            throw new InvalidDataException("Incompatible personal names.");
        if (changes?.Any(r=>r?.View?.InstructBallot==true)==true
            ? version<BallotInstructionVersion : version==BallotInstructionVersion)
            throw new InvalidDataException("Incompatible personal ballot instructions.");
        PrivateParticulars? previousDetails=null;
        int n = 0;
        var previous = SelfDescription.Blank;
        var beliefs = new Dictionary<CivicTopic,Conviction>();
        foreach (var note in world.History)
        {
            if (note.Type != SelfRecord.Evidence) continue;
            if (career == null || changes == null || n >= changes.Count || changes[n] is not { } entry ||
                entry.Sequence != n || entry.Day < career.StartedOn || entry.Day > world.CurrentDate ||
                n > 0 && entry.Day < changes[n-1].Day || (entry.Description==null?0:1)+(entry.View==null?0:1)+(entry.Particulars==null?0:1)!=1)
                throw new InvalidDataException("Missing, duplicate or out-of-order personal reflection.");
            ++n;
            if (entry.Description is { } data)
            {
                if (!data.ValidFor(world.Characters[career.CharacterId],career) || data.Same(previous))
                    throw new InvalidDataException("Invalid or duplicated self-description.");
                previous = data;
            }
            if (entry.View is { } view)
            {
                if (!view.Valid() || beliefs.GetValueOrDefault(view.Topic)==view)
                    throw new InvalidDataException("Invalid or duplicated opinion.");
                beliefs[view.Topic] = view;
            }
            if (entry.Particulars is { } details)
            {
                if (version<PrivateParticularsVersion || !details.Follows(previousDetails))
                    throw new InvalidDataException("Invalid private particulars revision.");
                previousDetails=details;
            }
            var expected = entry.Entry(career);
            if (note.Id != expected.Id || note.Date != expected.Date || note.Description != expected.Description ||
                note.Provenance != expected.Provenance || note.RestrictedTo is not { Count: 0 } ||
                !note.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds))
                throw new InvalidDataException("An owner-only personal reflection receipt has changed.");
        }
        if (previousDetails==null && version==PrivateParticularsVersion ||
            previousDetails is {Closed:false} && !previousDetails.Matches(career!.Identity))
            throw new InvalidDataException("Private particulars do not match the filed record.");
        if (n != (changes?.Count ?? 0)) throw new InvalidDataException("Missing reflection receipt.");
    }
}
