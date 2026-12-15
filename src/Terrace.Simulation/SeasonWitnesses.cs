using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    // One season review only. The underlying paid plans, people, and history
    // are always retained, including when a group moves into the foreground.
    private sealed class SeasonWitnesses
    {
        private readonly HashSet<OrganizationId> _foreground = [];
        private readonly Dictionary<(MatchdayPlanId, MatchdayPlanId), CharacterId[]> _remote = [];

        public SeasonWitnesses(WorldState world)
        {
            if (world.SelectedOrganizationId is { } selected) _foreground.Add(selected);
            if (world.Career is { } player)
                foreach (var group in world.Organizations.Values)
                    if (group.Members.TryGetValue(player.CharacterId, out var role) && WorldState.IsCurrentMember(role))
                        _foreground.Add(group.Id);
            // Active affiliates share the player's register. Ordinary sightings
            // alone should not bring an entire league into the foreground.
            var home = _foreground.ToHashSet();
            foreach (var branch in world.RegionalBranches.Where(b => b.IsAffiliated))
            {
                if (home.Contains(branch.ParentId)) _foreground.Add(branch.BranchOrganizationId);
                if (home.Contains(branch.BranchOrganizationId)) _foreground.Add(branch.ParentId);
            }
        }

        public IEnumerable<CharacterId> Returning(MatchdayPlan a, MatchdayPlan b)
        {
            IEnumerable<CharacterId> InOrder() => a.Outcome!.Attendees.Intersect(b.Outcome!.Attendees).OrderBy(id => id.Value);
            if (_foreground.Contains(a.OrganizationId)) return InOrder();

            // The other side can disqualify at most one witness (the same
            // person on both sides). The two lowest distinct IDs therefore
            // give exactly the same first eligible witness as a full scan.
            var pair = a.Id.Value.CompareTo(b.Id.Value) < 0 ? (a.Id, b.Id) : (b.Id, a.Id);
            if (!_remote.TryGetValue(pair, out var candidates))
                _remote.Add(pair, candidates = InOrder().Take(2).ToArray());
            return candidates;
        }
    }
}
