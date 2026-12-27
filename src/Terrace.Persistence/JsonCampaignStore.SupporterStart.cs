using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateSupporterStart(WorldState world,int version)
    {
        ValidateOpeningShift(world,version);
        var proof=world.History.Where(h=>h.Type==SupporterStart.Evidence).ToArray();
        if(world.Career?.StartAs is not { } option)
        {
            if(proof.Length!=0 || version is SupporterStartVersion or StandOpeningVersion)
                throw new InvalidDataException("A career lost the chosen starting role.");
            return;
        }
        var c=world.Career;
        var expected=option.Entry(c);
        if(version<SupporterStartVersion || proof is not [var row] || option.Person!=c.CharacterId ||
           world.Characters[option.Person].ClubAffinity!=option.Club || !Enum.IsDefined(option.Route) ||
           version==StandOpeningVersion && !option.IsStandOpening() ||
           option.IsStandOpening() && (version<StandOpeningVersion || !ConsistentStandStart(world,c,option)) ||
           option.Known<0 || option.Known>=world.Characters.Count || (option.Group==null)!=(option.Status==null) ||
           option.Group is { } group && (!world.Organizations.TryGetValue(group,out var original) ||
               original.ClubId!=option.Club || !WorldState.IsCurrentMember(option.Status!.Value)) ||
           option.Route is StartingRoute.Casual or StartingRoute.Artist && option.Group!=null ||
           option.Route is StartingRoute.Active or StartingRoute.Organizer && option.Group==null ||
           row.Id!=expected.Id || row.Date!=expected.Date || row.RestrictedTo is not {Count:0} ||
           row.Description!=expected.Description || row.Provenance!=expected.Provenance ||
           !row.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds))
            throw new InvalidDataException("Invalid supporter, club or opening context.");
    }
}
