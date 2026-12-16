using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum CityActivity { PrintTable, Training, Exhibition }

/// <summary>One actual two-hour meeting. The venue is its historical location, not a lookup of today's seat.</summary>
public sealed record CityVisit(DateOnly On,CityActivity Activity,OrganizationId Group,CharacterId Host,
    string City,string Place,int Capacity,IReadOnlyList<CharacterId> Participants,
    HeadquartersDecisionId? Tenancy,Guid? Venue,decimal Rate,EventId Meeting,Guid Payment,EventId Receipt)
{
    public const string HistoryType = "CityVisit";
    public const string FollowUp = "CityInvitationAccepted";
    public const string Declined = "CityInvitationDeclined";
    public const string Fee = "City session";
    public const int Hours = 2;
    public const int CourtPlaces = 10;

    public static bool Scheduled(CityActivity activity,DateOnly day) => (activity,day.DayOfWeek) switch
    {
        (CityActivity.PrintTable,DayOfWeek.Wednesday) => true,
        (CityActivity.Training,DayOfWeek.Saturday) => true,
        (CityActivity.Exhibition,DayOfWeek.Sunday) => true,
        _ => false
    };

    // Personal printing supplies, shared court hire or an exhibition programme.
    public static decimal Price(CityActivity activity) => activity switch
    {
        CityActivity.PrintTable => 3m, CityActivity.Training => 5m, CityActivity.Exhibition => 1m,
        _ => throw new ArgumentOutOfRangeException(nameof(activity))
    };

    public static decimal Quote(CityActivity activity,decimal rate) => decimal.Round(Price(activity) * rate,2);

    public static string Summary(CityActivity activity,string city,string place,int seats,decimal rate) =>
        FormattableString.Invariant($"{activity} · {city} · {place} · {seats} · {rate:G29}");

    public static Guid[] Links(CharacterId visitor,OrganizationId group,CharacterId host,EventId meeting,Guid payment,
        HeadquartersDecisionId? tenancy,Guid? venue,IReadOnlyList<CharacterId> crew) =>
        [visitor.Value,group.Value,host.Value,meeting.Value,payment,.. tenancy is { } lease ? new[] { lease.Value } : [],
            .. venue is { } site ? new[] { site } : [],.. crew.Where(id => id != host).Select(id => id.Value)];
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<CityVisit>? CityVisits { get; set; }
}
