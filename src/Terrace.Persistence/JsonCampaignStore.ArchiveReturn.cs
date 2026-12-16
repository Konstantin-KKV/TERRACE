using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateArchiveReturns(WorldState world)
    {
        ArchiveReturn? letter = null;
        var seen = new HashSet<EventId>();
        foreach (var h in world.History.Where(h => h.Type is ArchiveReturn.Asked or ArchiveReturn.Signed or ArchiveReturn.Passed))
        {
            if (world.Career is not { } career || h.Date > world.CurrentDate ||
                h.Provenance != DataProvenance.Simulated || IndexFor(world).History[h.Id].Count != 1)
                throw new InvalidDataException("A joint archive request requires a dated career.");
            if (h.Type == ArchiveReturn.Asked)
            {
                if (letter != null && h.Date <= letter.Until || h.RelatedEntityIds.Count != 7 ||
                    ArchiveReturn.At(world,new(h.RelatedEntityIds.ElementAt(2)),h.Date) is not { } offer ||
                    !seen.Add(offer.Lesson))
                    throw new InvalidDataException("The joint archive has no unique lesson and two shared returns.");
                letter = offer;
            }
            if (letter == null || h.Date < letter.On || h.Date > letter.Until)
                throw new InvalidDataException("The archive has no open request.");
            var proof = letter.Entry(h.Type,h.Date);
            if (!letter.SameTenure(world,h.Id) || proof.Id != h.Id || h.Description != proof.Description ||
                !h.RelatedEntityIds.SequenceEqual(proof.RelatedEntityIds) ||
                h.RestrictedTo == null || !h.RestrictedTo.SequenceEqual(proof.RestrictedTo!))
                throw new InvalidDataException("A joint archive receipt or its audience has changed.");
            if (h.Type == ArchiveReturn.Asked) continue;
            if (h.Type == ArchiveReturn.Signed && !(career.Keepsakes ?? []).Any(k => k.FiledOn == h.Date &&
                    k.FixtureId == letter.Second.FixtureId && k.Kind == letter.Kind))
                throw new InvalidDataException("No matching hour was spent on the joint archive.");
            letter = null;
        }
    }
}
