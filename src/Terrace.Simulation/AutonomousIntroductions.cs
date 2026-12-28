using System.Globalization;
using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>
/// One after-match meeting between a host from an NPC group and a newly adult supporter from the generated intake. It is read
/// from an <see cref="CampaignSimulator.NpcIntroductionType"/> record (see <see cref="CampaignSimulator.TryReadNpcIntroduction"/>).
/// </summary>
public sealed record NpcIntroductionMeeting(
    EventId HistoryId,
    DateOnly On,
    OrganizationId OrganizationId,
    CharacterId HostId,
    CharacterId GuestId,
    FixtureId FixtureId,
    EventId ArrivalHistoryId);

public sealed partial class CampaignSimulator
{
    /// <summary>
    /// Internal record of one after-match meeting. Only the group can see it (<see cref="HistoricalEvent.RestrictedTo"/> holds
    /// just that group). RelatedEntityIds are kept in this order:
    /// [organization, host, guest, fixture, the guest's <see cref="SupporterIntake.HistoryType"/> record].
    /// </summary>
    public const string NpcIntroductionType = ClubInvitations.Meeting;

    /// <summary>The number of distinct home meetings with the same host needed for the host's trust to reach a recommendation.</summary>
    public const int IntroductionMeetings = 2;

    private const string ArrivalIdPrefix = "31100000-0000-0000-";

    /// <summary>
    /// Reads an introduction record. Returns false for any other type or shape. The persistence layer can use this to check
    /// provenance on load.
    /// </summary>
    public static bool TryReadNpcIntroduction(HistoricalEvent history, out NpcIntroductionMeeting meeting)
    {
        meeting = null!;
        if (history.Type != NpcIntroductionType || history.RestrictedTo is not { Count: 1 } restricted) return false;
        var ids = history.RelatedEntityIds as IReadOnlyList<Guid> ?? history.RelatedEntityIds.ToList();
        if (ids.Count != 5 || ids[1] == ids[2]) return false;
        var organization = new OrganizationId(ids[0]);
        if (!restricted.Contains(organization)) return false;
        meeting = new NpcIntroductionMeeting(history.Id, history.Date, organization, new CharacterId(ids[1]), new CharacterId(ids[2]),
            new FixtureId(ids[3]), new EventId(ids[4]));
        return true;
    }

    /// <summary>
    /// The newcomer named by a persisted <see cref="SupporterIntake.HistoryType"/> record. The newcomer is identified through the
    /// record's reserved identifier (year and slot) and never by name. The record must also name that character.
    /// </summary>
    private static bool TryReadArrival(HistoricalEvent history, out CharacterId newcomer)
    {
        newcomer = default;
        if (history.Type != SupporterIntake.HistoryType) return false;
        var text = history.Id.Value.ToString("D");
        if (!text.StartsWith(ArrivalIdPrefix, StringComparison.Ordinal)) return false;
        if (!int.TryParse(text.AsSpan(ArrivalIdPrefix.Length, 4), NumberStyles.None, CultureInfo.InvariantCulture, out var year)
            || !long.TryParse(text.AsSpan(ArrivalIdPrefix.Length + 5), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var slot)
            || year < 1 || slot is < 1 or > int.MaxValue
            || SupporterIntake.HistoryIdFor(year, (int)slot) != history.Id)
            return false;
        newcomer = SupporterIntake.CharacterIdFor(year, (int)slot);
        return history.RelatedEntityIds.Contains(newcomer.Value);
    }

