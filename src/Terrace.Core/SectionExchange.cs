using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>A dated invitation from a local circle, after an actual visit. A second,
/// different section can lead to work together in the existing terrace workshop.</summary>
public sealed record SectionExchange(Guid Match, SectionGame Game, DateOnly Day, CharacterId Contact,
    OrganizationId Circle, EventId Action, EventId? Introduction, EventId Receipt)
{
    public const string Evidence="SocietyExchange";
    public const int Days=6;
    public const int SeasonDays=365;
    public static bool Hosts(Character person,SocietySection hall) =>
        Interest(person,hall.Game) || hall.Local is {} local && person.Skills.Contains(local.Hosts);

    // Check both local registrations and the paid society. A shared city alone
    // never enables a conversation in somebody else's football organization.
    public static bool SharesHall(WorldState world,ClubId home,ClubId guest,SectionPass pass) =>
        SportingSociety.For(world,home) is { } society && society.Code==pass.Society &&
        (home==guest || society.SharedName!=null && SportingSociety.For(world,guest)?.Code==pass.Society);

    public static bool Interest(Character person, SectionGame game) => game switch
    {
        SectionGame.IceHockey=>person.Skills.Overlaps([CharacterSkill.CulturalWork,CharacterSkill.Logistics]),
        SectionGame.Basketball=>person.Skills.Overlaps([CharacterSkill.CulturalWork,CharacterSkill.Mentorship]),
        SectionGame.Volleyball=>person.Skills.Overlaps([CharacterSkill.CommunityWork,CharacterSkill.Finance]),
        _=>person.Skills.Overlaps([CharacterSkill.Strategy,CharacterSkill.Logistics])
    };
    public static string Describe(SectionPass source,EventId? introduction)=>
        introduction==null ? source.Section+" · programme exchange" : source.Section+" · workshop shift";
    public static Guid[] Links(SectionPass pass,CharacterId me,CharacterId guest,OrganizationId circle,EventId action,EventId? intro)=>
        [pass.Result!.Record.Value,pass.Match,me.Value,guest.Value,circle.Value,action.Value,
            ..intro.HasValue ? new[]{intro.Value.Value} : []];
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<SectionExchange>? SectionFriends { get; set; }
}
