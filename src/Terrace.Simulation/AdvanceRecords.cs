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
        private readonly Dictionary<DateOnly,List<int>> _byDate = [];
        private int _fixtureCount;
        private readonly Dictionary<FixtureId, List<int>> _plans = [];
        private int _planCount;
        private readonly Dictionary<string, List<HistoricalEvent>> _evidence = new()
        {
            [SupporterIntake.HistoryType] = [], [NpcIntroductionType] = [],
            [NpcSupporterRoleType] = [], [NpcSupporterDutyType] = [],
            [CityOuting.Notice] = [], [CityOuting.Held] = [], [ResidentShift.Type] = [],
            [ResidentCover.Accepted] = [], [ResidentCover.Worked] = [], [ResidentCover.Released] = []
        };
        private readonly Dictionary<(OrganizationId Group, CharacterId Person), HistoricalEvent> _lastService = [];
        private int _historyCount;
        private HashSet<EventId>? _seen;
        private IntroductionBook? _book;
        private List<(LeagueSeason Season,DateOnly Opening)>? _openings;
        private (int Seasons,int Fixtures) _calendarSize;

        // Only opening dates and participants are used, never results or final standings.
        // Qualification, promotion and a new intake calendar can append fixtures mid-advance.
        public List<(LeagueSeason Season,DateOnly Opening)> Openings(
            Func<List<(LeagueSeason Season,DateOnly Opening)>> read)
        {
            var size=(world.Seasons.Count,world.Fixtures.Count);
            if (_openings==null || _calendarSize!=size)
            {
                _openings=read();
                _calendarSize=size;
            }
            return _openings;
        }

        public HashSet<EventId> HistoryKeys()
        {
            _seen ??= world.History.Select(h=>h.Id).ToHashSet();
            RefreshEvidence();
            return _seen;
        }

        public IntroductionBook Introductions()
        {
            RefreshEvidence();
            if (_book!=null) return _book;
            _book=new IntroductionBook(world);
            foreach (var h in _evidence[SupporterIntake.HistoryType]) _book.Read(h);
            foreach (var h in _evidence[NpcIntroductionType]) _book.Read(h);
            return _book;
        }

        private void RefreshSchedule()
        {
            while (_fixtureCount < world.Fixtures.Count)
            {
                var fixture=world.Fixtures[_fixtureCount];
                _fixtures.Add(fixture.Id, _fixtureCount);
                if (!_byDate.TryGetValue(fixture.Date,out var entries)) _byDate[fixture.Date]=entries=[];
                entries.Add(_fixtureCount++);
            }
        }

        public IReadOnlyList<int> On(DateOnly day)
        {
            RefreshSchedule();
            return _byDate.TryGetValue(day,out var slots)?slots:Array.Empty<int>();
        }

        public Fixture? Fixture(FixtureId id)
        {
            RefreshSchedule();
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
                _seen?.Add(item.Id);
                _book?.Read(item);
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

    // Take the same ordered snapshot as the small-world path. Qualification
    // can append fixtures during play and settlement replaces records in place.
    private (int Index,Fixture Fixture)[] FixturesDue(DateOnly day)
    {
        List<(int,Fixture)>? due=null;
        if (_advancing==null)
        {
            for (var i=0;i<_world.Fixtures.Count;i++)
            {
                var game=_world.Fixtures[i];
                if(game.Date==day && game.Result==null) (due??=[]).Add((i,game));
            }
        }
        else
        {
            var slots=_advancing.On(day);
            for (var n=0;n<slots.Count;n++)
            {
                var i=slots[n];
                var game=_world.Fixtures[i];
                if(game.Result==null) (due??=[]).Add((i,game));
            }
        }
        return due?.ToArray() ?? [];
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
