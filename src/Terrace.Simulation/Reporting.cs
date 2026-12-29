using Terrace.Core;

namespace Terrace.Simulation;

public enum PressBlock { Evidence, Late, Filed, Time, Budget, Published }
public sealed record PressBrief(PressBlock? Block, int Hours, decimal Fee, DateOnly Deadline, int Available);
public sealed record SignedReport(FixtureId Fixture, EventId Result, string Byline, string Citation, string Observation,
    DateOnly Published, PressDesk Desk, DispatchCorrection? Correction, PressPost? Post);

public sealed partial class CampaignSimulator
{
    /// <summary>A public report never exposes an assignment, the personal attendance record or a payment.</summary>
    public IReadOnlyList<SignedReport> SignedReports(bool sharedOnly = false, int offset = 0, int limit = 5)
    {
        if (_world.Career?.Press is not { } book) return [];
        return book.Reports.Where(r => r.Published != null && r.Circle==null && (!sharedOnly || r.Post != null))
            .OrderByDescending(r => sharedOnly ? r.Post!.Day : r.Published!.Day)
            .ThenByDescending(r => r.Played).Skip(Math.Max(0,offset)).Take(Math.Clamp(limit,0,20))
            .Select(PublicCopy).ToArray();
    }

    private static SignedReport PublicCopy(Dispatch r) => new(r.Fixture,r.Result,r.Byline,r.Citation,
        r.Copy,r.Published!.Day,r.Desk,r.Correction,r.Post);

    // Keep the original edition frozen. Resolve its live correspondence by the
    // actual public post, even when it has fallen off the most recent page.
    public SignedReport? ReportBehindIssue(OrganizationId observer, WireIssue issue)
    {
        if (issue.Credits?.Letter is not { } letter || _world.Wire is not { Staffed: { } since } wire ||
            issue.Published > _world.CurrentDate || letter.Shared <= since || letter.Shared >= issue.Published ||
            !wire.Issues.Contains(issue) || _world.Career?.Press is not { } book ||
            PublishedNewsItem(observer,issue.Source) is not { Type: "FixtureResult" }) return null;
        var r = book.Reports.Find(x => x.Post?.Id == letter.Post);
        if (r is not { Circle: null, Published: { } published, Post: { } post } ||
            published.Day > post.Day || post.Day != letter.Shared || r.Reporter != letter.Reporter ||
            r.Fixture != issue.Fixture || r.Result != issue.Source || r.Byline != letter.Byline ||
            r.Copy != letter.Copy || issue.Scope != (r.Desk == PressDesk.FinalScore ? WireScope.National : WireScope.Independent))
            return null;
        var note = r.Correction is { } update && update.Day < issue.Published ? update : null;
        if (note?.Id != letter.Correction || note?.Day != letter.Updated || note?.Copy != letter.Clarification)
            return null;
        return PublicCopy(r);
    }

    public PressBrief PreviewDispatch(FixtureId fixtureId, PressDesk desk)
    {
        var career = ActiveCareer();
        if (!Enum.IsDefined(desk)) throw new ArgumentOutOfRangeException(nameof(desk));
        var fixture = GetFixture(fixtureId);
        var day = _world.CurrentDate;
        var list = career.Press?.Reports;
        var current = list?.Find(r => r.Fixture == fixtureId);
        int hours = current == null ? 1 : PressBook.EditingHours(desk);
        int slots = PressBook.Slots - (list?.Count(r => r.Desk == desk && r.Published != null &&
            day.DayNumber - r.Published.Day.DayNumber < PressBook.Cycle) ?? 0);
        var deadline = PressBook.Close(fixture.Date,desk);
        if (day == deadline && current == null) hours += PressBook.EditingHours(desk);
        PressBlock? block = null;
        if (current?.Published != null) block = PressBlock.Published;
        else if (current != null && current.Desk != desk) block = PressBlock.Filed;
        else if (fixture.Date < career.StartedOn || fixture.Result == null || !HasAttended(career.CharacterId,fixtureId)
            || ResultSource(fixture) == null) block = PressBlock.Evidence;
        else if (day > deadline) block = PressBlock.Late;
        else if (slots <= 0) block = PressBlock.Budget;
        else if (PersonalFreeHours(day) < hours) block = PressBlock.Time;
        return new(block,hours,PressBook.Fee(desk),deadline,slots);
    }

