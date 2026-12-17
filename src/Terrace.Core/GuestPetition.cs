using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum GuestRuling { ExtraPlaces, NoReserve, QueueCleared, Withdrawn, TooLate }
public sealed record GuestAnswer(DateOnly On, GuestRuling Reason, int Added);
public sealed record GuestVote(CharacterId Person, int Weight, bool Supports);

/// <summary>One application per match, made on behalf of the paid queue. The seats
/// come from a small host reserve, never from another order or the individual place.</summary>
public sealed record GuestPetition(OrganizationId Owner, Guid Order, DateOnly Filed, int Requested,
    int Waiting, GovernanceKind Governance, IReadOnlyList<GuestVote> Ballot, int Required,
    Guid? Payment, GuestAnswer? Answer = null)
{
    public const string FiledType = "GuestPetitionFiled", DecisionType = "GuestPetitionAnswered";
    public const string Category = "Guest allocation petition";
    [JsonIgnore] public int Support => Ballot.Where(v=>v.Supports).Sum(v=>v.Weight);
    [JsonIgnore] public bool Mandate => Required>0 && Support>=Required;
    [JsonIgnore] public DateOnly Due => Filed.AddDays(1);
    public static decimal Fee(int places) => places switch
    {
        1=>3m, 2=>5m, _=>throw new ArgumentOutOfRangeException(nameof(places))
    };

    // Fictional stewarding policy. The home office checks the queue the next
    // morning before any new issue. A pair is a single request, never split.
    public GuestAnswer Decide(GuestSector original,Fixture fixture)
    {
        var pool=original with {Petition=null};
        var remaining=pool.Availability(Due,Owner);
        int notice=fixture.Date.DayNumber-Due.DayNumber;
        int reserve=pool.Capacity switch
        {
            4=>notice>=4 ? 1 : 0,
            6=>notice>=4 && pool.Orders.Count(o=>o.Group!=null && o.ReturnedOn==null)>=2 ? 2 : 1,
            8=>2,
            _=>0
        };
        var reason=pool.Orders.Any(o=>o.Payment==Order && o.ReturnedOn!=null) ? GuestRuling.Withdrawn :
            remaining.Waiting==0 || remaining.TotalWaiting<Requested ? GuestRuling.QueueCleared :
            notice<2 ? GuestRuling.TooLate :
            reserve<Requested ? GuestRuling.NoReserve : GuestRuling.ExtraPlaces;
        return new(Due,reason,reason==GuestRuling.ExtraPlaces ? Requested : 0);
    }

    public HistoricalEvent Evidence(GuestSector pool,Fixture fixture,bool reply)
    {
        var part=reply ? this : this with {Answer=null};
        var bytes=JsonSerializer.SerializeToUtf8Bytes(new {pool.Match,pool.Ground,pool.Capacity,fixture.HomeClubId,fixture.Date,part});
        var id=new EventId(new Guid(SHA256.HashData(bytes).AsSpan(0,16)));
        Guid[] ids=[Owner.Value,pool.Match.Value,fixture.HomeClubId.Value,pool.Ground.Value,Order,..Payment is { } p ? new[]{p}:Array.Empty<Guid>()];
        var text=reply ? $"Visitors’ allocation · {Answer!.Reason} · +{Answer.Added}" :
            $"Visitors’ petition · {Support}/{Required} · {Requested} requested";
        return new HistoricalEvent(id,reply ? Due : Filed,reply ? DecisionType : FiledType,text,ids){RestrictedTo=[Owner]};
    }
}