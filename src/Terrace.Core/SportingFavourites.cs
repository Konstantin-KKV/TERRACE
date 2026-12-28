using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>A cup player has a character ID. A municipal instructor's badge is local to one venue.</summary>
public readonly record struct SportingFigure(Guid Id,string? Badge)
{
    public static IEnumerable<SportingFigure> At(CourtSlot slot,CupPartners? players)
    {
        if (slot.IsCup && players != null)
        {
            yield return new(players.First.Value,null);
            yield return new(players.Second.Value,null);
        }
        else if (!slot.IsCup && slot.Meet == null && !slot.IsShift && slot.Instructor.Present)
            yield return new(slot.Venue.Value,slot.Instructor.Badge);
    }

    public static IEnumerable<SportingFigure> Played(CourtSession session) =>
        session is { Result: CourtResult.Completed, Record: not null } ? At(session.Slot(),session.Round?.Partners) : [];
}

/// <summary>One dated entry, edit or withdrawal in the owner's private list. The source is always the settled receipt.</summary>
public sealed record SportingMemory(int Sequence,DateOnly Day,SportingFigure Figure,EventId Source,string Note,bool Following)
{
    public const string Evidence = "PrivateSportingMemory";
    public const int Limit = 96;

    public bool CanFollow(SportingMemory? prior,CourtSession source) =>
        source.Record == Source && source.Day <= Day && SportingFigure.Played(source).Contains(Figure) && ValidEdit(prior);

    public bool CanFollowPlayer(SportingMemory? prior,KitReport proof) =>
        proof.Record == Source && proof.On <= Day && proof.Player.Figure() == Figure && ValidEdit(prior);

    private bool ValidEdit(SportingMemory? prior)
    {
        if (Note == null || Note.Length > Limit || Note.Trim() != Note ||
            Note.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) is System.Globalization.UnicodeCategory.Format
                or System.Globalization.UnicodeCategory.LineSeparator or System.Globalization.UnicodeCategory.ParagraphSeparator
                or System.Globalization.UnicodeCategory.Surrogate)) return false;
        if (!Following) return prior is { Following: true } && Source == prior.Source && Note == "";
        return prior is not { Following: true } || Source != prior.Source || Note != prior.Note;
    }

    public HistoricalEvent Entry(PersonalCareer career)
    {
        string key = FormattableString.Invariant(
            $"sport-memory/v1/{career.StartedId.Value:N}/{Sequence}/{Day.DayNumber}/{Figure.Id:N}/{Figure.Badge}/{Source.Value:N}/{Following}/{Note}");
        var id = new EventId(new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(key)).AsSpan(0,16)));
        return new(id,Day,Evidence,"Personal sports book updated.",[career.CharacterId.Value,Source.Value])
            { RestrictedTo = [], Provenance = DataProvenance.Simulated };
    }
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<SportingMemory>? SportingMemories { get; set; }
    public IEnumerable<SportingMemory> FavouritesOn(DateOnly day) =>
        (SportingMemories ?? []).Where(m => m.Day <= day).GroupBy(m => m.Figure)
            .Select(g => g.Last()).Where(m => m.Following).OrderByDescending(m => m.Sequence);

    /// <summary>Season highlights credit only the people in the actual game or lesson. No automatic semifinal carry-over.</summary>
    public IEnumerable<(SportingFigure Figure,CourtSession Source)> FavouriteSeason(DateOnly through)
    {
        var followed = FavouritesOn(through).Select(m => m.Figure).ToHashSet();
        if (followed.Count == 0) yield break;
        foreach (var session in (Sport ?? []).AsEnumerable().Reverse())
        {
            if (session.Day.Year != through.Year || session.Day > through) continue;
            foreach (var figure in SportingFigure.Played(session))
                if (followed.Contains(figure)) yield return (figure,session);
        }
    }
}