    private HistoricalEvent? ResultSource(Fixture fixture) => _world.History.Find(e => e.Type == "FixtureResult"
        && e.Date == fixture.Date && e.RestrictedTo == null &&
        e.RelatedEntityIds.SequenceEqual([fixture.Id.Value,fixture.HomeClubId.Value,fixture.AwayClubId.Value]));

    public void FollowPaper(PressDesk desk, bool follow)
    {
        var career = ActiveCareer();
        if (!Enum.IsDefined(desk)) throw new ArgumentOutOfRangeException(nameof(desk));
        var book = career.Press ??= new();
        if (desk == PressDesk.FinalScore) book.FollowFinalScore = follow;
        else book.FollowInTheEnd = follow;
    }

    public Dispatch DraftDispatch(FixtureId fixtureId, PressDesk desk, string copy)
    {
        var career = ActiveCareer();
        if (!PressBook.ValidCopy(copy) || career.Press?.Reports.Any(r => r.Fixture == fixtureId) == true
            || PreviewDispatch(fixtureId,desk).Block != null)
            throw new InvalidOperationException("The selected dispatch cannot be filed.");
        var game = GetFixture(fixtureId);
        var author = GetCharacter(career.CharacterId);
        var stamp = _world.PassportStamps.Single(s => s.CharacterId == author.Id && s.FixtureId == fixtureId);
        var score = game.Result!.Value;
        var report = new Dispatch(fixtureId, author.Id, career.Signature(author), ResultSource(game)!.Id, stamp.HistoryId, game.Date,
            stamp.Ground, ClubName(game.HomeClubId), ClubName(game.AwayClubId), score.HomeGoals, score.AwayGoals, desk,
            _world.CurrentDate, copy, PressKey(career,fixtureId,PressBook.Drafted));
        (career.Press ??= new()).Reports.Add(report);
        _world.History.Add(PressBook.Evidence(career,report).Single());
        return report;
    }

    public Dispatch PublishDispatch(FixtureId fixture)
    {
        var career = ActiveCareer();
        var report = OwnDispatch(career,fixture);
        var offer = PreviewDispatch(fixture,report.Desk);
        if (offer.Block != null) throw new InvalidOperationException("The deadline, budget or your availability has changed.");
        var payment = PressKey(career,fixture,PressBook.FeeCategory).Value;
        var issued = new PublishedCopy(PressKey(career,fixture,PressBook.Issued),_world.CurrentDate,payment);
        _world.Transactions.Add(new(payment,issued.Day,offer.Fee,"Personal income",
            career.CharacterId.Value.ToString(),"Personal: " + PressBook.FeeCategory));
        var result = UpdateDispatch(career,report with { Published = issued },PressBook.Issued);
        UpdateRecognition(career);
        return result;
    }

    public Dispatch ClarifyDispatch(FixtureId fixture, string copy)
    {
        var career = ActiveCareer();
        var report = OwnDispatch(career,fixture);
        if (report.Published is not { } issue || report.Correction != null || !PressBook.ValidCopy(copy)
            || report.Copy == copy || _world.CurrentDate.DayNumber - issue.Day.DayNumber > PressBook.UpdateDays
            || PersonalFreeHours(_world.CurrentDate) < 1)
            throw new InvalidOperationException("The original observation must remain in the archive.");
        var corrected = new DispatchCorrection(PressKey(career,fixture,PressBook.Updated), _world.CurrentDate,copy);
        return UpdateDispatch(career,report with { Correction = corrected },PressBook.Updated);
    }

    public Dispatch ShareDispatch(FixtureId fixture,EventId? negative=null)
    {
        var career = ActiveCareer();
        var report = OwnDispatch(career,fixture);
        if (report.Published == null || report.Post != null || report.Circle!=null)
            throw new InvalidOperationException("Only a published report can be shared once.");
        MatchPrint? picture=null;
        if (negative is { } id)
            picture=career.Press?.Film?.Find(p=>p.Id==id && p.Owner==career.CharacterId &&
                p.Fixture==fixture && p.Result==report.Result && p.Stamp==report.Stamp)?.Print ??
                throw new InvalidOperationException("The selected print needs its own original match report.");
        var post = new PressPost(PressKey(career,fixture,PressBook.Shared),_world.CurrentDate){Photo=picture};
        return UpdateDispatch(career,report with { Post = post },PressBook.Shared);
    }

