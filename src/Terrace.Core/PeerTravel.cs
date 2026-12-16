using System.Security.Cryptography;
using System.Text;

namespace Terrace.Core;

/// <summary>A private allocation within a single rank. The vehicle and admission quota stay unchanged.</summary>
public sealed record PeerTravel(CharacterId Rider, CharacterId Waiting, EventId Recent, EventId Earlier)
{
    public const string Evidence = "NpcAwayPeerTurn";

    public static EventId Identity(IEnumerable<Guid> links)
    {
        var proof = string.Join("/", links.Select(id => id.ToString("N")));
        return new(new Guid(SHA256.HashData(Encoding.UTF8.GetBytes("terrace/peer-travel/v1/" + proof)).AsSpan(0, 16)));
    }

    public HistoricalEvent Receipt(OrganizationId group, HistoricalEvent trip, string rider, string waiting)
    {
        Guid[] links = [group.Value, trip.Id.Value, Rider.Value, Waiting.Value, Recent.Value, Earlier.Value];
        return new HistoricalEvent(Identity(links), trip.Date, Evidence,
            $"After twice missing a seat, {rider} travelled this time. {waiting} made both earlier trips and stayed home today.", links)
            { RestrictedTo = [group], Provenance = DataProvenance.Simulated };
    }
}
