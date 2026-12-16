using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum ClubReply { Invite, Decline, Compare }

/// <summary>One voluntary conversation about a real absence. Neither a ticket nor the
/// two declarations tell a group anything. Only a kept invitation changes the tie.</summary>
public sealed record ClubConversation(ClubId Team, EventId Following, EventId Admission, FixtureId Missed,
    CharacterId Friend, DateOnly Day, ClubReply Reply, EventId? Invitation, EventId Record)
{
    public const string Evidence = "PrivateClubConversation";
    public const int Window = 14;
    public int Hours() => Reply == ClubReply.Compare ? 2 : 1;
    public bool CanMeet(DateOnly date) => Reply == ClubReply.Invite && date > Day && date.DayNumber-Day.DayNumber <= Window;
    public Guid[] References(CharacterId fan) =>
        [fan.Value,Friend.Value,Team.Value,Following.Value,Admission.Value,Missed.Value,
            ..Invitation.HasValue ? new[]{Invitation.Value.Value} : []];
    public string Caption() => FormattableString.Invariant($"Two away ends · {Reply} · {Day:yyyy-MM-dd} · {Hours()}h");

    // An introduction must be visible to the supporter. Never infer acquaintances
    // from a hidden attitude. A recent meeting provides independent prior evidence.
    public static bool Knows(WorldState world,PersonalCareer career,CharacterId other,DateOnly date,Func<EventId,bool> earlier) =>
        world.SupporterBackgrounds.Any(b => b.Ties.Any(t => t.IsKnown &&
            (t.From == career.CharacterId && t.To == other || t.From == other && t.To == career.CharacterId))) ||
        career.Commitments.Any(c => c.Kind == CareerCommitmentKind.MeetSupporter && c.Counterpart == other &&
            c.On <= date && earlier(c.RecordId));

    public static ClubConversation? Ask(WorldState world, PersonalCareer career, PersonalTrip ticket, CharacterId friend,
        DateOnly date, Func<EventId,bool> earlier)
    {
        if (ticket.OtherSide is not { } link || ticket.Result != PersonalTripResult.Attended ||
            ticket.OutcomeId is not { } admission || !earlier(admission) ||
            career.OtherClubs?.Find(e => e.Record == link) is not { } choice ||
            friend == career.CharacterId || !world.Characters.TryGetValue(friend,out var guest) ||
            guest.ClubAffinity != choice.Primary || guest.Age(date) < 16 || !Knows(world,career,friend,date,earlier)) return null;
        var game = world.Fixtures.First(f => f.Id == ticket.FixtureId);
        if (date <= game.Date || date.DayNumber - game.Date.DayNumber > Window) return null;
        var missed = world.Fixtures.Where(f => f.Date == game.Date && f.Result != null &&
            f.Kind == FootballFixtureKind.Club && (f.HomeClubId == choice.Primary || f.AwayClubId == choice.Primary))
            .OrderBy(f => f.Id.Value).FirstOrDefault();
        if (missed == null || world.PassportStamps.Any(s => s.CharacterId == career.CharacterId && s.FixtureId == missed.Id)) return null;
        var objects = world.CharacterBeliefs.Any(b => b.CharacterId == friend && b.IsDeclared &&
            b.Dimension == BeliefDimension.Traditionalism && b.Value > 0);
        return new(choice.Other,choice.Record,admission,missed.Id,friend,date,
            objects ? ClubReply.Decline : ClubReply.Invite,null,default);
    }

    public ClubConversation Meeting(DateOnly date) =>
        this with { Day=date, Reply=ClubReply.Compare, Invitation=Record, Record=default };
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<ClubConversation>? Conversations { get; set; }
}
