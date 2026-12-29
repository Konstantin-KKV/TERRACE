using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Application;

public enum HonoursScope { Local, National, International, Members, Regional }
public enum Distinction
{
    Voices, Display, Community, Sport, Travel, Service, Creator, Archive, Editor,
    SmallCrew, LargeCrew, Revival, Exchange, TargetCup, TravelStories, PrintDuel, AnnualHost, Reliability
}

public enum AnnualRole { Artwork, Cup, Organizer, Coach, Donor, Printer }

/// <summary>Private bylines. The source opens the exact career receipt or accepted design.
/// A shared public distinction is attached only to a qualifying performance.</summary>
public sealed record AnnualCredit(AnnualRole Role, DateOnly Day, EventId Source, IReadOnlyList<CharacterId> Partners,
    FixtureId? Fixture = null, int? Place = null, EventId? Display = null, HonoursScope? Award = null,
    IReadOnlyList<CharacterId>? Qualifiers = null, OrganizationId? Entrant = null);

/// <summary>Source is the settled project, never a quote, a scheduled event or a roster as it stands today.</summary>
public sealed record Citation(EventId Source, DateOnly Day, string Title, FixtureId? Fixture, int? Place = null,
    int? Quality = null, int? Crew = null, DateOnly? Established = null);
public sealed record Nomination(Distinction Category, OrganizationId Group, CharacterId? Contributor, int Merit,
    IReadOnlyList<Citation> Evidence, bool Awarded, int PreviousWins);

/// <summary>Units sold in one calendar year. A second sale is a distinct batch,
/// not a second issue. A copy is not evidence of a unique reader.</summary>
public sealed record IssueSales(int Copies,int Issues,int JointCopies,int Best,FixtureId Fixture,EventId Receipt,
    DateOnly SoldOn,string Title,int Tied);

public sealed record PressRecap(int Shared,int Letters,int HandedOut,FixtureId? Highlight,EventId? Source,
    DateOnly? Day,string? MostRead,FanzineIssueId? Issue,int Readers);

public sealed record YearFigures(DateOnly From,DateOnly Through,int Visits,int Away,int Projects,int Publications,
    int Admissions,int Departures,int Duties,int Contacts,decimal Income,decimal Expenses,
    int ClubProjects,int LocalProjects,int CountryProjects)
{
    public int CreativeUses { get; init; }
    public bool IncompleteRoster { get; init; }
    public int RegionProjects { get; init; }
    public bool FullYear => From.DayOfYear == 1 && Through.Month == 12 && Through.Day == 31;
}

/// <summary>
/// Calendar-year editions are projections of immutable receipts. One opening indexes
/// all years. The same index serves the selected period, comparison and repeat winners.
/// </summary>
public sealed partial class SupporterYearbook
{
    private sealed record Work(Distinction Category,OrganizationId Group,CharacterId? Person,Citation Proof);
    private sealed class Totals
    {
        public bool UnknownRoster;
        public int Creative;
        public int Visits, Away, Projects, Publications, Admissions, Departures, Duties, Contacts;
        public decimal Income, Expenses, StartingCash;
        public FinancialTransaction? Inflow, Outflow;
        public int Shared, Letters, HandedOut, Readers;
        public Dispatch? Highlight;
        public FanzineIssue? Circulated;
        public HashSet<EventId> Club = [], Local = [], Region = [], Country = [];
    }
    private readonly Dictionary<int,Totals> _totals = [];
    private readonly Dictionary<int,IssueSales> _sales = [];
    public IssueSales? IndependentSales(int year) => _sales.GetValueOrDefault(year);

