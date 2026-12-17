using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>A second witness suggests a theme. Only an explicit joint choice
/// adds their name. Both paths file one ordinary entry in the holder's passport.</summary>
public sealed record WitnessPage(CharacterId Reader,EventId Letter,FixtureId Game,DateOnly Day,
    PassportKeepsakeKind Proposal,bool Joint,EventId Page)
{
    public const string Evidence="PrivateWitnessPage";
    public const int Window=7;
    public static PassportKeepsakeKind Theme(PassportStamp reader,bool firstGround) =>
        reader.Venue==MatchdayVenue.Away ? PassportKeepsakeKind.TravelNotes :
        firstGround ? PassportKeepsakeKind.MatchMemory : PassportKeepsakeKind.TicketCollection;
    [JsonIgnore] public PassportKeepsakeKind Kind=>Joint?Proposal:PassportKeepsakeKind.MatchReport;
    public static string Caption(PassportStamp reader,Fixture game,WorldState world,CharacterId author,bool joint)
    {
        if(game.Result is not { } result) throw new InvalidDataException("A witness page requires a played game.");
        var when=game.Date.ToString("dd.MM.yyyy",System.Globalization.CultureInfo.InvariantCulture);
        var text=joint ? $"{reader.Ground} · {when} · {world.Characters[author].Name} + {world.Characters[reader.CharacterId].Name}"
            : $"{when} · {world.Clubs[game.HomeClubId].Name} {result.HomeGoals}–{result.AwayGoals} {world.Clubs[game.AwayClubId].Name}";
        return text.Length<=PassportKeepsake.MaximumCaptionLength ? text :
            joint ? $"{reader.Ground} · {when}" : $"{when} · {result.HomeGoals}–{result.AwayGoals}";
    }
    public HistoricalEvent Entry(PersonalCareer career,string caption)
    {
        var payload=JsonSerializer.SerializeToUtf8Bytes(new {decision=this,caption});
        var hash=SHA256.HashData([..career.StartedId.Value.ToByteArray(),..payload]);
        return new(new EventId(new Guid(hash.AsSpan(0,16))),Day,Evidence,Joint?"Together":"DifferentFocus",
            [career.CharacterId.Value,Reader.Value,Letter.Value,Game.Value,Page.Value])
            {RestrictedTo=[],Provenance=DataProvenance.Simulated};
    }
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<WitnessPage>? WitnessPages { get; set; }
}
