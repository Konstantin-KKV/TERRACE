using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public void SetPersonalMark(string plate,SymbolContext context,int strength)
    {
        var career = ActiveCareer();
        if (!Enum.IsDefined(context) || strength is < -2 or > 2 || career.SymbolStrength(plate,context) == strength ||
            !SymbolRegistry.Notebook(_world,_world.CurrentDate).Any(p => p.Id == plate))
            throw new InvalidOperationException("The private symbol choice is unavailable or unchanged.");
        var choice = new SymbolChoice(career.SymbolChoices?.Count ?? 0,_world.CurrentDate,plate,context,strength);
        var receipt = choice.Entry(career);
        if (_world.History.Any(e => e.Id == receipt.Id)) throw new InvalidOperationException("Duplicate choice.");
        (career.SymbolChoices ??= []).Add(choice);
        _world.History.Add(receipt);
    }
}
