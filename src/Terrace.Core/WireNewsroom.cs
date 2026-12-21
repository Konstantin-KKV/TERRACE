using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum WireBeat { Results, CloseGames, Terraces }

public sealed record WireMember(Guid Id, string Name, DateOnly Joined, WireBeat Beat);
public sealed record WireLetter(CharacterId Reporter, string Byline, string Copy, EventId Post,
    DateOnly Shared, EventId? Correction, DateOnly? Updated, string? Clarification);
public sealed record WireCredits(WireMember Editor, WireMember Reporter, WireMember Photographer, WireLetter? Letter);

public sealed partial class PressWire
{
    [JsonInclude, JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateOnly? Staffed { get; private set; }

    [JsonInclude, JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? Contract { get; private set; }

    private Guid StaffKey(DateOnly first, string index) => new(SHA256.HashData(Encoding.UTF8.GetBytes(
        FormattableString.Invariant($"wire/{Opening:N}/{first:yyyy-MM-dd}/{index}"))).AsSpan(0,16));

    public void OpenNewsrooms(DateOnly day)
    {
        if (day < Started) throw new InvalidOperationException("The newspaper has not opened.");
        if (Staffed != null) return;
        Staffed = day;
        Contract = StaffKey(day,"staff");
    }

    // Staff are employees of the fictional papers. They never enter the
    // supporter recruitment pool or spend an existing character's time.
    private static readonly string[] Given =
        ["Anton","Roman","Timur","Lev","Kirill","Ilya","Sergei","Boris","Viktor","Andrei","Maxim","Petr","Daniil","Yuri","Grigory","Semyon"];
    private static readonly string[] Women =
        ["Vera","Lidia","Olga","Zoya","Kira","Nina","Rimma","Oksana","Marina","Natalia","Anna","Taisia","Inna","Daria","Irina","Raisa"];
    private static readonly string[] Family =
        ["Larionov","Sinitsyn","Ershov","Makarov","Somov","Saveliev","Rakitin","Sidorov","Lukin","Rozanov",
         "Sorokin","Gromov","Vavilov","Zorin","Lazarev","Kiselev","Maltsev","Tikhonov","Belyaev","Shubin","Ozerov",
         "Voronin","Gorokhov","Chernov","Maslov","Krylov","Rodin","Komarov","Vlasov","Lvov","Gusev"];

    private WireCredits? Shift(WireScope scope, DateOnly day)
    {
        if (Staffed is not { } joined || joined >= day) return null;
        int desk = (int)scope;
        int term = 36 + 6 * desk;
        int elapsed = Month(day) - Month(joined) - 1;
        int shift = elapsed / term;
        WireMember Hire(bool photo, int intake)
        {
            int rank = intake * 10 + desk * 2 + (photo ? 1 : 0);
            var id = StaffKey(joined,FormattableString.Invariant($"employee/{rank}"));
            int slot = id.ToByteArray()[0] % Given.Length;
            bool woman = (id.ToByteArray()[1] & 1) == 1;
            var name = (woman ? Women : Given)[slot] + " " + Family[rank % Family.Length] + (woman ? "a" : "");
            int offset = photo ? intake * 24 : Math.Max(0,intake-1) * term;
            var hired = offset == 0 ? joined : new DateOnly(joined.Year,joined.Month,1).AddMonths(offset+1);
            return new WireMember(id,name,hired,(WireBeat)((intake + desk + (photo ? 1 : 0)) % 3));
        }
        // A reporter takes over at the end of the editor's term. A photo
        // contract runs for two years and can span an editorial transition.
        return new(Hire(false,shift),Hire(false,shift+1),Hire(true,elapsed / 24),null);
    }

    private static int Preference(WireMember? staff,Story lead) => staff?.Beat switch
    {
        WireBeat.Results => Math.Min(4,lead.Goals),
        WireBeat.CloseGames => lead.Game == null ? 0 : Math.Max(0,4 - lead.Margin),
        WireBeat.Terraces => lead.Context != null || lead.Game == null ? 4 : 0,
        _ => 0
    };

    private WireLetter? Correspondence(WorldState world, WireScope scope, DateOnly date, Story story)
    {
        if (Staffed is not { } began || date <= began || story.Game == null ||
            scope is not (WireScope.National or WireScope.Independent) ||
            world.Career?.Press is not { } book) return null;
        var desk = scope == WireScope.National ? PressDesk.FinalScore : PressDesk.InTheEnd;
        var dispatch = book.Reports.Find(r => r.Fixture == story.Game.Id && r.Result == story.Source.Id &&
            r.Desk == desk && r.Circle == null && r.Published != null && r.Post != null &&
            r.Post.Day > began && r.Post.Day < date && Month(r.Post.Day) == Month(date)-1);
        if (dispatch?.Post is not { } post) return null;
        var note = dispatch.Correction is { } update && update.Day < date ? update : null;
        return new WireLetter(dispatch.Reporter,dispatch.Byline,dispatch.Copy,post.Id,post.Day,
            note?.Id,note?.Day,note?.Copy);
    }
}