    private EventId PressKey(PersonalCareer career,FixtureId fixture,string type) =>
        PressBook.Key(career.StartedId,fixture,_world.CurrentDate,type);

    private static Dispatch OwnDispatch(PersonalCareer career,FixtureId fixture) =>
        career.Press?.Reports.Find(r => r.Fixture == fixture && r.Reporter == career.CharacterId)
        ?? throw new InvalidOperationException("No assignment for this fixture.");

    private Dispatch UpdateDispatch(PersonalCareer career,Dispatch updated,string type)
    {
        var reports = career.Press!.Reports;
        reports[reports.FindIndex(r => r.Fixture == updated.Fixture)] = updated;
        _world.History.Add(PressBook.Evidence(career,updated).Single(e => e.Type == type));
        return updated;
    }

    // The following morning, an actual co-attendee can respond. No witness means no
    // automatic engagement. A reader with a fixture to attend or a duty stays silent.
    private void ReadPressShares(PersonalCareer career,DateOnly day)
    {
        if (career.Press is not { } press) return;
        var pending=press.Reports.Where(r=>r.Post is {Reply:null} p &&
            p.Day.DayNumber+1==day.DayNumber).ToArray();
        if (pending.Length==0) return;
        // Only a known witness can be thanked or invited to give someone else
        // a turn. A reaction never grants a ticket or overrides availability.
        var rotation=new Dictionary<CharacterId,ReaderReaction>();
        if (career.Responses is { } answers)
        {
            var marks=answers.Where(a=>a.Applies(day)).ToArray();
            if (marks.Length>0)
            {
                var authors=press.Reports.Select(r=>r.Post?.Reply).OfType<ReaderLetter>()
                    .ToDictionary(l=>l.Id,l=>l.Reader);
                foreach (var mark in marks) rotation[authors[mark.Letter]]=mark.Reaction!.Value;
            }
        }
        var waiting=press.Reports.Where(r=>r.Correction==null && r.Post?.Reply?.Question?.Paused(day)==true)
            .Select(r=>r.Post!.Reply!.Reader).ToHashSet();
        var answered = new HashSet<CharacterId>();
        foreach (var report in pending)
        {
            var stamp = _world.PassportStamps.Single(s => s.CharacterId == career.CharacterId && s.FixtureId == report.Fixture);
            var visitors = _world.PassportStamps.Where(s => s.FixtureId == report.Fixture
                && s.CharacterId!=career.CharacterId && !answered.Contains(s.CharacterId)
                && !waiting.Contains(s.CharacterId) && rotation.GetValueOrDefault(s.CharacterId)!=ReaderReaction.OtherVoices)
                .OrderByDescending(s=>rotation.ContainsKey(s.CharacterId)).ThenBy(s=>s.CharacterId.Value);
            foreach (var other in visitors)
            {
                var reader = GetCharacter(other.CharacterId);
                if (reader.SteppedBackOn <= day || _world.SectionDuty(reader.Id,day) || _world.CourtDuty(reader.Id,day) ||
                    _world.Fixtures.Any(f => f.Date == day &&
                    (f.HomeClubId == reader.ClubAffinity || f.AwayClubId == reader.ClubAffinity))) continue;
                if (_world.CommunityEvents.Any(e => e.EventDate == day &&
                    _world.Organizations[e.OrganizationId].Members.TryGetValue(reader.Id,out var role) && WorldState.IsCurrentMember(role))) continue;
                var tie = _world.Relationships.Find(r => r.From == reader.Id && r.To == career.CharacterId);
                if (tie?.Trust < 0 || (tie?.IsKnown != true && !reader.Skills.Contains(CharacterSkill.CulturalWork)
                    && report.Desk != PressDesk.InTheEnd)) continue;
                var voice = report.Correction != null ? ReaderVoice.Correction
                    : other.Venue == stamp.Venue ? ReaderVoice.SharedEnd : ReaderVoice.OtherEnd;
                var letter = new ReaderLetter(PressKey(career,report.Fixture,PressBook.Replied),day,reader.Id,reader.Name,voice)
                    {Question=StandQuestion.Ask(_world,report,reader,day)};
                UpdateDispatch(career,report with { Post = report.Post! with { Reply = letter } },PressBook.Replied);
                answered.Add(reader.Id);
                break;
            }
        }
    }
}
