using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public SportingMemory RecordSportingMemory(SportingFigure figure,EventId source,string note,bool following = true)
    {
        var career = ActiveCareer();
        var entry = new SportingMemory(career.SportingMemories?.Count ?? 0,_world.CurrentDate,figure,source,note,following);
        var earlier = career.SportingMemories?.FindLast(m => m.Figure == figure);
        bool verified = figure.Badge == SquadPlayer.Register
            ? career.KitReports?.Find(r => r.Record == source) is { } report && entry.CanFollowPlayer(earlier,report)
            : career.Sport?.Find(s => s.Record == source) is { } game && entry.CanFollow(earlier,game);
        if (!verified)
            throw new InvalidOperationException("This sporting memory has no eligible source or is unchanged.");
        var proof = entry.Entry(career);
        if (_world.History.Any(h => h.Id == proof.Id)) throw new InvalidOperationException("Duplicate sporting memory.");
        (career.SportingMemories ??= []).Add(entry);
        _world.History.Add(proof);
        return entry;
    }
}
