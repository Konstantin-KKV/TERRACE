using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    // One synchronous advance only. Store list positions, never copies of mutable fixture and plan outcomes.
    // The calendar adds new fixtures, bookings and evidence within the same day. Catch up on each read.
    private AdvanceRecords? _advancing;

    private sealed class AdvanceRecords(WorldState world)
    {
        private readonly Dictionary<FixtureId, int> _fixtures = [];
        private int _fixtureCount;
        private readonly Dictionary<FixtureId, List<int>> _plans = [];
        private int _planCount;
        private readonly Dictionary<string, List<HistoricalEvent>> _evidence = new()
        {
            [SupporterIntake.HistoryType] = [], [NpcIntroductionType] = [],
            [NpcSupporterRoleType] = [], [NpcSupporterDutyType] = []
        };
        private readonly Dictionary<(OrganizationId Group, CharacterId Person), HistoricalEvent> _lastService = [];
        private int _historyCount;

        public Fixture? Fixture(FixtureId id)
        {
            while (_fixtureCount < world.Fixtures.Count)
            {
                _fixtures.Add(world.Fixtures[_fixtureCount].Id, _fixtureCount);
                _fixtureCount++;
            }
            return _fixtures.TryGetValue(id, out var i) ? world.Fixtures[i] : null;
        }

        public IReadOnlyList<int> Plans(FixtureId id)
        {
            while (_planCount < world.MatchdayPlans.Count)
            {
                var key = world.MatchdayPlans[_planCount].FixtureId;
                if (!_plans.TryGetValue(key, out var entries)) _plans.Add(key, entries = []);
                entries.Add(_planCount++);
            }
            return _plans.TryGetValue(id, out var list) ? list : Array.Empty<int>();
        }

        private void RefreshEvidence()
        {
            while (_historyCount < world.History.Count)
            {
                var item = world.History[_historyCount++];
                if (_evidence.TryGetValue(item.Type, out var entries)) entries.Add(item);
                // Review order is the order of the minutes, including two changes on one date.
                // Keep separate roles for a person who has served more than one group.
                if (SeasonOffice.IsReview(item.Type))
                    _lastService[(new OrganizationId(item.RelatedEntityIds.First()),
                        new CharacterId(item.RelatedEntityIds.ElementAt(1)))] = item;
            }
        }

        public IReadOnlyList<HistoricalEvent> Evidence(string type)
        {
            RefreshEvidence();
            return _evidence[type];
        }

        public HistoricalEvent? LatestService(OrganizationId group, CharacterId person)
        {
            RefreshEvidence();
            return _lastService.GetValueOrDefault((group, person));
        }
    }

    private IEnumerable<HistoricalEvent> EvidenceOf(string type) =>
        _advancing != null ? _advancing.Evidence(type) : _world.History.Where(h => h.Type == type);

    private IEnumerable<(MatchdayPlan Plan,int Index)> IndexedPlans(FixtureId id) =>
        _advancing != null ? _advancing.Plans(id).Select(i => (_world.MatchdayPlans[i],i))
            : _world.MatchdayPlans.Select((p,i) => (Plan:p,Index:i)).Where(t => t.Plan.FixtureId == id);

    private IEnumerable<MatchdayPlan> PlansForMatch(FixtureId id) =>
        _advancing != null ? _advancing.Plans(id).Select(i => _world.MatchdayPlans[i])
            : _world.MatchdayPlans.Where(p => p.FixtureId == id);
}
