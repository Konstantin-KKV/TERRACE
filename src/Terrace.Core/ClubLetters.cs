using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum ClubInterest { Paused, Following, Travelling, Regular }
public sealed record ClubCutting(EventId Report,FixtureId Match,DateOnly On,bool Returned,EventId Record);

/// <summary>One private exchange per kept comparison. The recipient reads the result
/// independently, even if the sender subsequently pauses their own interest.</summary>
public sealed record ClubLetter(ClubId Team,CharacterId Reader,EventId Meeting,DateOnly Sent,EventId Record)
{
    public const string Posted="PrivateClubLetter",Answered="PrivateClubCutting";
    public const int Days=14,Hours=1,Season=365;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ClubCutting? Cutting {get;init;}

    public static bool Eligible(ClubConversation meeting,ClubFollowing? current,DateOnly day) =>
        meeting.Reply==ClubReply.Compare && meeting.Invitation!=null &&
        day.DayNumber-meeting.Day.DayNumber is >=1 and <=Days &&
        current?.Record==meeting.Following && current.Active();

    public bool Covers(Fixture game,ClubId primary) => game.Kind==FootballFixtureKind.Club &&
        game.Result!=null && game.Date.DayNumber-Sent.DayNumber is >=1 and <=Season &&
        (game.HomeClubId==Team || game.AwayClubId==Team) &&
        game.HomeClubId!=primary && game.AwayClubId!=primary;

    public Guid[] Links(CharacterId actor)=>[actor.Value,Reader.Value,Team.Value,Meeting.Value];
    public Guid[] ReplyLinks(CharacterId actor,ClubCutting reply) =>
        [..Links(actor),Record.Value,reply.Report.Value,reply.Match.Value];
    public const string Caption="Two away ends · sent a copy of my notes.";
    public static string ReplyText(Fixture game,bool returned) =>
        !returned ? "Two away ends · correspondence ended." :
            FormattableString.Invariant($"Two away ends · a newspaper cutting · {game.Result!.Value.HomeGoals}–{game.Result!.Value.AwayGoals}.");

    // A background reply must not consume the next fixture's identifier.
    public HistoricalEvent Reply(CharacterId actor,Fixture game,ClubCutting result)
    {
        var links=ReplyLinks(actor,result);
        var text=ReplyText(game,result.Returned);
        var stamp=System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(
            new { Type=Answered,links,text,result.On });
        var id=new EventId(new Guid(System.Security.Cryptography.SHA256.HashData(stamp).AsSpan(0,16)));
        return new(id,result.On,Answered,text,links) { RestrictedTo=[] };
    }

    public ClubInterest Interest(DateOnly on) =>
        on<Sent || on.DayNumber-Sent.DayNumber>Season || Cutting is {Returned:false} stop && on>=stop.On
            ? ClubInterest.Paused : Cutting is {Returned:true} sent && on>=sent.On
            ? ClubInterest.Regular : ClubInterest.Following;
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<ClubLetter>? ClubLetters {get;set;}

    public ClubInterest OtherInterest(ClubId team)
    {
        if (LatestClub(team) is not {} choice || !choice.Active()) return ClubInterest.Paused;
        var count=Trips.Count(t=>t.OtherSide==choice.Record && t.Result==PersonalTripResult.Attended);
        return count switch { 0=>ClubInterest.Following,1=>ClubInterest.Travelling,_=>ClubInterest.Regular };
    }
}
