using Terrace.Core;

namespace Terrace.Application;

public enum HonoursScope { Local, National, International, Members }
public enum Distinction { Voices, Display, Community, Sport, Travel, Service, Creator, Archive, Editor }

/// <summary>Source is the settled project, never a quote, a scheduled event or a roster as it stands today.</summary>
public sealed record Citation(EventId Source, DateOnly Day, string Title, FixtureId? Fixture, int? Place = null);
public sealed record Nomination(Distinction Category, OrganizationId Group, CharacterId? Contributor, int Merit,
    IReadOnlyList<Citation> Evidence, bool Awarded, int PreviousWins);

public sealed record PressRecap(int Shared,int Letters,int HandedOut,FixtureId? Highlight,EventId? Source,
    DateOnly? Day,string? MostRead,FanzineIssueId? Issue,int Readers);

public sealed record YearFigures(DateOnly From,DateOnly Through,int Visits,int Away,int Projects,int Publications,
    int Admissions,int Departures,int Duties,int Contacts,decimal Income,decimal Expenses,
    int ClubProjects,int LocalProjects,int CountryProjects)
{
    public bool FullYear => From.DayOfYear == 1 && Through.Month == 12 && Through.Day == 31;
}

/// <summary>
/// Calendar-year editions are projections of immutable receipts. One opening indexes
/// all years. The same index serves the selected period, comparison and repeat winners.
/// </summary>
public sealed class SupporterYearbook
{
    private sealed record Work(Distinction Category,OrganizationId Group,CharacterId? Person,Citation Proof);
    private sealed class Totals
    {
        public int Visits, Away, Projects, Publications, Admissions, Departures, Duties, Contacts;
        public decimal Income, Expenses;
        public int Shared, Letters, HandedOut, Readers;
        public Dispatch? Highlight;
        public FanzineIssue? Circulated;
        public HashSet<EventId> Club = [], Local = [], Country = [];
    }
    private readonly Dictionary<int,Totals> _totals = [];
    private readonly Dictionary<(int,HonoursScope),List<Nomination>> _editions = [];
    private readonly DateOnly _from, _today;
    public IReadOnlyList<int> Years { get; }
    public string Locality { get; }
    public string? Country { get; }
    public bool Personal { get; }
    public IEnumerable<HonoursScope> Scopes => Enum.GetValues<HonoursScope>().Where(s =>
        (s != HonoursScope.Members || !Personal) && (s != HonoursScope.National || Country != null));

    public static SupporterYearbook ForGroup(WorldState world,OrganizationId group)
    {
        if (world.SelectedOrganizationId != group || world.Career?.IsPersonalMode == true)
            throw new InvalidOperationException("The private season book belongs to the active group.");
        return new(world,world.Organizations[group].ClubId,group,null);
    }

    public static SupporterYearbook ForCareer(WorldState world,CharacterId person)
    {
        if (world.Career is not { IsPersonalMode: true } career || career.CharacterId != person)
            throw new InvalidOperationException("The annual journal belongs to the active supporter.");
        return new(world,world.Characters[person].ClubAffinity,null,career);
    }

    public YearFigures Review(int year)
    {
        if (year < _from.Year || year > _today.Year) throw new ArgumentOutOfRangeException(nameof(year));
        var t = _totals.GetValueOrDefault(year) ?? new();
        return new(year == _from.Year ? _from : new DateOnly(year,1,1),
            year == _today.Year ? _today : new DateOnly(year,12,31),
            t.Visits,t.Away,t.Projects,t.Publications,t.Admissions,t.Departures,t.Duties,t.Contacts,
            t.Income,t.Expenses,t.Club.Count,t.Local.Count,t.Country.Count);
    }

    // The day a response arrived belongs to its own edition, even across New Year.
    // The link opens the original with its explicitly dated subsequent annotations.
    public PressRecap? Correspondence(int year)
    {
        if (!Personal || !_totals.TryGetValue(year,out var t) || t.Shared + t.Letters + t.HandedOut == 0) return null;
        var post = t.Highlight?.Post;
        bool answered = post?.Reply?.Day.Year == year;
        return new(t.Shared,t.Letters,t.HandedOut,t.Highlight?.Fixture,
            answered ? post!.Reply!.Id : post?.Id,answered ? post!.Reply!.Day : post?.Day,
            t.Circulated?.Title,t.Circulated?.Id,t.Readers);
    }

