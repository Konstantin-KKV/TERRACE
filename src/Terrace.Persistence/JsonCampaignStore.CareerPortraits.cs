using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateCareerPortraits(WorldState world,int version)
    {
        var career=world.Career;
        var entries=world.History.Where(h=>h.Type==CareerPortrait.Evidence).ToArray();
        if (career?.Portraits is not { } rows)
        {
            if (version==PortraitVersion || entries.Length!=0) throw new InvalidDataException("Missing portrait register.");
            return;
        }
        if (version<PortraitVersion || rows.Count==0 || rows.Count!=entries.Length ||
            !CareerPortrait.Available(world.Characters[career.CharacterId]))
            throw new InvalidDataException("Invalid portrait owner or unsupported catalogue.");
        CareerPortrait? previous=null;
        foreach(var (row,e) in rows.Zip(entries))
        {
            if (row==null || !row.Follows(career,world.CurrentDate,previous))
                throw new InvalidDataException("Invalid portrait or date.");
            var proof=row.Entry(career);
            if (e.Id!=proof.Id || e.Date!=proof.Date || e.Description!=proof.Description ||
                e.RestrictedTo is not {Count:0} || e.Provenance!=proof.Provenance ||
                !e.RelatedEntityIds.SequenceEqual(proof.RelatedEntityIds))
                throw new InvalidDataException("Changed private portrait receipt.");
            previous=row;
        }
    }
}
