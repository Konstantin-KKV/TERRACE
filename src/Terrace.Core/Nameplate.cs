using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum NameOrigin { Chosen, Stand, OnTheRoad, Reporter, Archivist }
public sealed record EarnedName(NameOrigin Origin, EventId Source, DateOnly Day, string English, string Russian);

/// <summary>Private register. Published observations retain the signature in force when drafted.</summary>
public sealed record Nameplate(int Sequence, DateOnly From, string Nickname, bool Public, NameOrigin Origin, EventId? Source)
{
    public const string Evidence = "PersonalNameplate";
    public const int Limit = 26;

    public static bool Valid(string? text) => text is { Length: <= Limit } && text == text.Trim() &&
        (text.Length == 0 || text.Any(char.IsLetterOrDigit) &&
         text.All(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '’' or '\'' or '.' ||
            char.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark));

    public HistoricalEvent Entry(PersonalCareer career)
    {
        var input = FormattableString.Invariant($"terrace/name/1/{career.StartedId.Value:N}/{From.DayNumber}/{Sequence}/{Public}/{Origin}/{Source?.Value:N}/{Nickname}");
        var key = new EventId(new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(input)).AsSpan(0,16)));
        var refs = new List<Guid> { career.CharacterId.Value };
        if (Source is { } source) refs.Add(source.Value);
        return new HistoricalEvent(key,From,Evidence,Public ? "Public signature selected." : "Personal signature kept private.",refs)
            { RestrictedTo = [], Provenance = DataProvenance.Simulated };
    }

    public static IReadOnlyList<EarnedName> Earned(WorldState world, PersonalCareer career)
    {
        var earned = new List<EarnedName>();
        var stamps = world.PassportStamps.Where(s => s.CharacterId == career.CharacterId && s.Date >= career.StartedOn)
            .OrderBy(s => s.Date).ThenBy(s => s.FixtureId.Value).ToList();
        if (stamps.FirstOrDefault() is { } stamp)
            earned.Add(new(NameOrigin.Stand,stamp.HistoryId,stamp.Date,"Front Row","Первый ряд"));
        if (stamps.FirstOrDefault(s => s.Venue == MatchdayVenue.Away) is { } away)
            earned.Add(new(NameOrigin.OnTheRoad,away.HistoryId,away.Date,"Last Train","Электричка"));
        if (career.Press?.Reports.Where(r => r.Published != null).MinBy(r => r.Published!.Day)?.Published is { } issue)
            earned.Add(new(NameOrigin.Reporter,issue.Id,issue.Day,"Press Box","Пресс-ложа"));
        if (career.Keepsakes?.FirstOrDefault() is { } note)
            earned.Add(new(NameOrigin.Archivist,note.HistoryId,note.FiledOn,"Archivist","Архивист"));
        return earned;
    }

    public bool Permitted(IReadOnlyList<EarnedName> earned) => Valid(Nickname) && (!Public || Nickname.Length > 0) &&
        (Origin == NameOrigin.Chosen ? Source == null :
            earned.Any(e => e.Day <= From && e.Origin == Origin && e.Source == Source &&
                (e.English == Nickname || e.Russian == Nickname)));
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<Nameplate>? Names { get; set; }
    [JsonIgnore] public Nameplate? CurrentName => Names?.LastOrDefault();

    public string Signature(Character person) =>
        person.Id == CharacterId && CurrentName is { Public: true } card ? card.Nickname : person.Name;
}