    public IReadOnlyList<Nomination> Edition(int year,HonoursScope scope) =>
        _editions.TryGetValue((year,scope),out var list) ? list : [];

    private SupporterYearbook(WorldState world,ClubId club,OrganizationId? owner,PersonalCareer? career)
    {
        Personal = career != null;
        _today = world.CurrentDate;
        _from = career?.StartedOn ?? world.History.FirstOrDefault(e => e.Type == "CampaignStarted")?.Date
            ?? world.History.Select(e => e.Date).DefaultIfEmpty(_today).Min();
        Years = Enumerable.Range(_from.Year,_today.Year - _from.Year + 1).Reverse().ToArray();
        Locality = world.Clubs[club].City;
        var country = world.CountryOf(club);
        Country = country?.Name;
        var events = world.History.Where(h => h.Date.Year >= _from.Year && h.Date <= _today).ToDictionary(h => h.Id);
        var work = new List<Work>();
        Totals At(DateOnly date)
        {
            if (!_totals.TryGetValue(date.Year,out var t)) _totals.Add(date.Year,t = new());
            return t;
        }
        bool Valid(EventId id,DateOnly day,string type,Guid entity,bool published) =>
            events.TryGetValue(id,out var row) && row.Date == day && row.Type == type &&
            row.RelatedEntityIds.Contains(entity) &&
            (published ? row.RestrictedTo == null : owner != null &&
                (row.RestrictedTo?.Contains(owner.Value) ?? row.RelatedEntityIds.Contains(owner.Value.Value)));
        static bool Fiction(DataProvenance value) => value is DataProvenance.Fictional or DataProvenance.Simulated;
        void Credit(OrganizationId group,Distinction category,Citation proof,CharacterId? person = null)
        {
            if (person is { } member && (owner != group || !world.Characters.TryGetValue(member,out var supporter)
                || !Fiction(supporter.Provenance))) return;
            if (world.Organizations.TryGetValue(group,out var organization) && Fiction(organization.Provenance))
                work.Add(new(category,group,person,proof));
        }

        // Public nominations use only the three unrestricted project outcome types
        // also admitted by the simulation's public newspaper. Names stay in the local
        // members' book. A willing partner receives credit only when it participated.
        void PublicProject(OrganizationId group,Distinction category,Citation proof,IReadOnlyList<CharacterId> people)
        {
            if (people.Count == 0) return;
            Credit(group,category,proof);
            if (owner == group || career != null && proof.Day >= _from && people.Contains(career.CharacterId)) At(proof.Day).Projects++;
            foreach (var member in people)
                Credit(group,Distinction.Service,proof,member);
        }
        foreach (var c in world.ChantPlans)
            if (c.Outcome is { Performance: ChantPerformance.Coordinated } o &&
                Valid(o.HistoryId,o.PerformedOn,"ChantPerformance",c.Id.Value,true))
                PublicProject(c.OrganizationId,Distinction.Voices,new(o.HistoryId,o.PerformedOn,c.MotifName,c.FixtureId),o.Voices);
        foreach (var project in world.CommunityEvents)
            if (project.Outcome is { Result: CommunityEventResult.Completed } o &&
                Valid(o.HistoryId,o.Date,"CommunityEventResolved",project.Id.Value,true))
            {
                var sport = project.Kind == CommunityEventKind.Tournament;
                if (sport && o.TournamentPlace is not (>= 1 and <= 4)) continue;
                PublicProject(project.OrganizationId,sport ? Distinction.Sport : Distinction.Community,
                    new(o.HistoryId,o.Date,project.Name,null,o.TournamentPlace),o.Participants);
            }
        var designers = world.StandDesigns.ToDictionary(d => d.Id,d => d.DesignerId);
        foreach (var display in world.Choreographies)
            if (display.Outcome is { Result: ChoreographyResult.Complete } o &&
                Valid(o.HistoryId,o.ResolvedOn,"ChoreographyOutcome",display.Id.Value,true))
            {
                var proof = new Citation(o.HistoryId,o.ResolvedOn,display.LayoutLabel,display.FixtureId);
                PublicProject(display.OrganizationId,Distinction.Display,proof,o.OrganizerParticipants);
                if (display.Partner is { } partner)
                    PublicProject(partner.OrganizationId,Distinction.Display,proof,o.PartnerParticipants);
                if (display.Design is { } terms && designers.GetValueOrDefault(terms.DesignId) is { } designer)
                    Credit(display.OrganizationId,Distinction.Creator,proof,designer);
            }
        if (owner is { } id)
        {
            foreach (var item in world.MatchdayPlans)
            {
                if (item.OrganizationId != id || item.Outcome is not { Attendance: > 0 } o ||
                    !Valid(o.HistoryId,o.ResolvedOn,"MatchdayOutcome",item.Id.Value,false)) continue;
                At(o.ResolvedOn).Visits++;
                if (item.Venue != MatchdayVenue.Away) continue;
                At(o.ResolvedOn).Away++;
                foreach (var member in o.Attendees)
                    Credit(id,Distinction.Travel,new(o.HistoryId,o.ResolvedOn,"",item.FixtureId),member);
            }
            foreach (var b in world.Banners.Where(b => b.OwnerId == id))
                foreach (var display in b.Appearances)
                    if (Valid(display.HistoryId,display.Date,"BannerDisplayed",b.Id.Value,false))
                    {
                        var proof = new Citation(display.HistoryId,display.Date,b.Name,display.FixtureId);
                        Credit(id,Distinction.Creator,proof,b.CreatorId);
                        // Credit the preserved object to the group, not a presumed restorer.
                        if (b.Restorations.Any(r => r.On < display.Date))
                            Credit(id,Distinction.Archive,proof);
                    }
            var issues = world.FanzineIssues.Where(i => i.OrganizationId == id).ToDictionary(i => i.Id.Value);
            foreach (var row in events.Values)
            {
                if (row.Type == FanzineCatalog.HistoryType && issues.ContainsKey(row.RelatedEntityIds.FirstOrDefault()))
                    At(row.Date).Publications++;
                if (row.Type == FanzineCatalog.DistributionHistory && row.RestrictedTo?.Contains(id) == true &&
                    issues.TryGetValue(row.RelatedEntityIds.FirstOrDefault(),out var issue) &&
                    issue.EditorId is { } editor && world.CirculationOf(issue) is { Readers.Count: > 0 } delivery &&
                    row.RelatedEntityIds.SequenceEqual(delivery.Evidence(issue)))
                    Credit(id,Distinction.Editor,new(row.Id,row.Date,issue.Title,issue.Handout),editor);
                if (!row.RelatedEntityIds.Contains(id.Value) || row.RestrictedTo != null && !row.RestrictedTo.Contains(id)) continue;
                if (row.Type == "NpcAwayMemberLeft") At(row.Date).Departures++;
                if (row.Type is "LeadershipSuccession" or "MembershipChanged") At(row.Date).Duties++;
            }
            foreach (var bid in world.MembershipCandidacies)
                if (bid.OrganizationId == id && bid.AdmittedBy != null && bid.ResolvedOn is { } on &&
                    bid.ResolutionHistoryId is { } receipt && events.ContainsKey(receipt)) At(on).Admissions++;
        }
        else if (career != null)
        {
            foreach (var stamp in world.PassportStamps)
                if (stamp.CharacterId == career.CharacterId && stamp.Date >= _from && events.ContainsKey(stamp.HistoryId))
                {
                    At(stamp.Date).Visits++;
                    if (stamp.Venue == MatchdayVenue.Away) At(stamp.Date).Away++;
                }
            foreach (var report in career.Press?.Reports ?? [])
            {
                if (report.Published is not { } printed || !events.ContainsKey(printed.Id)) continue;
                At(printed.Day).Publications++;
                if (report.Post is not { } post || !events.ContainsKey(post.Id)) continue;
                var shared = At(post.Day);
                shared.Shared++;
                shared.Highlight ??= report;
                if (post.Reply is not { } reply || !events.ContainsKey(reply.Id)) continue;
                var letters = At(reply.Day);
                letters.Letters++;
                if (letters.Letters == 1) letters.Highlight = report;
            }
            var authored = world.FanzineIssues.Where(i => i.EditorId == career.CharacterId &&
                i.PublishedOn >= _from && events.ContainsKey(i.HistoryId)).ToDictionary(i => i.Id.Value);
            foreach (var issue in authored.Values) At(issue.PublishedOn).Publications++;
            if (authored.Count > 0)
                foreach (var receipt in events.Values.Where(h => h.Type == FanzineCatalog.DistributionHistory))
                {
                    if (!authored.TryGetValue(receipt.RelatedEntityIds.FirstOrDefault(),out var issue) ||
                        receipt.RestrictedTo?.Contains(issue.OrganizationId) != true ||
                        world.CirculationOf(issue) is not { Readers.Count: > 0 } delivery ||
                        !receipt.RelatedEntityIds.SequenceEqual(delivery.Evidence(issue))) continue;
                    var copies = At(receipt.Date);
                    copies.HandedOut += delivery.Readers.Count;
                    if (copies.Readers >= delivery.Readers.Count) continue;
                    copies.Circulated = issue;
                    copies.Readers = delivery.Readers.Count;
                }
            foreach (var duty in career.Duties ?? [])
                if (events.ContainsKey(duty.Record)) At(duty.Day).Duties++;
            foreach (var c in career.Commitments)
                if (c.Counterpart != null && events.ContainsKey(c.RecordId)) At(c.On).Contacts++;
        }

        var account = (owner?.Value ?? career!.CharacterId.Value).ToString();
        var restricted = world.RestrictedFunds.Where(f => owner == f.HolderId).SelectMany(f => f.Movements)
            .Where(m => m.Kind != FundMovementKind.Released).Select(m => m.TransactionId).ToHashSet();
        foreach (var t in world.Transactions)
            if (t.Date >= _from && t.Date <= _today && (t.Source == account || t.Destination == account) && !restricted.Contains(t.Id))
            {
                if (t.Amount > 0) At(t.Date).Income += t.Amount;
                else At(t.Date).Expenses -= t.Amount;
            }

        var pools = new Dictionary<HonoursScope,List<Work>>();
        foreach (var scope in Scopes) pools.Add(scope,[]);
        foreach (var note in work)
        {
            if (note.Person != null || note.Category == Distinction.Archive)
            {
                pools[HonoursScope.Members].Add(note);
                continue;
            }
            var candidate = world.Organizations[note.Group].ClubId;
            var t = At(note.Proof.Day);
            if (candidate == club) t.Club.Add(note.Proof.Source);
            var nation = world.CountryOf(candidate);
            if (world.Clubs[candidate].City == Locality && country?.Id == nation?.Id)
            {
                pools[HonoursScope.Local].Add(note);
                t.Local.Add(note.Proof.Source);
            }
            if (country != null && nation?.Id == country.Id)
            {
                pools[HonoursScope.National].Add(note);
                t.Country.Add(note.Proof.Source);
            }
            if (nation != null) pools[HonoursScope.International].Add(note);
        }
        foreach (var (scope,entries) in pools)
        {
            var wins = new Dictionary<(Distinction,OrganizationId,CharacterId?),int>();
            foreach (var year in entries.GroupBy(w => w.Proof.Day.Year).OrderBy(g => g.Key))
            {
                // A lone country can present domestic work but cannot award itself an international title.
                var edition = new List<Nomination>();
                foreach (var field in year.GroupBy(w => w.Category).OrderBy(f => f.Key))
                {
                    var candidates = field.GroupBy(w => (w.Group,w.Person)).Select(group =>
                    {
                        var proof = group.Select(w => w.Proof).DistinctBy(p => p.Source)
                            .OrderBy(p => p.Place).ThenByDescending(p => p.Day).ThenBy(p => p.Source.Value).ToArray();
                        var merit = field.Key == Distinction.Sport ? 5 - proof[0].Place!.Value : proof.Select(p => p.Day).Distinct().Count();
                        return new Nomination(field.Key,group.Key.Group,group.Key.Person,merit,proof,false,
                            wins.GetValueOrDefault((field.Key,group.Key.Group,group.Key.Person)));
                    }).OrderByDescending(n => n.Merit).ThenBy(n => n.Group.Value).ThenBy(n => n.Contributor?.Value).ToArray();
                    var eligible = year.Key < _today.Year && (scope != HonoursScope.International ||
                        field.Select(item => world.CountryOf(world.Organizations[item.Group].ClubId)!.Id).Distinct().Skip(1).Any());
                    foreach (var entry in candidates)
                    {
                        var winner = eligible && entry.Merit == candidates[0].Merit;
                        if (winner) wins[(entry.Category,entry.Group,entry.Contributor)] = entry.PreviousWins + 1;
                        edition.Add(entry with { Awarded = winner });
                    }
                }
                _editions.Add((year.Key,scope),edition);
            }
        }
    }
}
