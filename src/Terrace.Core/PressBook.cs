using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum PressDesk { FinalScore, InTheEnd }
public enum ReaderVoice { SharedEnd, OtherEnd, Correction }

/// <summary>One signed observation. Attributed writing is deliberately separate from score and source.</summary>
public sealed record Dispatch(FixtureId Fixture, CharacterId Reporter, string Byline, EventId Result,
    EventId Stamp, DateOnly Played, string Ground, string Home, string Away, int HomeGoals, int AwayGoals,
    PressDesk Desk, DateOnly Filed, string Copy, EventId DraftId)
{
    public PublishedCopy? Published { get; init; }
    public DispatchCorrection? Correction { get; init; }
    public PressPost? Post { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public StandCopy? Circle { get; init; }

    [JsonIgnore] public DateOnly Deadline => PressBook.Close(Played, Desk);
    [JsonIgnore] public string Score => FormattableString.Invariant($"{HomeGoals}–{AwayGoals}");
    [JsonIgnore] public string Match => $"{Home} — {Away}";
    [JsonIgnore] public string Citation => FormattableString.Invariant($"{Played:yyyy-MM-dd} · {Match} · {Score} · {Ground}");
    [JsonIgnore] public string SignedCopy => $"{Desk} · {Byline} · {Citation} · {Copy}";

    public IEnumerable<EventId> RecordIds()
    {
        yield return DraftId;
        if (Published is { } issue) yield return issue.Id;
        if (Circle is { } copy) yield return copy.Id;
        if (Correction is { } correction) yield return correction.Id;
        if (Post is { } post)
        {
            yield return post.Id;
            if (post.Reply is { } reply) yield return reply.Id;
        }
    }

    public int Hours(DateOnly on) => (Filed == on ? 1 : 0)
        + (Published?.Day == on ? PressBook.EditingHours(Desk) : 0) + (Correction?.Day == on ? 1 : 0);
}

public sealed record PublishedCopy(EventId Id, DateOnly Day, Guid Payment);
public sealed record DispatchCorrection(EventId Id, DateOnly Day, string Copy);
public sealed record PressPost(EventId Id, DateOnly Day, ReaderLetter? Reply = null)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public MatchPrint? Photo {get;init;}
}
public sealed record ReaderLetter(EventId Id, DateOnly Day, CharacterId Reader, string Byline, ReaderVoice Voice)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public StandQuestion? Question {get;init;}
}

/// <summary>Personal commissions only. Group issues keep their separate print and circulation terms.</summary>
public sealed class PressBook
{
    public const string FeeCategory = "Match report";
    public const string Drafted = "PressDraft";
    public const string Issued = "PressIssue";
    public const string Updated = "PressCorrection";
    public const string Shared = "PressShare";
    public const string Replied = "PressLetter";
    public const int Limit = 200;
    public const int Cycle = 28;
    public const int Slots = 2;
    public const int UpdateDays = 7;

    public List<Dispatch> Reports { get; init; } = [];
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<Negative>? Film {get;set;}
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<PrintEntry>? Publication { get; set; }
    public bool FollowFinalScore { get; set; } = true;
    public bool FollowInTheEnd { get; set; } = true;

    public static bool ValidCopy(string? text) => !string.IsNullOrWhiteSpace(text) && text.Length <= Limit
        && text == text.Trim() && !text.Any(char.IsControl);
    public static int EditingHours(PressDesk desk) => desk == PressDesk.FinalScore ? 1 : 2;
    public static decimal Fee(PressDesk desk) => desk == PressDesk.FinalScore ? 4m : 7m;
    public static DateOnly Close(DateOnly date, PressDesk desk) => DateOnly.FromDayNumber(
        Math.Min(DateOnly.MaxValue.DayNumber, date.DayNumber + (desk == PressDesk.FinalScore ? 2 : 7)));
    public static bool IsRecord(string type) => type is Drafted or Issued or Updated or Shared or Replied or StandCopy.Evidence;

    // Press actions are derived from immutable evidence, never from the next public calendar draw.
    public static EventId Key(EventId start, FixtureId fixture, DateOnly day, string action)
    {
        var key = FormattableString.Invariant($"terrace/press/v1/{start.Value:N}/{fixture.Value:N}/{day.DayNumber}/{action}");
        return new EventId(new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(key)).AsSpan(0,16)));
    }

    public static IEnumerable<HistoricalEvent> Evidence(PersonalCareer career, Dispatch report)
    {
        HistoricalEvent Entry(string type, DateOnly day, string copy, params Guid[] links) =>
            new(Key(career.StartedId, report.Fixture, day, type), day, type, copy,
                [report.Reporter.Value, report.Fixture.Value, report.Result.Value, .. links])
                { RestrictedTo = [], Provenance = DataProvenance.Simulated };
        yield return Entry(Drafted, report.Filed, report.SignedCopy, report.Stamp.Value);
        if (report.Published is not { } issue) yield break;
        yield return Entry(Issued, issue.Day, report.SignedCopy, report.DraftId.Value, issue.Payment);
        if (report.Correction is { } update)
            yield return report.Post?.Reply is {Question.Source:{ } fact} witness
                ? Entry(Updated,update.Day,update.Copy,issue.Id.Value,witness.Id.Value,fact.Source.Value)
                : Entry(Updated,update.Day,update.Copy,issue.Id.Value);
        if (report.Circle is { } copy)
            yield return Entry(StandCopy.Evidence,copy.Day,report.SignedCopy,issue.Id.Value,copy.Group.Value,copy.Attendance.Value);
        if (report.Post is not { } post) yield break;
        yield return post.Photo is { } photo
            ? Entry(Shared,post.Day,report.Citation+" · "+photo.Lens+" · "+photo.Byline,issue.Id.Value,photo.Moment.Source.Value)
            : Entry(Shared,post.Day,report.Citation,issue.Id.Value);
        if (post.Reply is { } reply)
        {
            var heading=reply.Byline+" · "+reply.Voice;
            yield return reply.Question is {Source:{ } source} question
                ? Entry(Replied,reply.Day,heading+" · "+question.Focus,post.Id.Value,reply.Reader.Value,source.Source.Value)
                : Entry(Replied,reply.Day,heading,post.Id.Value,reply.Reader.Value);
        }
    }
}

/// <summary>One restricted circulation of an author's signed column. Filing the
/// copy is a local editorial preference and leaves the original intact.</summary>
public sealed record StandCopy(EventId Id, DateOnly Day, OrganizationId Group, EventId Attendance, bool Filed=false)
{
    public const string Evidence="SupporterCircleCopy";

    public static bool Together(Dispatch article,MatchdayPlan plan) =>
        plan.FixtureId==article.Fixture && plan.Outcome is {Attendance:>1} outcome &&
        outcome.ResolvedOn==article.Played && outcome.Attendees.Contains(article.Reporter);
}

public sealed record FeaturedColumn(EventId Post, DateOnly Since);

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public FeaturedColumn? FeaturedColumn { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PressBook? Press { get; set; }
}