    /// <summary>
    /// Runs right after <see cref="ResolveMatchdayPlans"/> for a resolved fixture, and only with the autonomousMentorship option on.
    /// An NPC group that paid for a domestic home plan, and actually had members attend, can introduce one same-club newcomer from
    /// the generated intake. The host is an attendee from the plan's outcome who may recommend under the group's rules. The meeting
    /// happens after the match. It is not a ticket and not attendance: the newcomer is not added to the outcome, no passport is
    /// stamped and nothing is booked. Each meeting reuses the directional effects of a player's "Spend time" choice (host to guest
    /// +12 trust and +6 affinity, guest to host +10 and +8, known). The second distinct home meeting with the same host takes a
    /// fresh tie to <see cref="GovernancePolicy.RecommendationTrust"/>, so the ordinary eve-of-season nomination can use it.
    ///
    /// Policy (pilot, reversible):
    /// - Groups go in plan ID order, with first chance for a retirement-bound incumbent lacking any successor in
    ///   personal play. Only that incumbent may host in this exception. Other protected groups and the active career
    ///   character, as either host or guest, stay out.
    /// - A group first continues its open introductions: fewer than <see cref="IntroductionMeetings"/> meetings, the guest is
    ///   still on no roster and has no open bid, and the original host still attended and may still recommend.
    /// - A group starts at most one new introduction per pilot season, and only while it has no open introduction that can still
    ///   be completed. Only the five latest entries in the current five-year window receive first approaches.
    ///   The most recent arrival comes first, then the youngest, then the stable character ID. First meetings
    ///   never repeat. Two eligible hosts may share the same first conversation at a paid home game.
    /// - Only newcomers who are on no organization's roster and have no open bid are eligible. This is the same pool the ordinary
    ///   recruitment flow nominates from. Admission rules are unchanged.
    /// A fixture with no qualifying plan returns before the history is read. With the option off, nothing is read, drawn or changed.
    /// </summary>
    private void RecordNpcMatchdayIntroductions(Fixture fixture)
    {
        if (!_autonomousMentorship) return;
        if (fixture.Kind != FootballFixtureKind.Club || fixture.Result is null) return;
        // Domestic only. Club fixtures are league fixtures; a save without geography has no countries to compare.
        if (_world.CountryOf(fixture.HomeClubId) is { } home && _world.CountryOf(fixture.AwayClubId) is { } away && home.Id != away.Id)
            return;

        var retiring = _world.Organizations.Values.Where(group => group.ClubId == fixture.HomeClubId
            && NeedsRetirementTrainee(group)).Select(group => group.Id).ToHashSet();
        var plans = PlansForMatch(fixture.Id)
            .Where(plan => plan.Venue == MatchdayVenue.Home && plan.Cost > 0
                && plan.Outcome is { Attendees.Count: > 0 }
                && _world.Organizations.TryGetValue(plan.OrganizationId, out var owner) && owner.ClubId == fixture.HomeClubId
                && (retiring.Contains(owner.Id) || CanSimulateMembershipFor(owner)))
            .OrderByDescending(plan => retiring.Contains(plan.OrganizationId))
            .ThenBy(plan => plan.Id.Value)
            .ToList();
        if (plans.Count == 0) return;

        var career = _world.Career?.CharacterId;
        var today = _world.CurrentDate;
        var book = _advancing?.Introductions();
        if (book==null)
        {
            book=new IntroductionBook(_world);
            foreach (var item in _world.History) book.Read(item);
        }
        var arrivals=book.At(fixture.HomeClubId);
        if (arrivals.Count==0) return;
        var meetings=plans.Select(p=>p.OrganizationId).Distinct().SelectMany(book.ForGroup).ToList();
        var metHere=new HashSet<CharacterId>();
        // Keep this match's first conversations separate from the durable
        // introduction index. Do not book a newcomer twice at different games.
        var openTables = new List<NpcIntroductionMeeting>();

        var onRoster = _world.Organizations.Values.SelectMany(organization => organization.Members.Keys).ToHashSet();
        var openBids = _world.MembershipCandidacies.Where(item => item.IsOpen).Select(item => item.CharacterId).ToHashSet();
        bool GuestEligible(CharacterId guest, ClubId club) =>
            guest != career && arrivals.ContainsKey(guest) && !onRoster.Contains(guest) && !openBids.Contains(guest)
            && _world.Characters.TryGetValue(guest, out var character) && character.ClubAffinity == club;

        var season = _world.Seasons.FirstOrDefault(item => IsLiveCompetition(item.CompetitionId)
            && item.FixtureIds.Contains(fixture.Id));
        var seasonFixtures = season?.FixtureIds.ToHashSet();

        foreach (var plan in WelcomeOrder(plans,meetings,retiring,career,today))
        {
            var organization = GetOrganization(plan.OrganizationId);
            var attended = plan.Outcome!.Attendees.ToHashSet();
            var recommenders = EligibleRecommenders(organization).Where(id => id != career
                && (!retiring.Contains(organization.Id) || id == organization.LeaderId)).ToList();
            var hosts = recommenders.Where(attended.Contains).ToList(); // stable ID order
            if (hosts.Count == 0) continue;

            // Introductions by guest. The first meeting fixes the host; a meeting with anyone else does not count towards it.
            var introductions = meetings
                .Where(item => item.OrganizationId == organization.Id)
                .GroupBy(item => item.GuestId)
                .Select(entry =>
                {
                    var first = entry.OrderBy(item => item.On).ThenBy(item => item.HistoryId.Value).First();
                    var withHost = entry.Where(item => item.HostId == first.HostId).ToList();
                    return (Guest: entry.Key, First: first, Count: withHost.Select(item => item.FixtureId).Distinct().Count(),
                        MetToday: entry.Any(item => item.FixtureId == fixture.Id));
                })
                .OrderBy(entry => entry.First.On).ThenBy(entry => entry.Guest.Value)
                .ToList();

            var stillOpen = false;
            foreach (var introduction in introductions)
            {
                var host = introduction.First.HostId;
                if (!GuestEligible(introduction.Guest, organization.ClubId) || !recommenders.Contains(host)) continue;
                if (introduction.Count >= IntroductionMeetings)
                {
                    // Wait for the next opening to nominate the one known guest.
                    if (retiring.Contains(organization.Id) && IntroducedByLeader(organization, introduction.Guest)
                        && _world.Relationships.Any(edge => edge.From == host
                        && edge.To == introduction.Guest && edge.IsKnown && edge.Trust >= GovernancePolicy.RecommendationTrust))
                        stillOpen = true;
                    continue;
                }
                stillOpen = true;
                // A late save or a repeated call must not record the same fixture twice.
                if (introduction.MetToday || !attended.Contains(host)) continue;
                meetings.Add(MeetAfterMatch(organization, fixture, host, introduction.Guest, arrivals[introduction.Guest],
                    introduction.Count + 1));
            }

            // At most one new prospect per pilot season, and never while an earlier introduction can still be completed.
            if (stillOpen || seasonFixtures is null) continue;
            if (introductions.Any(entry => seasonFixtures.Contains(entry.First.FixtureId))) continue;
            var guest = book.Recent(organization.ClubId,today)
                .FirstOrDefault(id=>!book.Met(id) && !metHere.Contains(id) && GuestEligible(id,organization.ClubId));
            bool shared = false;
            if (guest == default && !retiring.Contains(organization.Id))
            {
                // Prefer a separate introduction when another newcomer is waiting.
                // No common table with an estranged stand, an absent host or a third group.
                var table = openTables.FirstOrDefault(m => m.OrganizationId != organization.Id &&
                    m.HostId != hosts[0] && GuestEligible(m.GuestId, organization.ClubId) &&
                    TieOf(hosts[0],m.HostId) is not { Trust: < 0 } && TieOf(m.HostId,hosts[0]) is not { Trust: < 0 } &&
                    !_world.OrganizationRelationships.Any(r => r.Trust < 0 &&
                        (r.From == organization.Id && r.To == m.OrganizationId ||
                         r.To == organization.Id && r.From == m.OrganizationId)) &&
                    OffersOtherWork(m, organization.Id, hosts[0], today));
                if (table == null) continue;
                openTables.Remove(table);
                guest = table.GuestId;
                shared = true;
            }
            if (guest == default) continue;

            var meeting = MeetAfterMatch(organization, fixture, hosts[0], guest, arrivals[guest], 1);
            meetings.Add(meeting);
            metHere.Add(guest);
            if (!shared && !retiring.Contains(organization.Id)) openTables.Add(meeting);
        }
    }

