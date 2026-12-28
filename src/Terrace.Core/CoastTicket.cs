using System.Security.Cryptography;
using System.Text.Json;

namespace Terrace.Core;

/// <summary>Personal passage on the fictional Northport exchange. A clearance
/// filed at purchase uses today's time. The ticket still owns matchday hours.</summary>
public sealed record CoastTicket(EventId Bulletin, bool Permit, int BookingHours, decimal Supplement, DateOnly Deadline)
{
    public const decimal RailFare=46m, ExpressFare=75m;
    public const string Receipt="PersonalCoastTicket";
    public const string Late="The regular international service needs two days' notice.";
    public const string Busy="There is not enough free time today to arrange the crossing.";

    public static CoastTicket? Quote(WorldState world, Fixture match, PersonalTravel travel, DateOnly on)
    {
        if (match.Kind!=FootballFixtureKind.InternationalClubFriendly ||
            travel is not (PersonalTravel.AwayRail or PersonalTravel.AwayExpress) ||
            world.CoastOn(on,on) is not { } current ||
            world.CountryOf(match.AwayClubId)?.Id is not { } start || world.CountryOf(match)?.Id is not { } end ||
            !(start==current.Origin && end==current.Partner || start==current.Partner && end==current.Origin) ||
            match.Date.DayNumber<CoastAgreement.PermitDays) return null;
        if (current.Entry==VisitorRule.Closed || world.CoastOn(match.Date,on)?.Entry==VisitorRule.Closed)
            return null;
        var source=world.CoastPermitSource(on,match.Date);
        bool permit=source!=null;
        bool express=travel==PersonalTravel.AwayExpress;
        var rules=source ?? world.CoastOn(match.Date,on) ?? current;
        var lead=permit ? CoastAgreement.PermitDays : express ? 1 : 2;
        // Folding the supplement into the transport price keeps one debit and
        // allows the usual regional quote to round the fare only once.
        return new(rules.Record,permit,permit ? 2 : 1,
            (express?12m:10m)+(permit?6m:0m),match.Date.AddDays(-lead));
    }

    public decimal Total(WorldState world,Fixture game,PersonalTravel travel,DateOnly on)
    {
        var fare=travel==PersonalTravel.AwayExpress ? ExpressFare : RailFare;
        return world.EconomyAt(game.AwayClubId,on).Quote(fare+Supplement,true);
    }

    public HistoricalEvent Evidence(CharacterId person,PersonalTrip trip)
    {
        Guid[] links=[person.Value,trip.Id.Value,trip.FixtureId.Value,trip.BookedId.Value,trip.TransactionId,Bulletin.Value];
        var bytes=JsonSerializer.SerializeToUtf8Bytes(new {Receipt,links,trip.BookedOn,trip.Travel,trip.Hours,trip.Cost,Terms=this});
        var id=new EventId(new Guid(SHA256.HashData(bytes).AsSpan(0,16)));
        return new HistoricalEvent(id,trip.BookedOn,Receipt,
            FormattableString.Invariant($"Personal crossing · {BookingHours} h · deadline {Deadline:yyyy-MM-dd} · total {trip.Cost:0.00}"),
            links) { RestrictedTo=[] };
    }
}
