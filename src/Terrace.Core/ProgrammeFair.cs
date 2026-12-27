using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum ProgrammeAction { Purchase, Exchange, Gift, Inherit }
public enum ProgrammeSource { Stall, Estate }

/// <summary>Two different print copies may cover the same fixture. A later owner
/// receives the actual copy, including its folds and original issue date.</summary>
public sealed record MatchProgramme(Guid Serial, FixtureId Fixture, DateOnly Printed, ProgrammeSource Source,
    int Wear, ClubId Club)
{
    public const int DaysListed = 56;
    public int Condition(DateOnly on) => TicketStub.PaperCondition(Wear,Printed,on);
    public int Ask(DateOnly on) => Source != ProgrammeSource.Stall ? 0 :
        Math.Max(2, (Condition(on) + 10) / 14 - (on.DayNumber - Printed.DayNumber) / 21);

    public static MatchProgramme Issue(Fixture game, ClubId club, ProgrammeSource source)
    {
        if (game.Kind != FootballFixtureKind.Club || game.Result == null ||
            game.HomeClubId != club && game.AwayClubId != club)
            throw new InvalidOperationException("The issue needs a completed club match.");
        var print = CupPartners.Draw($"programme/1/{game.Id.Value:N}/{club.Value:N}/{source}");
        return new(new Guid(print.AsSpan(0,16)),game.Id,game.Date,source,
            (source == ProgrammeSource.Estate ? 18 : 4) + print[17] % 14,club);
    }

    public static bool Listed(Fixture f, ClubId club, DateOnly on) =>
        f.Kind == FootballFixtureKind.Club && f.Result != null &&
        (f.HomeClubId == club || f.AwayClubId == club) &&
        on.DayNumber - f.Date.DayNumber is > 0 and <= DaysListed;

    public static bool CanSwap(ProgrammeMove held, MatchProgramme offered, DateOnly day) =>
        held.Item.Fixture != offered.Fixture && held.On < day && held.Item.Condition(day) >= 50;
}

/// <summary>The private family file names one beneficiary. A second family visit
/// after four weeks releases the reserved copy. It never creates a passport stamp.</summary>
public sealed record ProgrammeLegacy(CharacterId Beneficiary, EventId Origin, EventId Release, MatchProgramme Copy,
    DateOnly Released)
{
    public static ProgrammeLegacy? For(WorldState world, PersonalCareer career, DateOnly day)
    {
        if (career.Origin is not { Reason:ClubReason.Family } story || story.On >= day) return null;
        var meeting = career.Activities.FirstOrDefault(a => a.Kind == PersonalActionKind.Family &&
            a.On.DayNumber - story.On.DayNumber >= 28 && a.On <= day);
        if (meeting == null) return null;
        var stamp = world.PassportStamps.FirstOrDefault(s => s.CharacterId == career.CharacterId &&
            s.HistoryId == story.Home && s.Venue == MatchdayVenue.Home && s.HostClubId == story.Primary);
        if (stamp == null || world.Fixtures.FirstOrDefault(f=>f.Id==stamp.FixtureId) is not {Result:not null} game)
            return null;
        return new(career.CharacterId,story.Record,meeting.RecordId,
            MatchProgramme.Issue(game,story.Primary,ProgrammeSource.Estate),meeting.On);
    }
}

public sealed record ProgrammeMove(ProgrammeAction Action, DateOnly On, CharacterId Actor,
    MatchProgramme Item, Guid? Outgoing, CharacterId? Recipient, EventId? Previous,
    ProgrammeLegacy? Legacy, int Paid, Guid? Debit, EventId Record)
{
    public const string Evidence = "PrivateProgrammeTransfer";
    public const string Payment = "Programme fair";
    public string Caption() => FormattableString.Invariant(
        $"Programme · {Action} · {Item.Serial:N} · {Item.Condition(On)}/100 · {Paid} · 1 h");
    public Guid[] References() => [Actor.Value,Item.Serial,Item.Fixture.Value,Item.Club.Value,
        ..Outgoing is { } sent ? new[]{sent} : [],
        ..Recipient is { } fan ? new[]{fan.Value} : [],
        ..Previous is { } prior ? new[]{prior.Value} : [],
        ..Legacy is { } origin ? new[]{origin.Origin.Value,origin.Release.Value} : [],
        ..Debit is { } payment ? new[]{payment} : []];

    public static Dictionary<Guid,ProgrammeMove> Holdings(IEnumerable<ProgrammeMove> moves)
    {
        var owned = new Dictionary<Guid,ProgrammeMove>();
        foreach (var move in moves)
        {
            if (move.Outgoing is { } sent) owned.Remove(sent);
            if (move.Action != ProgrammeAction.Gift) owned.Add(move.Item.Serial,move);
        }
        return owned;
    }
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<ProgrammeMove>? Programmes { get; set; }
}
