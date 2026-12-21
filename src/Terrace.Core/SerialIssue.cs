using System.Text;
using System.Text.Json;
using System.Security.Cryptography;

namespace Terrace.Core;

public sealed record SeriesPlan(string Title, PressDesk Beat, int Delay, EventId? Letter = null, EventId? SecondPost = null);

// The dated print order owns a single edition. Later sales reference the
// agreed terms, never the reader's current nickname or today's profile.
public sealed record SerialIssue(SeriesPlan Plan, int Number, CharacterId? Contributor, string? Byline,
    ReaderVoice? Column, string? SecondAuthor, string? SecondCopy, int Reach, DateOnly Release, Guid Receipt, decimal Fee)
{
    public const string FeeCategory = "Personal: Column fee";
    [System.Text.Json.Serialization.JsonIgnore] public decimal Cost => (Number == 1 ? 2m : 0m) + 1m + Fee + (SecondCopy == null ? 0m : 1m);
    public static bool ValidName(string? title) => PressBook.ValidCopy(title) && title!.Length is >= 2 and <= 36 &&
        title.Any(char.IsLetterOrDigit) && title.IsNormalized(NormalizationForm.FormC) &&
        !title.Any(c => char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format);

    public static IEnumerable<ReaderLetter> Volunteers(WorldState w, PersonalCareer career, DateOnly day)
    {
        if (career.Press == null) yield break;
        // A public witness has already opted into the discussion. A correction
        // or an unresolved witness question is never an invitation to reprint.
        foreach (var source in career.Press.Reports.AsEnumerable().Reverse())
        {
            if (source.Reporter != career.CharacterId || source.Circle != null || source.Published == null ||
                source.Post?.Reply is not { Question:null } letter || letter.Reader == career.CharacterId ||
                letter.Voice == ReaderVoice.Correction || day.DayNumber-letter.Day.DayNumber is < 0 or > 90 ||
                !w.Characters.TryGetValue(letter.Reader,out var author) || author.Age(day) < 18 ||
                letter.Day < source.Post.Day)
                continue;
            yield return letter;
        }
    }

    public static bool Available(WorldState w,PersonalCareer career, ReaderLetter letter,DateOnly day) =>
        !career.Muted(letter.Reader) && !(w.Characters[letter.Reader].SteppedBackOn <= day) &&
        !w.SectionDuty(letter.Reader,day) && !w.CourtDuty(letter.Reader,day) &&
        !w.PassportStamps.Any(s => s.CharacterId == letter.Reader && s.Date == day) &&
        !w.CommunityEvents.Any(e => e.Outcome is { } o && o.Date == day && o.Participants.Contains(letter.Reader));

    public static IEnumerable<Dispatch> BackPages(PersonalCareer career, Dispatch first, DateOnly on) =>
        (career.Press?.Reports ?? []).Where(r => r.Fixture != first.Fixture && r.Reporter == career.CharacterId &&
            r.Circle == null && r.Published != null && r.Post != null && r.Post.Day < on).OrderByDescending(r => r.Played);

    internal static SerialIssue? Compose(WorldState world, PersonalCareer career, Dispatch report, DateOnly day,
        IReadOnlyList<PrintEntry> ledger, SeriesPlan? plan, DateOnly due)
    {
        var last = ledger.LastOrDefault();
        var prior = last is { Closed:false } ? last.Series : null;
        if (prior != null && (plan?.Title != prior.Plan.Title || plan.Beat != prior.Plan.Beat))
            throw new InvalidOperationException("Keep the agreed title and beat until closing this publication.");
        if (plan == null) return null;
        if (!ValidName(plan.Title) || !Enum.IsDefined(plan.Beat) || plan.Delay is not (0 or 2))
            throw new InvalidOperationException("Invalid periodical plan.");
        ReaderLetter? author = null;
        Dispatch? second = null;
        if (plan.Letter is { } letter)
        {
            author = Volunteers(world,career,day).FirstOrDefault(l => l.Id == letter)
                ?? throw new InvalidOperationException("This reader is unavailable.");
            if (ledger.Any(i => i.Action == PrintAction.Order && i.Series?.Plan.Letter == letter))
                throw new InvalidOperationException("A signed letter cannot be printed twice.");
        }
        if (plan.SecondPost is { } post)
            second = BackPages(career,report,day).FirstOrDefault(p => p.Post!.Id == post)
                ?? throw new InvalidOperationException("Select another published article.");
        var number = (prior?.Number ?? 0) + 1;
        var reach = (plan.Beat == report.Desk ? 1 : -1) + (second != null ? 1 : 0) + (author != null ? 2 : 0);
        if (author != null && prior?.Contributor == author.Reader) reach++;
        if (prior != null && ledger.Any(e => e.Fixture == last!.Fixture && e.Sold > 0) &&
            day.DayNumber - prior.Release.DayNumber <= 42) reach++;
        var terms = new { career.StartedId, plan, number, day, due, report.Fixture, report.Byline, report.Copy, Post = report.Post?.Id,
            Author = author?.Reader, Second = second?.Copy, reach };
        var receipt = new Guid(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(terms)).AsSpan(0,16));
        return new SerialIssue(plan,number,author?.Reader,author?.Byline,author?.Voice,second?.Byline,second?.Copy,reach,due,receipt,author != null ? 2m : 0m);
    }

    public FinancialTransaction? Payment(PersonalCareer career,PrintEntry entry) =>
        Contributor is { } writer && entry.Action == PrintAction.Order
            ? new(PressBook.Key(career.StartedId,entry.Fixture,entry.Day,FeeCategory).Value,
                entry.Day,Fee,IndependentPublication.Account(career),writer.Value.ToString(),FeeCategory)
            : null;
}
