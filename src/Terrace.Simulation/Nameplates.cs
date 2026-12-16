using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public void SetSignature(string nickname, bool share, NameOrigin origin = NameOrigin.Chosen, EventId? source = null)
    {
        var career = ActiveCareer();
        var last = career.CurrentName;
        var card = new Nameplate(career.Names?.Count ?? 0,_world.CurrentDate,nickname,share,origin,source);
        if (!card.Permitted(Nameplate.Earned(_world,career)) || last?.From > _world.CurrentDate ||
            (last?.Nickname ?? "") == nickname && (last?.Public ?? false) == share)
            throw new InvalidOperationException("Choose a different valid signature with its original source.");
        var note = card.Entry(career);
        if (_world.History.Any(e => e.Id == note.Id))
            throw new InvalidOperationException("The private name record already exists.");
        (career.Names ??= []).Add(card);
        _world.History.Add(note);
    }
}
