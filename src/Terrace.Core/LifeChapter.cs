namespace Terrace.Core;

public enum ChapterAction { Begin, Pause, Resume, Leave, File, Decline }
public enum ChapterStep { AwaitMatch, Missed, Write, Return, WriteReturn, Given, TwoVisits, InStorage, Exhibition, InOffice }

/// <summary>One optional project. The ordinary passport and museum records supply
/// its outcome. No second ownership register or calendar of automatic awards.</summary>
public sealed record LifeChapter(bool Personal,Guid Owner,Guid Target,EventId Source,EventId Opening,
    HistoricalEvent Latest,ChapterAction State)
{
    public const string Album = "AlbumProjectStarted", Collection = "CollectionProjectStarted";
    public const string Passed = "ArchiveProposalPassed";
    public const string Paused = "ArchiveProjectPaused", Continued = "ArchiveProjectResumed";
    public const string Stopped = "ArchiveProjectLeft", Filed = "ArchiveProjectFiled";
    public static bool IsRecord(string type) => type is Album or Collection or Paused or Continued or Stopped or Filed or Passed;
    public bool Closed => State is ChapterAction.Leave or ChapterAction.File or ChapterAction.Decline;
    public static int Season(DateOnly day) => day.Month < 7 ? day.Year - 1 : day.Year;

    public static string Text(string type) => type switch
    {
        Album => "I chose a fixture to start a new page in my match album.",
        Collection => "The group chose an object for a future display.",
        Passed => "This archive proposal was set aside.",
        Paused => "The archive project is on hold.",
        Continued => "Work on the archive project resumed.",
        Stopped => "The project ended unfinished. Its records remain.",
        Filed => "The supporting records were filed together.",
        _ => throw new InvalidDataException("Unknown archive project entry.")
    };

    // Notes cannot affect future draws in a career or a league. The predecessor
    // distinguishes multiple deliberate changes made on the same day.
    public static HistoricalEvent Note(bool personal,DateOnly date,string type,Guid[] refs)
    {
        var key = FormattableString.Invariant($"terrace/chapter/v1/{personal}/{date.DayNumber}/{type}/{string.Join("/",refs)}");
        var id = new EventId(new Guid(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key)).AsSpan(0,16)));
        return new(id,date,type,Text(type),refs) { RestrictedTo = personal ? [] : [new OrganizationId(refs[0])] };
    }

    public static IEnumerable<LifeChapter> Read(WorldState world,Guid owner,bool personal)
    {
        LifeChapter? current = null;
        foreach (var h in world.History)
        {
            if (!IsRecord(h.Type) || h.RelatedEntityIds.FirstOrDefault() != owner ||
                (h.RestrictedTo is { Count:0 }) != personal) continue;
            if (h.Type is Album or Collection or Passed)
            {
                if (current != null) yield return current;
                current = new(personal,owner,h.RelatedEntityIds.ElementAt(1),new(h.RelatedEntityIds.ElementAt(2)),
                    h.Id,h,ActionFor(h.Type));
            }
            else if (current != null) current = current with { Latest = h,State = ActionFor(h.Type) };
        }
        if (current != null) yield return current;
    }

    public static ChapterAction ActionFor(string type) => type switch
    {
        Passed => ChapterAction.Decline, Paused => ChapterAction.Pause, Continued => ChapterAction.Resume, Stopped => ChapterAction.Leave,
        Filed => ChapterAction.File, _ => ChapterAction.Begin
    };

    public bool CanChange(ChapterAction action) => !Closed && (action switch
    {
        ChapterAction.Leave => true,
        ChapterAction.Resume => State == ChapterAction.Pause,
        ChapterAction.Pause or ChapterAction.File => State != ChapterAction.Pause,
        _ => false
    });

    public ChapterProgress Progress(WorldState world) => Personal ? AlbumProgress(world) : DisplayProgress(world);

    private ChapterProgress AlbumProgress(WorldState world)
    {
        var career = world.Career!;
        var fixture = world.Fixtures.First(f => f.Id.Value == Target);
        if (fixture.Result == null) return new(ChapterStep.AwaitMatch,fixture);
        var first = world.PassportStamps.FirstOrDefault(s => s.CharacterId == career.CharacterId && s.FixtureId == fixture.Id);
        if (first == null) return new(ChapterStep.Missed,fixture);
        var gift = career.TicketGifts?.Find(g => g.Stub.Stamp == first.HistoryId && g.Stub.Fixture == fixture.Id);
        // Binding a pair of notes is permanent even if the stub is donated later.
        if (gift != null && (State != ChapterAction.File || Latest.RelatedEntityIds.Contains(gift.Receipt.Value)))
            return new(ChapterStep.Given,fixture,[first.HistoryId,gift.Receipt]);
        var page = career.Keepsakes?.Find(k => k.FixtureId == fixture.Id && k.Kind == PassportKeepsakeKind.MatchMemory);
        if (page == null) return new(ChapterStep.Write,fixture);
        var ground = world.GroundIdOf(fixture);
        var later = world.Fixtures.Where(f => Season(f.Date) > Season(first.Date) && world.GroundIdOf(f) == ground)
            .ToDictionary(f => f.Id);
        var visits = world.PassportStamps.Where(s => s.CharacterId == career.CharacterId && later.ContainsKey(s.FixtureId))
            .OrderBy(s => s.Date).ThenBy(s => s.FixtureId.Value).ToList();
        foreach (var stamp in visits)
        {
            var next = career.Keepsakes?.Find(k => k.FixtureId == stamp.FixtureId && k.Kind == PassportKeepsakeKind.MatchMemory);
            if (next != null && (State != ChapterAction.File || Latest.RelatedEntityIds.Contains(next.HistoryId.Value)))
                return new(ChapterStep.TwoVisits,later[stamp.FixtureId],[first.HistoryId,page.HistoryId,stamp.HistoryId,next.HistoryId]);
        }
        if (visits.Count > 0) return new(ChapterStep.WriteReturn,later[visits[0].FixtureId]);
        var club = world.Characters[career.CharacterId].ClubAffinity;
        return new(ChapterStep.Return,later.Values.Where(f => f.Result == null && f.Date > world.CurrentDate &&
            f.Kind == FootballFixtureKind.Club && (f.HomeClubId == club || f.AwayClubId == club)).OrderBy(f => f.Date).FirstOrDefault());
    }

    private ChapterProgress DisplayProgress(WorldState world)
    {
        bool started = false;
        foreach (var h in world.History)
        {
            if (h.Id == Opening) started = true;
            if (!started || h.Type is not ("MuseumExhibitionOpened" or HeadquartersCase.Placed)
                || h.RelatedEntityIds.FirstOrDefault() != Owner || h.RestrictedTo is not { Count:1 }
                || !h.RestrictedTo.Contains(new(Owner))) continue;
            bool shelf = h.Type == HeadquartersCase.Placed;
            if (shelf ? h.RelatedEntityIds.ElementAtOrDefault(3) == Target : h.RelatedEntityIds.Skip(1).Contains(Target))
                return new(shelf ? ChapterStep.InOffice : ChapterStep.Exhibition,null,[Source,h.Id]);
        }
        return new(ChapterStep.InStorage);
    }
}

public sealed record ChapterProgress(ChapterStep Step,Fixture? Match = null,EventId[]? Evidence = null);