    // A group that kept bringing the same sponsor to a neighbouring stand's
    // first introductions for three years can take the first turn this time.
    // This only orders the queue. An unfinished welcome, a protected career,
    // a missing host or an ineligible guest still prevents a new meeting.
    private IEnumerable<MatchdayPlan> WelcomeOrder(List<MatchdayPlan> plans,
        List<NpcIntroductionMeeting> meetings, HashSet<OrganizationId> retiring,
        CharacterId? career, DateOnly today)
    {
        if (plans.Count < 2 || meetings.Count < 3) return plans;
        var starts = meetings.GroupBy(m => (m.OrganizationId, m.GuestId))
            .Select(g => g.MinBy(m => m.On)!)
            .Where(m => m.On.Year >= today.Year - 3 && m.On < today).ToArray();
        if (starts.Length < 3) return plans;

        bool Waited(MatchdayPlan plan)
        {
            var id = plan.OrganizationId;
            if (starts.Any(m => m.OrganizationId == id)) return false;
            var host = EligibleRecommenders(GetOrganization(id))
                .FirstOrDefault(h => h != career && plan.Outcome!.Attendees.Contains(h));
            if (host == default) return false;
            for (var year = today.Year - 3; year < today.Year; year++)
                if (!starts.Any(m => m.On.Year == year && m.HostId != host &&
                    MatchdayPlanFor(id,m.FixtureId) is { Venue: MatchdayVenue.Home, Cost: > 0, Outcome: {} paid }
                    && paid.Attendees.Contains(host))) return false;
            return true;
        }

        // Stable ties retain the original plan order, including succession.
        return plans.OrderByDescending(p => retiring.Contains(p.OrganizationId) ? 2 : Waited(p) ? 1 : 0);
    }

