using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateClubOrigin(WorldState world,int version)
    {
        if (world.Career?.Origin?.FormerTown!=null ? version<FormerTownVersion : version==FormerTownVersion)
            throw new InvalidDataException("Incompatible former-town memory.");
        var proof = world.History.Where(h=>h.Type==ClubOrigin.Evidence).ToArray();
        if (world.Career is not { Origin:{ } story } career)
        {
            if (version == OriginVersion || proof.Length != 0 || world.Career?.OtherClubs?.Any(c=>c?.FamilyStory!=null)==true)
                throw new InvalidDataException("A club origin is missing.");
            return;
        }
        var order = world.History.Select((h,i)=>(h.Id,i)).ToLookup(a=>a.Id,a=>a.i);
        int At(EventId id) => order[id].Count()==1 ? order[id].First() : -1;
        if (version < OriginVersion || proof is not [var note] || story.Record.Value==Guid.Empty ||
            At(story.Record)<0 || note.Id!=story.Record || story.On!=note.Date || story.On>world.CurrentDate ||
            note.RestrictedTo is not { Count:0 } || note.Provenance!=DataProvenance.Simulated ||
            !note.RelatedEntityIds.SequenceEqual(story.References(career.CharacterId)) || note.Description!=story.Caption() ||
            ClubOrigin.Recall(world,career,story.Reason,story.On,id=>At(id)>=0 && At(id)<At(note.Id),story.FormerTown?.Index)
                != story with { Record=default })
            throw new InvalidDataException("Invalid club origin, original attendance or family visit.");
    }
}
