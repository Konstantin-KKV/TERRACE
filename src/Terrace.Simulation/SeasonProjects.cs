using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public SeasonProject? StoryProject()
    {
        if(_world.Opening is not {} start) return null;
        bool personal=_world.Career?.IsPersonalMode==true;
        if(!personal && !IsPlayerControlled(start.Group)) return null;
        return SeasonProject.Read(_world,personal,_world.CurrentDate,_world.History.Count,
            _world.SeasonNotes.Where(n=>n.Personal==personal).ToArray());
    }

    public SeasonNote ChangeStoryProject(SeasonProject offer,ChapterAction action)
    {
        if(StoryProject() is not {} current || offer==null || offer with { Receipts=current.Receipts }!=current ||
            !offer.Receipts.SequenceEqual(current.Receipts))
            throw new InvalidOperationException("Recheck this story and its dates.");
        var note=current.Decide(action,_world.CurrentDate);
        _world.SeasonNotes.Add(note);
        _world.History.Add(note.Paper());
        return note;
    }
}
