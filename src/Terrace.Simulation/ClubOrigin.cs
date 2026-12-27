using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public ClubOrigin? PreviewClubOrigin(ClubReason reason)
    {
        var career = ActiveCareer();
        return career.Origin == null ? ClubOrigin.Recall(_world,career,reason,_world.CurrentDate,_=>true) : null;
    }

    public ClubOrigin? PreviewFormerTown(int index)
    {
        var career=ActiveCareer();
        return career.Origin==null ? ClubOrigin.Recall(_world,career,ClubReason.FormerTown,
            _world.CurrentDate,_=>true,index) : null;
    }

    public ClubOrigin RecordClubOrigin(ClubOrigin memory)
    {
        var career = ActiveCareer();
        ArgumentNullException.ThrowIfNull(memory);
        var current=memory.FormerTown is { } address ? PreviewFormerTown(address.Index) : PreviewClubOrigin(memory.Reason);
        if (current != memory || PersonalFreeHours(memory.On)<1)
            throw new InvalidOperationException("Recheck the original home stamp, family visit and free time.");
        var proof=AddPersonalHistory(ClubOrigin.Evidence,memory.Caption(),memory.References(career.CharacterId));
        return career.Origin = memory with { Record=proof.Id };
    }
}