    // A second host needs something different to show the guest: work
    // they actually delivered that the first host cannot offer from the
    // same year. Two identical leaflets do not justify another invitation.
    private bool OffersOtherWork(NpcIntroductionMeeting first, OrganizationId other, CharacterId host, DateOnly day)
    {
        var seen = new HashSet<CommunityEventKind>();
        var newWork = new HashSet<CommunityEventKind>();
        foreach (var e in _world.CommunityEvents)
        {
            if (e.EventDate >= day || day.DayNumber - e.EventDate.DayNumber > 365 ||
                e.Outcome is not { Result: CommunityEventResult.Completed } report) continue;
            if (e.OrganizationId == first.OrganizationId && report.Participants.Contains(first.HostId))
                seen.Add(e.Kind);
            if (e.OrganizationId == other && report.Participants.Contains(host))
                newWork.Add(e.Kind);
        }
        return !newWork.IsSubsetOf(seen);
    }

    // A temporary lookup over immutable public intake records and signed meetings.
    // No character or eligibility snapshot is cached. Bids, host attendance and
    // career protection are checked anew at each match. Each new approach still
    // picks a single guest. Earlier promises have priority even decades later.
    private sealed class IntroductionBook(WorldState world)
    {
        private readonly Dictionary<ClubId,Dictionary<CharacterId,HistoricalEvent>> _arrivals=[];
        private readonly Dictionary<OrganizationId,List<NpcIntroductionMeeting>> _meetings=[];
        private readonly HashSet<CharacterId> _met=[];
        private readonly Dictionary<ClubId,List<CharacterId>> _recent=[];

        public IEnumerable<CharacterId> Recent(ClubId club,DateOnly date)
        {
            if (!_recent.TryGetValue(club,out var latest)) yield break;
            foreach (var id in latest)
            {
                var since=_arrivals[club][id].Date;
                if (since.Year>=ResidenceRegister.FirstWelcomeYear(date) && since<date) yield return id;
            }
        }

        public void Read(HistoricalEvent item)
        {
            if (item.Type==SupporterIntake.HistoryType && TryReadArrival(item,out var newcomer)
                && world.Characters.TryGetValue(newcomer,out var person))
            {
                if (!_arrivals.TryGetValue(person.ClubAffinity,out var rows))
                    _arrivals[person.ClubAffinity]=rows=[];
                if (!rows.TryAdd(newcomer,item) || item.Date.Year<ResidenceRegister.FirstWelcomeYear(world.CurrentDate)) return;
                if (!_recent.TryGetValue(person.ClubAffinity,out var latest)) _recent[person.ClubAffinity]=latest=[];
                var at=latest.FindIndex(old=>rows[old].Date<item.Date ||
                    (rows[old].Date==item.Date && (world.Characters[old].BirthDate<person.BirthDate ||
                     (world.Characters[old].BirthDate==person.BirthDate && old.Value.CompareTo(newcomer.Value)>0))));
                latest.Insert(at<0 ? latest.Count : at,newcomer);
                if (latest.Count>ResidenceRegister.WelcomeYears) latest.RemoveAt(latest.Count-1);
            }
            else if (item.Type==NpcIntroductionType && TryReadNpcIntroduction(item,out var meeting))
            {
                _met.Add(meeting.GuestId);
                if (!_meetings.TryGetValue(meeting.OrganizationId,out var entries))
                    _meetings[meeting.OrganizationId]=entries=[];
                entries.Add(meeting);
            }
        }

        public bool Met(CharacterId guest)=>_met.Contains(guest);
        public IReadOnlyDictionary<CharacterId,HistoricalEvent> At(ClubId club) =>
            _arrivals.TryGetValue(club,out var rows) ? rows : new Dictionary<CharacterId,HistoricalEvent>();
        public IEnumerable<NpcIntroductionMeeting> ForGroup(OrganizationId id) =>
            _meetings.TryGetValue(id,out var rows) ? rows : Array.Empty<NpcIntroductionMeeting>();
    }

    private NpcIntroductionMeeting MeetAfterMatch(Organization organization, Fixture fixture, CharacterId host, CharacterId guest,
        HistoricalEvent arrival, int meetingNumber)
    {
        var description = meetingNumber == 1
            ? $"After {FixtureLabel(fixture)}, {Name(host)} met {Name(guest)}, a young {ClubName(organization.ClubId)} supporter, outside the ground and told them about {organization.Name}."
            : $"After {FixtureLabel(fixture)}, {Name(host)} met {Name(guest)} again outside the ground and got to know them better.";
        var record = AddRestrictedHistory(NpcIntroductionType, description, new[] { organization.Id },
            organization.Id.Value, host.Value, guest.Value, fixture.Id.Value, arrival.Id.Value);
        AddMemories(new[] { host, guest }, record, description, 3, true);
        // The same directional effects as a player's "Spend time" choice, with the newcomer in the player's place.
        MeetCareerSupporter(guest, host);
        return new NpcIntroductionMeeting(record.Id, record.Date, organization.Id, host, guest, fixture.Id, arrival.Id);
    }
}
