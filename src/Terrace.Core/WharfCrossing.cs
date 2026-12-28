using System.Security.Cryptography;
using System.Text.Json;

namespace Terrace.Core;

/// <summary>Local transport is independent of admission. A transferred season
/// ticket covers the gate. The optional bus fare is spent when booked.</summary>
public sealed record WharfCrossing(EventId Notice,Guid? Payment)
{
    public const string Service="Wharf Park shuttle",Issued="WharfParkRoute";
    public const decimal Fare=4m;
    public const int Walk=4,Bus=3;
    public int Hours()=>Payment.HasValue ? Bus : Walk;

    public static bool Applies(WorldState world,Fixture game)=>world.OldEnd is {} site &&
        GroundTransfer.Home(game) && game.Date>site.LastMatch && world.GroundIdOf(game)==GroundTransfer.Wharf.Id;

    public HistoricalEvent Evidence(CharacterId person,PersonalTrip trip)
    {
        Guid[] links=[person.Value,trip.Id.Value,trip.FixtureId.Value,trip.BookedId.Value,Notice.Value,
            GroundTransfer.Wharf.Id.Value,.. Payment.HasValue ? new[]{Payment.Value} : Array.Empty<Guid>()];
        var bytes=JsonSerializer.SerializeToUtf8Bytes(new {Issued,links,trip.BookedOn,trip.Hours});
        var id=new EventId(new Guid(SHA256.HashData(bytes).AsSpan(0,16)));
        return new HistoricalEvent(id,trip.BookedOn,Issued,Payment.HasValue ? Service : "Wharf Park walk",links)
            { RestrictedTo=[] };
    }

    // Only the two actual witnesses can rediscover their route together.
    public bool OldNeighbours(WorldState world,CharacterId person,CharacterId peer)
    {
        if (Payment.HasValue || world.OldEnd is not {FarewellRecord:not null} move || move.Notice!=Notice) return false;
        var party=move.ReturningParty(world);
        return party.Contains(person) && party.Contains(peer) && person!=peer;
    }
}
