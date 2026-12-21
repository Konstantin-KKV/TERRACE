using System.Security.Cryptography;
using System.Text.Json;

namespace Terrace.Core;

public enum ScarfResult { Worn, Missed, Returned, StayedAway }
public sealed record ScarfEnd(DateOnly Day, ScarfResult Result, EventId Source, EventId? Stamp, int After);

/// <summary>One sold serial accompanies its buyer. The order and its stock never change on reuse.</summary>
public sealed record ScarfTrip(Guid Run, Guid Item, EventId Sale, EventId Receipt, EventId Delivery,
    StandDesignId Design, int Revision, DateOnly Packed, DateOnly MatchDay, int Before, ScarfEnd? End = null)
{
    public const string Signup = "ScarfPacked", Settlement = "ScarfHome";
    public const int NewCondition = 100, DryWear = 10, RainWear = 15;

    // Trips are in booking order, which can differ from the dates of actual use.
    public static int Condition(PersonalCareer career, Guid item) =>
        career.Trips.Where(t => t.Scarf is { End.Result: ScarfResult.Worn } scarf && scarf.Item == item)
            .MaxBy(t => t.Scarf!.End!.Day)?.Scarf?.End?.After ?? NewCondition;

    public bool Matches(GoodsRun job, CharacterId person) =>
        job.PrivateUse && job.Id == Run && Run != Guid.Empty && job.Receipt == Receipt && Receipt.Value != Guid.Empty &&
        job.Proof.Kind == GoodsKind.Scarf && job.Proof.Design == Design && job.Proof.Revision == Revision &&
        job.Sale is { } sale && sale.Buyer == person && sale.Record == Sale && Sale.Value != Guid.Empty &&
        sale.Item == Item && Item != Guid.Empty && sale.On <= Packed && sale.Price == job.Rate.Unit &&
        job.Lots is [{ } lot, ..] && lot.Record == Delivery && Delivery.Value != Guid.Empty &&
        lot.On <= sale.On && lot.Items is [var first, ..] && first == Item;

    // Caller selects the buyer's own stamp. A group entry points to the plan outcome,
    // whereas independent entry points to the personal ticket outcome.
    public ScarfEnd Resolve(PersonalTrip ticket, PassportStamp? stamp, bool rain)
    {
        var source = ticket.OutcomeId ?? throw new InvalidOperationException("The ticket is still open.");
        bool worn = stamp != null && stamp.FixtureId == ticket.FixtureId && stamp.Date == MatchDay &&
            stamp.Venue == ticket.Venue && (ticket.Result switch
            {
                PersonalTripResult.Attended => stamp.PersonalTripId == ticket.Id && stamp.HistoryId == source,
                PersonalTripResult.AttendedWithGroup => stamp.PlanId != null && stamp.OrganizationId != null,
                _ => false
            });
        return worn
            ? new(MatchDay,ScarfResult.Worn,source,stamp!.HistoryId,Math.Max(0,Before-(rain ? RainWear : DryWear)))
            : new(MatchDay,ScarfResult.Missed,source,null,Before);
    }

    public HistoricalEvent Evidence(CharacterId person, PersonalTrip ticket, bool closed)
    {
        var final = closed ? End ?? throw new InvalidOperationException("The scarf is still packed.") : null;
        var kind = closed ? Settlement : Signup;
        Guid[] keys = [person.Value,ticket.Id.Value,ticket.FixtureId.Value,ticket.BookedId.Value,ticket.TransactionId,
            Run,Item,Sale.Value,Receipt.Value,Delivery.Value,Design.Value];
        if (final != null)
        {
            keys = [..keys,final.Source.Value];
            if (final.Stamp is { } stamp && stamp != final.Source) keys = [..keys,stamp.Value];
        }
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new { kind, keys, Revision, Packed, MatchDay, Before, final });
        var id = new EventId(new Guid(SHA256.HashData(bytes).AsSpan(0,16)));
        return new HistoricalEvent(id,final?.Day ?? Packed,kind,final?.Result.ToString() ?? "Scarf",keys)
            { RestrictedTo = [] };
    }
}
