using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    private void ChooseIndependentRole(MembershipCandidacy bid)
    {
        if (IndependentRole.From(_world,bid) is not { } role ||
            GetCharacter(role.Learner).Skills.Contains(role.Interest) ||
            _world.Career?.CharacterId==role.Learner) return;
        _world.History.Add(role.Receipt());
    }

    private void CompleteIndependentRole(MatchdayPlan plan)
    {
        if (!_world.EventDefinitions.ContainsKey(StandHandover.Review)) return;
        var chosen = _world.History.FirstOrDefault(h=>h.Type==IndependentRole.Chosen &&
            h.RestrictedTo?.Contains(plan.OrganizationId)==true);
        if (chosen==null || chosen.Date>=_world.CurrentDate || _world.CurrentDate.DayNumber-chosen.Date.DayNumber>365) return;
        var learner = new CharacterId(chosen.RelatedEntityIds.ElementAt(1));
        if (plan.Outcome?.Attendees.Contains(learner)!=true ||
            IndependentRole.Find(_world,plan.OrganizationId,learner) is not { } role || role.Venue!=plan.Venue) return;
        var work = role.Practice(_world);
        if (work.Length!=2 || work[1].Id!=plan.Id) return;
        GetCharacter(learner).Skills.Add(role.Interest);
        _world.History.Add(role.Receipt(work));
    }
}
