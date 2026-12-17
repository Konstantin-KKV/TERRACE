using System.Security.Cryptography;
using System.Text;

namespace Terrace.Core;

/// <summary>Derived from the original paid fare. The receipt and credit use stable, distinct keys.</summary>
public sealed record PersonalRefund(PersonalTrip Ticket, DateOnly Day, bool OnRoad, bool Missed)
{
    public sealed record Change(EventId Notice,DateOnly Effective,decimal Price);
    public Change? Home { get; init; }
    public decimal Paid => Home?.Price ?? Ticket.Cost;
    public const string Evidence = "PrivateTicketReturned";
    public const string Label = "Ticket refund";
    public const string Category = "Personal: " + Label;
    public const int EarlyDays = 4;
    public static bool Closed(PersonalTrip ticket) => ticket.Result is PersonalTripResult.Cancelled or PersonalTripResult.MissedDeparture;
    public static int ReturnHours(PersonalTrip ticket) => Math.Max(1, ticket.Hours - 3);
    public decimal Amount(DateOnly departure)
    {
        if(Home!=null) return Home.Price;
        // After the outward leg, only the stadium portion is refundable. The traveller still needs
        // their lodging and transport home. A missed departure forfeits the outward ticket entirely.
        decimal rate = OnRoad ? .1m : Missed ? .25m : departure.DayNumber - Day.DayNumber >= EarlyDays ? .8m : .4m;
        return decimal.Round(Ticket.Cost * rate, 2, MidpointRounding.ToZero);
    }
    private Guid Key(string purpose)
    {
        var key = FormattableString.Invariant($"terrace/private-return/1/{purpose}/{Ticket.Id.Value:N}/{Ticket.TransactionId:N}/{Day.DayNumber}/{OnRoad}/{Missed}");
        if(Home!=null) key+=FormattableString.Invariant($"/gate/{Home.Notice.Value:N}/{Home.Effective.DayNumber}/{Home.Price:0.00}");
        return new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(key)).AsSpan(0, 16));
    }
    public Guid Credit => Key("credit");
    public EventId Receipt => new(Key("receipt"));
    public Guid[] References(CharacterId owner) =>
        Home is { } gate
        ? [Ticket.Id.Value,Ticket.FixtureId.Value,owner.Value,Ticket.TransactionId,Ticket.BookedId.Value,gate.Notice.Value,Credit]
        : [Ticket.Id.Value, Ticket.FixtureId.Value, owner.Value, Ticket.TransactionId, Ticket.BookedId.Value, Credit];
}