    private void IndexSales(PersonalCareer career,IReadOnlyDictionary<EventId,HistoricalEvent> events)
    {
        if (career.Press?.Publication is not { } journal) return;
        var issued=career.Press.Reports.Where(r=>r.Reporter==career.CharacterId &&
            r.Published!=null && events.ContainsKey(r.Published.Id) && r.Post!=null && events.ContainsKey(r.Post.Id))
            .ToDictionary(r=>r.Fixture);
        var counted=new HashSet<EventId>();
        var deliveries=new List<PrintEntry>();
        foreach (var row in journal)
        {
            if (row.Action is not (PrintAction.OpeningSale or PrintAction.LastSale) || row.Sold<=0 ||
                !issued.TryGetValue(row.Fixture,out var article) || !events.TryGetValue(row.Id,out var receipt) ||
                receipt.Type!=IndependentPublication.RecordType || receipt.Date!=row.Day ||
                receipt.RestrictedTo is not {Count:0} || receipt.Provenance!=DataProvenance.Simulated) continue;
            var expected=row.Evidence(career,article);
            if (receipt.Description!=expected.Description || !receipt.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds)
                || !counted.Add(row.Id)) continue;
            deliveries.Add(row);
        }
        foreach (var year in deliveries.GroupBy(r=>r.Day.Year))
        {
            var issues=year.GroupBy(row=>row.Fixture).Select(batch=>
                (Sold:batch.Sum(r=>r.Sold),Last:batch.MaxBy(r=>r.Day)!))
                .OrderByDescending(b=>b.Sold).ThenBy(b=>b.Last.Day).ThenBy(b=>b.Last.Id.Value).ToArray();
            var lead=issues[0];
            var source=lead.Last;
            _sales[year.Key]=new(issues.Sum(b=>b.Sold),issues.Length,year.Where(e=>e.Cover!=null).Sum(e=>e.Sold),
                lead.Sold,source.Fixture,source.Id,source.Day,issued[source.Fixture].Match,
                issues.Count(b=>b.Sold==lead.Sold));
        }
    }

    private readonly Dictionary<int,List<HallCredit>> _halls = [];
    public sealed record HallCredit(SectionPrint Print,string Society,string Section,DateOnly On,EventId Source,
        bool Order,SectionCircuit? Citation);
    public IReadOnlyList<HallCredit> HallBook(int year) =>
        _halls.TryGetValue(year,out var rows) ? rows : [];
    private readonly Dictionary<int,List<AnnualCredit>> _bylines = [];
    public IReadOnlyList<AnnualCredit> Contributions(int year) =>
        _bylines.TryGetValue(year,out var credits) ? credits : [];
    private readonly Dictionary<(int,HonoursScope),List<Nomination>> _editions = [];
    private readonly DateOnly _from, _today;
    private readonly HashSet<OrganizationId> _clubGroups;
    public IReadOnlyList<int> Years { get; }
    public string Locality { get; }
    public string? Country { get; }
    public string? CountryRu { get; }
    public bool Personal { get; }
    public CircuitRegion? Region { get; }
    private static readonly HonoursScope[] Order = [HonoursScope.Local, HonoursScope.Regional,
        HonoursScope.National, HonoursScope.International, HonoursScope.Members];
    public IEnumerable<HonoursScope> Scopes => Order.Where(s =>
        (s != HonoursScope.Regional || Region != null) &&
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
            t.Income,t.Expenses,t.Club.Count,t.Local.Count,t.Country.Count)
            { RegionProjects = t.Region.Count, CreativeUses = t.Creative, IncompleteRoster = t.UnknownRoster };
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

    // A public highlight uses the same winning evidence as the relevant edition.
    // The second clipping gives a different club a voice if the region has other work.
    public Nomination? PublicHighlight(int year,bool acrossRegion) =>
        Edition(year,acrossRegion ? HonoursScope.Regional : HonoursScope.Local)
            .Where(n => n.Contributor == null && _clubGroups.Contains(n.Group) != acrossRegion)
            .OrderByDescending(n => n.Awarded)
            .ThenByDescending(n => n.Category is Distinction.Reliability or Distinction.Revival or Distinction.AnnualHost)
            .ThenByDescending(n => n.Evidence[0].Place == 1 || n.Evidence[0].Quality.HasValue)
            .ThenByDescending(n => n.Evidence[0].Day).ThenBy(n => n.Group.Value).FirstOrDefault();

    public IEnumerable<int> PriorTitles(int year,HonoursScope scope,Nomination candidate) =>
        Years.Where(y => y < year && Edition(y,scope).Any(n => n.Awarded && n.Category == candidate.Category &&
            n.Group == candidate.Group && n.Contributor == candidate.Contributor));

    private SupporterYearbook(WorldState world,ClubId club,OrganizationId? owner,PersonalCareer? career)
    {
        Personal = career != null;
        _today = world.CurrentDate;
        _from = career?.StartedOn ?? world.History.FirstOrDefault(e => e.Type == "CampaignStarted")?.Date
            ?? world.History.Select(e => e.Date).DefaultIfEmpty(_today).Min();
        Years = Enumerable.Range(_from.Year,_today.Year - _from.Year + 1).Reverse().ToArray();
        Locality = world.Clubs[club].City;
        _clubGroups = world.Organizations.Values.Where(o => o.ClubId == club).Select(o => o.Id).ToHashSet();
        var country = world.CountryOf(club);
        Country = country?.Name;
        CircuitRegion? District(ClubId id) => world.Clubs[id].HomeVenueId is { } ground &&
            world.Venues.TryGetValue(ground,out var venue) ? world.RegionFor(venue.CityId) : null;
        // Some registries use one nationwide circuit. Duplicating the same electorate
        // there would give a single achievement two identical titles.
        var district = District(club);
        CountryRu = district?.CountryRu;
        if (district is { } area && world.Circuits.SelectMany(r => r.Regions)
            .Any(other => other.Country == area.Country && other.Id != area.Id &&
                other.Cities.Keys.Any(key => world.Cities.ContainsKey(new CityId(key)))))
            Region = area;
        var regionalClubs = Region == null ? null : world.Clubs.Keys.Where(id => District(id)?.Id == Region.Id).ToHashSet();
        var events = world.History.Where(h => h.Date.Year >= _from.Year && h.Date <= _today).ToDictionary(h => h.Id);
        if (owner is { } stand && SportingSociety.For(world,club) is { } society)
        {
            var shows=new List<SectionPrint>();
            var sources=new List<HallCredit>();
            foreach (var p in world.SectionPrints.Where(p=>p.Owner==stand))
            {
                var fixture=society.Fixture(world.RandomSeed,p.Game,p.Day);
                bool ValidSheet(HistoricalEvent proof) => events.TryGetValue(proof.Id,out var sheet) &&
                    sheet.Type==proof.Type && sheet.Date==proof.Date && sheet.Description==proof.Description &&
                    sheet.RelatedEntityIds.SequenceEqual(proof.RelatedEntityIds) &&
                    sheet.RestrictedTo is {Count:1} readers && readers.First()==stand;
                if (!ValidSheet(p.Evidence(fixture,false))) continue;
                sources.Add(new(p,fixture.Society,fixture.Section.Code,p.Ordered,p.OrderId(),true,null));
                if (p.Result==null) continue;
                var outcome=p.Evidence(fixture,true);
                if (!ValidSheet(outcome)) continue;
                sources.Add(new(p,fixture.Society,fixture.Section.Code,p.Day,outcome.Id,false,null));
                if (p.Result==SectionDisplay.Shown)
                {
                    shows.Add(p);
                    // One completed group project. A citation is not another
                    // performance, a football visit or a public nomination.
                    At(p.Day).Projects++;
                }
            }
            var awards=SectionCircuit.Earned(shows).ToDictionary(c=>c.Second.Match);
            foreach (var entry in sources.OrderByDescending(c=>c.On))
            {
                if (!_halls.TryGetValue(entry.On.Year,out var rows)) _halls.Add(entry.On.Year,rows=[]);
                rows.Add(entry.Order ? entry : entry with { Citation=awards.GetValueOrDefault(entry.Print.Match) });
            }
        }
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
        void Byline(AnnualCredit item)
        {
            if (career == null || item.Day < _from || item.Day > _today ||
                !Fiction(world.Characters[career.CharacterId].Provenance) ||
                item.Partners.Concat(item.Qualifiers ?? []).Any(p => !world.Characters.TryGetValue(p,out var person) || !Fiction(person.Provenance))) return;
            if (!_bylines.TryGetValue(item.Day.Year,out var entries)) _bylines.Add(item.Day.Year,entries = []);
            entries.Add(item);
        }

        void Credit(OrganizationId group,Distinction category,Citation proof,CharacterId? person = null)
        {
            if (person is { } member && (owner != group || !world.Characters.TryGetValue(member,out var supporter)
                || !Fiction(supporter.Provenance))) return;
            if (world.Organizations.TryGetValue(group,out var organization) && Fiction(organization.Provenance))
                work.Add(new(category,group,person,proof));
        }

        // Category and role credits reuse the original performance. They cannot increase
        // project totals, reveal private names in public, or reward a booking alone.
        void PublicProject(OrganizationId group,Distinction category,Citation proof,IReadOnlyList<CharacterId> people)
        {
            if (people.Count == 0) return;
            Credit(group,category,proof);
            if (owner == group || career != null && proof.Day >= _from && people.Contains(career.CharacterId)) At(proof.Day).Projects++;
            foreach (var member in people)
                Credit(group,Distinction.Service,proof,member);
        }
        // Preserve the link to the original tradition even when it predates the career.
        var founders = world.ChantPlans.Where(c => c.Outcome?.TraditionHistoryId != null)
            .ToDictionary(c => c.Outcome!.TraditionHistoryId!.Value.Value);
        var roots = world.History.Where(h => h.Type == "ChantTraditionEstablished" && h.RestrictedTo == null &&
            founders.ContainsKey(h.Id.Value)).ToDictionary(h => h.Id.Value);
        var returns = events.Values.Where(h => h.Type == "ChantTraditionRevived" && h.RestrictedTo == null &&
            h.RelatedEntityIds.Count == 5).ToLookup(h => h.RelatedEntityIds.First());
        foreach (var c in world.ChantPlans)
            if (c.Outcome is { Performance: ChantPerformance.Coordinated } o &&
                Valid(o.HistoryId,o.PerformedOn,"ChantPerformance",c.Id.Value,true))
            {
                var proof = new Citation(o.HistoryId,o.PerformedOn,c.MotifName,c.FixtureId);
                PublicProject(c.OrganizationId,Distinction.Voices,proof,o.Voices);
                foreach (var revival in returns[c.Id.Value])
                {
                    if (o.Voices.Count == 0 || revival.Date != o.PerformedOn ||
                        !roots.TryGetValue(revival.RelatedEntityIds.Last(),out var root)) continue;
                    var founder = founders[root.Id.Value];
                    if (root.Date >= o.PerformedOn || root.Date != founder.Outcome!.PerformedOn ||
                        founder.OrganizationId != c.OrganizationId || founder.MotifId != c.MotifId ||
                        !root.RelatedEntityIds.SequenceEqual([founder.Id.Value,c.OrganizationId.Value,
                            founder.FixtureId.Value,founder.Outcome.HistoryId.Value]) ||
                        !revival.RelatedEntityIds.SequenceEqual([c.Id.Value,c.OrganizationId.Value,
                            c.FixtureId.Value,o.HistoryId.Value,root.Id.Value])) continue;
                    Credit(c.OrganizationId,Distinction.Revival,proof with { Established=root.Date });
                }
            }
        foreach (var agreement in world.InternationalPrograms)
            if (agreement.PartnerId != null && agreement.Outcome is { Participants.Count: > 0 } exchange &&
                Valid(exchange.HistoryId,exchange.On,"InternationalProgramResolved",agreement.Id.Value,true))
                PublicProject(agreement.OrganizerId,Distinction.Exchange,
                    new(exchange.HistoryId,exchange.On,"",agreement.FixtureId),exchange.Participants);
        var series=FestivalEdition.Register(world);
        foreach (var programme in world.InternationalPrograms)
        {
            if (programme.PartnerId is not { } other || programme.Outcome is not { } attended ||
                programme.Festival is not { Result:{ State:FestivalState.Held } result } meeting ||
                !Valid(result.Record,attended.On,SupporterFestival.Finished,programme.FixtureId.Value,true) ||
                result.Hosts.Length==0 || result.Guests.Length==0) continue;
            if (series.TryGetValue(result.Record,out var edition) && edition.Stage==FestivalRun.Renewed)
                Credit(edition.Host,Distinction.AnnualHost,
                    new(result.Record,attended.On,"",programme.FixtureId,Quality:edition.Seasons));
            var category = meeting.Kind switch
            {
                FestivalKind.PrintDuel => Distinction.PrintDuel,
                FestivalKind.TargetCup => Distinction.TargetCup,
                _ => Distinction.TravelStories
            };
            void Entry(OrganizationId team, CharacterId[] people,int points)
            {
                // Three attempts per player in a pair. The story table instead
                // measures distinct past grounds per speaker, never crowd size.
                int quality = category==Distinction.TravelStories ? 100*(points-people.Length)/people.Length : points;
                var proof=new Citation(result.Record,attended.On,"",programme.FixtureId,Quality:quality,Crew:people.Length);
                if (quality>0) Credit(team,category,proof);
                if (category==Distinction.PrintDuel && career?.CharacterId==people[0])
                    Byline(new(AnnualRole.Printer,proof.Day,proof.Source,[],programme.FixtureId,Entrant:team));
                if (owner==team || career!=null && proof.Day>=_from && people.Contains(career.CharacterId))
                    At(proof.Day).Projects++;
                foreach (var person in people) Credit(team,Distinction.Service,proof with {Quality=null,Crew=null},person);
            }
            Entry(programme.OrganizerId,result.Hosts,result.Home);
            Entry(other,result.Guests,result.Away);
        }
        foreach (var project in world.CommunityEvents)
            if (project.Outcome is { Result: CommunityEventResult.Completed } o &&
                Valid(o.HistoryId,o.Date,"CommunityEventResolved",project.Id.Value,true))
            {
                var sport = project.Kind == CommunityEventKind.Tournament;
                if (sport && o.TournamentPlace is not (>= 1 and <= 4)) continue;
                PublicProject(project.OrganizationId,sport ? Distinction.Sport : Distinction.Community,
                    new(o.HistoryId,o.Date,project.Name,null,o.TournamentPlace),o.Participants);
            }
        // One missed commitment rules out the entire run. An open booking is not a result.
        // Reuse days in the public record without adding projects or issuing member credits twice.
        var fees = world.Transactions.Where(t => t.Category == CommunityEventCatalog.LedgerCategory)
            .ToDictionary(t => t.Id);
        foreach (var run in world.CommunityEvents.Where(p => p.EventDate <= _today && p.Cost > 0 &&
                     p.EventDate.Year >= _from.Year && p.Outcome is { } o && o.Date == p.EventDate &&
                     Valid(o.HistoryId,o.Date,"CommunityEventResolved",p.Id.Value,true) &&
                     events[o.HistoryId].RelatedEntityIds.Contains(p.OrganizationId.Value))
                 .GroupBy(p => (p.OrganizationId,p.EventDate.Year)))
        {
            if (run.Select(p => p.EventDate).Distinct().Take(3).Count() < 3 ||
                !run.Select(p => p.EventDate.Month).Distinct().Skip(1).Any() ||
                run.Any(p => p.Outcome!.Result != CommunityEventResult.Completed ||
                    p.Outcome.Participants.Distinct().Count() < p.RequiredParticipants ||
                    !fees.TryGetValue(p.TransactionId,out var fee) || fee.Amount != -p.Cost ||
                    fee.Date != p.ScheduledOn || fee.Source != p.OrganizationId.Value.ToString())) continue;
            foreach (var p in run)
                Credit(p.OrganizationId,Distinction.Reliability,new(p.Outcome!.HistoryId,p.EventDate,p.Name,null));
        }
        var designers = world.StandDesigns.ToDictionary(d => d.Id);
        var commissions = (world.Career?.DesignCommissions ?? []).Where(c =>
            c.Reserve != null && c.Closure is { Result: ArtResult.Accepted, Drawing: not null } close &&
            close.Share.HasValue == c.Terms.Contributor.HasValue &&
            events.TryGetValue(c.Brief,out var signed) && signed.Type == ArtCommission.Signed &&
            signed.RestrictedTo is { Count: 0 } && signed.Date == c.Terms.Offered &&
            signed.RelatedEntityIds.SequenceEqual(c.Terms.Links(c.Reserve)) &&
            events.TryGetValue(close.Receipt,out var receipt) && receipt.Type == ArtCommission.Closed &&
            receipt.RestrictedTo is { Count: 0 } && receipt.Date == close.On &&
            receipt.RelatedEntityIds.SequenceEqual(close.Links(c))).ToDictionary(c => c.Closure!.Drawing!.Value);
        foreach (var display in world.Choreographies)
            if (display.Outcome is { Result: ChoreographyResult.Complete } o &&
                Valid(o.HistoryId,o.ResolvedOn,"ChoreographyOutcome",display.Id.Value,true))
            {
                var proof = new Citation(o.HistoryId,o.ResolvedOn,display.LayoutLabel,display.FixtureId);
                PublicProject(display.OrganizationId,Distinction.Display,proof,o.OrganizerParticipants);
                if (display.Partner is { } partner)
                    PublicProject(partner.OrganizationId,Distinction.Display,proof,o.PartnerParticipants);
                if (display.Design is not { } terms || !designers.TryGetValue(terms.DesignId,out var drawing) ||
                    drawing.OwnerId != display.OrganizationId || !events[o.HistoryId].RelatedEntityIds.Contains(drawing.Id.Value)) continue;
                if (o.Quality is >= 0 and <= 100 && o.Quality == terms.EstimatedQuality && o.Participants >= display.MinimumParticipants)
                {
                    // Comparable production requirements at booking, never the current size of either club.
                    var category = display.MinimumParticipants <= 2 ? Distinction.SmallCrew : Distinction.LargeCrew;
                    var scored = proof with { Quality=o.Quality, Crew=display.MinimumParticipants };
                    if (o.OrganizerParticipants.Count > 0) Credit(display.OrganizationId,category,scored);
                    if (display.Partner is { } ally && o.PartnerParticipants.Count > 0) Credit(ally.OrganizationId,category,scored);
                }
                if (drawing.DesignerId is not { } artist) continue;
                Credit(display.OrganizationId,Distinction.Creator,proof,artist);
                // The paid collaboration covers the first approved drawing only, never later edits.
                if (terms.Revision != 1 || !commissions.TryGetValue(drawing.Id,out var job) ||
                    job.Terms.Artist != artist || job.Terms.Client != drawing.OwnerId || job.Closure!.On > o.ResolvedOn) continue;
                if (job.Terms.Contributor is { } coauthor && job.Closure.Share != null)
                    Credit(display.OrganizationId,Distinction.Creator,proof,coauthor);
                if (career?.CharacterId != artist) continue;
                Byline(new(AnnualRole.Artwork,o.ResolvedOn,job.Brief,
                    job.Terms.Contributor is { } co ? [co] : [],display.FixtureId,Display:o.HistoryId));
                if (o.ResolvedOn >= _from && !o.OrganizerParticipants.Contains(artist) && !o.PartnerParticipants.Contains(artist))
                    At(o.ResolvedOn).Projects++;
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
                        AddChange(new(display.Date,display.HistoryId,AnnualChangeKind.Artwork));
                        var proof = new Citation(display.HistoryId,display.Date,b.Name,display.FixtureId);
                        Credit(id,Distinction.Creator,proof,b.CreatorId);
                        // Credit the preserved object to the group, not a presumed restorer.
                        if (b.Restorations.Any(r => r.On < display.Date))
                            Credit(id,Distinction.Archive,proof);
                    }
            foreach(var edition in world.Imprints.Where(v=>v.Owner==id && v.Accepted() && v.Payment.HasValue))
                if(Valid(edition.Entry().Id,edition.Day,YearbookImprint.Evidence,edition.Source.Value,false))
                    At(edition.Day).Publications++;
            // An opening declaration is not a decision for this season. Count the
            // hearing once, never a second time for a signature or later outcome.
            foreach (var review in world.StandMinutes)
            {
                if (review.Group != id || review.Source == null || review.Motion == StandMotion.Opening) continue;
                var source = review.Evidence().Id;
                if (events.TryGetValue(source, out var minute) && review.MatchesRecord(minute))
                    AddChange(new(review.On, source, AnnualChangeKind.Control) { Hearing = review });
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
                IndexMovement(world,id,row);
                if (row.Type == "LeadershipSuccession") At(row.Date).Duties++;
            }
            foreach (var bid in world.MembershipCandidacies)
                if (bid.OrganizationId == id && bid.AdmittedBy != null && bid.ResolvedOn is { } on &&
                    bid.ResolutionHistoryId is { } receipt && Valid(receipt,on,"CandidateAdmitted",bid.Id.Value,false) &&
                    events[receipt].RelatedEntityIds.Contains(id.Value) &&
                    events[receipt].RelatedEntityIds.Contains(bid.CharacterId.Value))
                    AddChange(new(on,receipt,AnnualChangeKind.Entry,bid.CharacterId));
            foreach (var display in work.Where(w => w.Group == id && w.Person == null &&
                         w.Category is Distinction.Display or Distinction.Voices).DistinctBy(w => w.Proof.Source))
                AddChange(new(display.Proof.Day,display.Proof.Source,AnnualChangeKind.Artwork));
            SummarizeChanges();
        }
        else if (career != null)
        {
            bool Private(EventId source,DateOnly date,string type,Guid[] links) =>
                events.TryGetValue(source,out var entry) && entry.Date == date && entry.Type == type &&
                entry.RestrictedTo is { Count: 0 } && links[0] == career.CharacterId.Value &&
                entry.RelatedEntityIds.SequenceEqual(links);
            foreach (var gift in career.TicketGifts ?? [])
                if (Private(gift.Receipt,gift.On,TicketGift.Given,gift.PrivateLinks()) &&
                    events.TryGetValue(gift.Accession,out var accession) && accession.Type == MuseumTicket.Received &&
                    accession.Date == gift.On && accession.RestrictedTo is { Count: 1 } && accession.RestrictedTo.Contains(gift.Group) &&
                    accession.RelatedEntityIds.SequenceEqual(gift.Exhibit().References()))
                    Byline(new(AnnualRole.Donor,gift.On,gift.Receipt,[],gift.Stub.Fixture));
            var semifinals = (career.Sport ?? []).Where(g => g.Result == CourtResult.Completed &&
                g.Round?.Place == 0 && g.Record is { } source &&
                Private(source,g.Day,CourtSession.Settled,g.References(career.CharacterId)))
                .ToDictionary(g => g.Day.DayNumber,g => g.Round!.Partners);
            foreach (var game in career.Sport ?? [])
            {
                if (game.Result != CourtResult.Completed || game.Record is not { } receipt ||
                    !Private(receipt,game.Day,CourtSession.Settled,game.References(career.CharacterId))) continue;
                if (game.Round is { Place: >= 1 and <= 4 } final && semifinals.TryGetValue(game.Day.DayNumber - 7,out var semi))
                {
                    // Both rosters come from the games actually played. A volunteer may
                    // miss the placing game, or be replaced after the team is entered.
                    var team = new[] { final.Partners.First,final.Partners.Second };
                    var earlier = new[] { semi.First,semi.Second }.Except(team).ToArray();
                    Byline(new(AnnualRole.Cup,game.Day,receipt,team,Place:final.Place,Qualifiers:earlier));
                }
                else if (game.Shift != null && game.Slot().IsShift)
                    Byline(new(game.Slot().Class == CourtClass.Coach ? AnnualRole.Coach : AnnualRole.Organizer,
                        game.Day,receipt,game.Shift.Volunteers.People().ToArray()));
            }
            foreach (var stamp in world.PassportStamps)
                if (stamp.CharacterId == career.CharacterId && stamp.Date >= _from && events.ContainsKey(stamp.HistoryId))
                {
                    At(stamp.Date).Visits++;
                    if (stamp.Venue == MatchdayVenue.Away) At(stamp.Date).Away++;
                }
            IndexSales(career,events);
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
            foreach (var letter in career.PrintLetters ?? [])
                if (Private(letter.Record,letter.On,PressLetter.Evidence,letter.References(career.CharacterId)))
                    At(letter.On).Contacts++;
            foreach (var c in career.Commitments)
                if (c.Counterpart != null && events.ContainsKey(c.RecordId)) At(c.On).Contacts++;
        }

        var account = (owner?.Value ?? career!.CharacterId.Value).ToString();
        var restricted = world.RestrictedFunds.Where(f => owner == f.HolderId).SelectMany(f => f.Movements)
            .Where(m => m.Kind != FundMovementKind.Released).Select(m => m.TransactionId).ToHashSet();
        foreach (var t in world.Transactions)
            if (t.Date >= _from && t.Date <= _today && (t.Source == account || t.Destination == account) && !restricted.Contains(t.Id))
            {
                if (career != null) WalletEntry(At(t.Date),t);
                if (t.Amount > 0) At(t.Date).Income += t.Amount;
                else At(t.Date).Expenses -= t.Amount;
            }

        if (career != null) IndexWallet();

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
            if (regionalClubs?.Contains(candidate) == true)
            {
                pools[HonoursScope.Regional].Add(note);
                t.Region.Add(note.Proof.Source);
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
                            .OrderBy(p => p.Place).ThenByDescending(p => p.Quality).ThenByDescending(p => p.Day).ThenBy(p => p.Source.Value).ToArray();
                        var merit = field.Key switch
                        {
                            Distinction.Sport => 5 - proof[0].Place!.Value,
                            Distinction.SmallCrew or Distinction.LargeCrew or Distinction.TargetCup or Distinction.TravelStories or Distinction.PrintDuel or Distinction.AnnualHost => proof[0].Quality!.Value,
                            _ => proof.Select(p => p.Day).Distinct().Count()
                        };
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
        foreach (var (year,credits) in _bylines)
        {
            // A lower-scoring design in a winning portfolio does not inherit the award.
            var awarded = new Dictionary<EventId,HonoursScope>();
            foreach (var scope in Scopes)
                foreach (var entry in Edition(year,scope).Where(n => n.Awarded &&
                    n.Category is Distinction.SmallCrew or Distinction.LargeCrew))
                    foreach (var item in entry.Evidence.Where(p => p.Quality == entry.Merit)) awarded[item.Source] = scope;
            for (int i = 0; i < credits.Count; i++)
                if (credits[i].Display is { } show && awarded.TryGetValue(show,out var scope))
                    credits[i] = credits[i] with { Award=scope };
            // A print contest shares one receipt. A winner on the other side
            // of that receipt cannot give the runner-up an international prize.
            foreach (var scope in Scopes)
                foreach (var winner in Edition(year,scope).Where(n=>n.Awarded && n.Category==Distinction.PrintDuel))
                    foreach (var plate in winner.Evidence.Where(item=>item.Quality==winner.Merit))
                        for (int i=0;i<credits.Count;i++)
                            if (credits[i].Role==AnnualRole.Printer && credits[i].Entrant==winner.Group &&
                                credits[i].Source==plate.Source)
                                credits[i]=credits[i] with { Award=scope };
            credits.Sort((a,b) => a.Day == b.Day ? a.Source.Value.CompareTo(b.Source.Value) : b.Day.CompareTo(a.Day));
        }
    }
}
