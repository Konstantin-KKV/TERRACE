using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public ClubOrigin? PreviewClubOrigin(ClubReason reason)
    {
        var career = ActiveCareer();
        return career.Origin == null ? ClubOrigin.Recall(_world,career,reason,_world.CurrentDate,_=>true) : null;
    }

    public ClubOrigin RecordClubOrigin(ClubOrigin memory)
    {
        var career = ActiveCareer();
        if (PreviewClubOrigin(memory.Reason) != memory || PersonalFreeHours(memory.On)<1)
            throw new InvalidOperationException("Recheck the original home stamp, family visit and free time.");
        var proof=AddPersonalHistory(ClubOrigin.Evidence,memory.Caption(),memory.References(career.CharacterId));
        return career.Origin = memory with { Record=proof.Id };
    }
}
