using System.Security.Cryptography;
using System.Text.Json;

namespace Terrace.Core;

/// <summary>Two separate admissions to a national game, one private page to share
/// by choice. A team declaration belongs to the holder, never to the other person.</summary>
public sealed record NationalPage(EventId Choice, EventId Mine, EventId Theirs, EventId Page)
{
    public const int Window = 90;

    public static NationalPage? From(WorldState world, CharacterId peer, OrganizationId group,
        DateOnly invited, DateOnly match)
    {
        if (world.Career is not { National: { Team: not null } side } c ||
            world.Fixtures.Find(f => f.Id == side.Fixture) is not { Kind:FootballFixtureKind.NationalFriendly, Result:not null } game ||
            game.Date >= invited || match.DayNumber - game.Date.DayNumber is < 1 or > Window ||
            !world.Organizations.TryGetValue(group, out var circle) ||
            side.SharesAllocation(game, world.SupporterVenueOf(circle, game)) ||
            c.Keepsakes?.Find(k => k.FixtureId == side.Fixture && k.Kind == PassportKeepsakeKind.MatchMemory &&
                k.FiledOn <= invited) is not { } page) return null;
        PassportStamp? Stamp(CharacterId who) => world.PassportStamps.FirstOrDefault(s =>
            s.CharacterId == who && s.FixtureId == game.Id && s.Date == game.Date);
        if (Stamp(c.CharacterId) is not { PersonalTripId: not null } mine ||
            Stamp(peer) is not { PlanId: not null } theirs || theirs.OrganizationId != group) return null;
        return new(side.Note, mine.HistoryId, theirs.HistoryId, page.HistoryId);
    }
}

public enum IntervalResult { Met, Separated, Absent, Rested, Cancelled, Away }

public sealed record IntervalEnd(DateOnly Day, IntervalResult Result, EventId? HolderStamp,
    EventId? PeerStamp, EventId Source, int? Energy);

/// <summary>Meet at the home end kiosk. Each stamp identifies a person, even when both share one plan receipt.</summary>
public sealed record IntervalMeeting(CharacterId Peer, OrganizationId Group, MatchdayPlanId Plan,
    DateOnly Invited, DateOnly MatchDay, IntervalEnd? End = null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public NationalPage? Programme { get; init; }

    public const string Invitation = "IntervalInvited", Settlement = "IntervalClosed";
    public const int Effort = 2, MinimumEnergy = 30, CooldownDays = 28;

    public static bool SameEnd(PersonalTrip ticket, MatchdayPlan plan) =>
        (SectionSwap.Active(ticket) ? ticket.Place!.Section : (HomeSection?)null) ==
        (plan.Place is { Released:null } place ? place.Section : (HomeSection?)null) ||
        ticket.Result == PersonalTripResult.AttendedWithGroup;

    public IntervalEnd Resolve(PersonalTrip ticket, MatchdayPlan plan, PassportStamp? holder,
        PassportStamp? peer, int energy)
    {
        bool entered = ticket.Result switch
        {
            PersonalTripResult.Attended => holder?.PersonalTripId == ticket.Id,
            PersonalTripResult.AttendedWithGroup => holder?.PlanId == Plan,
            _ => false
        };
        var result = !entered ? IntervalResult.Absent : peer?.PlanId != Plan ? IntervalResult.Away :
            !SameEnd(ticket,plan) ? IntervalResult.Separated :
            energy < MinimumEnergy ? IntervalResult.Rested : IntervalResult.Met;
        return new(MatchDay, result, holder?.HistoryId, peer?.HistoryId, ticket.OutcomeId!.Value,energy);
    }

    public HistoricalEvent Evidence(CharacterId person, PersonalTrip ticket, bool closed)
    {
        var final = closed ? End ?? throw new InvalidOperationException("The interval is still ahead.") : null;
        Guid[] keys = [person.Value,Peer.Value,ticket.Id.Value,ticket.FixtureId.Value,Group.Value,Plan.Value,ticket.BookedId.Value];
        if (Programme is { } p)
            keys = [..keys, p.Choice.Value, p.Mine.Value, p.Theirs.Value, p.Page.Value];
        if (final != null)
        {
            keys = [..keys, final.Source.Value];
            if (final.HolderStamp is { } holder) keys = [..keys,holder.Value];
            if (final.PeerStamp is { } peer) keys = [..keys,peer.Value];
        }
        var kind = closed ? Settlement : Invitation;
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new { kind, keys, Invited, MatchDay, final });
        var id = new EventId(new Guid(SHA256.HashData(bytes).AsSpan(0,16)));
        return new HistoricalEvent(id,final?.Day ?? Invited,kind,final?.Result.ToString() ?? "Home end kiosk",keys)
            { RestrictedTo = [] };
    }
}
