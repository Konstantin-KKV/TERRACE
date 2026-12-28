using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum KitDisposition { Issued, Used, Spare, Unconfirmed }

/// <summary>Simulated squad register. A number belongs to one player in a three-season
/// cycle at one club. It is not a supporter ID or a claim about a real player.</summary>
public sealed record SquadPlayer(Guid Id, ClubId Club, int Number, int From)
{
    public const string Register = "club-player";
    public SportingFigure Figure() => new(Id,Register);

    public static SquadPlayer For(int seed, ClubId club, int number, DateOnly day)
    {
        int season = day.Month >= 7 ? day.Year : day.Year - 1;
        int from = season - ((season - 2026) % 3 + 3) % 3;
        var key = CupPartners.Draw(FormattableString.Invariant($"terrace/squad/1/{seed}/{club.Value:N}/{from}/{number}"));
        return new(new Guid(key.AsSpan(0,16)),club,number,from);
    }

    // Only resolved matches have a public sheet. Eleven starters and three substitutes
    // are selected independently of the garment, the player character and the favourite list.
    public bool Appeared(int seed, Fixture game)
    {
        if (game.Result == null || game.HomeClubId != Club && game.AwayClubId != Club ||
            this != For(seed,Club,Number,game.Date)) return false;
        int offset = CupPartners.Draw(FormattableString.Invariant(
            $"terrace/match-sheet/1/{seed}/{Club.Value:N}/{game.Id.Value:N}"))[0] % 39;
        return (Number - 1 + offset) % 39 < 14;
    }
}

public sealed record KitReport(EventId Trace, Guid Serial, FixtureId Fixture, SquadPlayer Player, bool Played,
    KitDisposition Status, DateOnly On, EventId Record)
{
    public const string Evidence = "PrivateKitRoomReply";

    public static KitReport? Read(WorldState world, TicketStub ticket, ShirtSlip trace, DateOnly on)
    {
        if (trace.Document?.Source != ShirtSource.EquipmentIssue || trace.Action != ShirtAction.Trace ||
            trace.Ticket != ticket.Id || trace.Piece.Fixture != ticket.Fixture || trace.On > on ||
            trace.Piece.Claim is not (ShirtClaim.MatchWorn or ShirtClaim.PlayerIssued) ||
            world.Fixtures.FirstOrDefault(g => g.Id == ticket.Fixture) is not { Result: not null } game)
            return null;
        var club = ticket.Away ? game.AwayClubId : game.HomeClubId;
        var shirt = trace.Piece;
        var player = SquadPlayer.For(world.RandomSeed,club,shirt.Number,game.Date);
        bool played = player.Appeared(world.RandomSeed,game);
        // An issue sheet, a team sheet and the return book answer three different questions.
        // Even a player who appeared can have returned an unused spare or an unlabelled bag.
        int bin = CupPartners.Draw($"terrace/kit-return/1/{shirt.Serial:N}")[0] % 5;
        var status = shirt.Claim == ShirtClaim.PlayerIssued ? KitDisposition.Issued :
            !played || bin == 0 ? KitDisposition.Spare : bin == 1 ? KitDisposition.Unconfirmed : KitDisposition.Used;
        return new(trace.Record,shirt.Serial,game.Id,player,played,status,on,default);
    }

    public string Summary() => FormattableString.Invariant(
        $"Kit return · {Serial:N} · {Player.Club.Value:N} · {Player.Number} · {Player.From} · {Played} · {Status}");
    public Guid[] References(CharacterId reader) => [reader.Value,Trace.Value,Serial,Fixture.Value,Player.Id];
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<KitReport>? KitReports { get; set; }
    public KitReport? KitProof(Guid serial) => KitReports?.Find(r => r.Serial == serial);

    public IEnumerable<SquadPlayer> FollowedPlayers(DateOnly through)
    {
        if (KitReports == null) yield break;
        var marked = FavouritesOn(through).Where(m => m.Figure.Badge == SquadPlayer.Register).Select(m => m.Figure.Id).ToHashSet();
        foreach (var report in KitReports)
            if (report.On <= through && marked.Remove(report.Player.Id)) yield return report.Player;
    }

    // Before kickoff the shirt number is known. A place in the team is not.
    public IEnumerable<SquadPlayer> WatchList(WorldState world, Fixture fixture, DateOnly through) =>
        FollowedPlayers(through).Where(p => (p.Club == fixture.HomeClubId || p.Club == fixture.AwayClubId) &&
            SquadPlayer.For(world.RandomSeed,p.Club,p.Number,fixture.Date) == p);
}
