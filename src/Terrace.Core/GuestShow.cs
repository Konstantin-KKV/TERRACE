using System.Security.Cryptography;
using System.Text.Json;

namespace Terrace.Core;

/// <summary>A quote for one local print. The host can share the credited original
/// only. Neither subsequent edits nor a copied project inherit that permission.</summary>
public sealed record GuestPrintOffer(OrganizationId Host, StandDesignId Design, CharacterId Designer,
    EventId Edition, EventId Opening, DateOnly BookedOn, DateOnly Date, decimal Cost, Guid Seal)
{
    // Called with the dated creation receipt both at booking and during replay.
    // Present-day membership and filing status are checked separately at booking.
    public static GuestPrintOffer? Review(WorldState world, PrintResidency stay, StandDesign drawing,
        HistoricalEvent created, DateOnly on, DateOnly date, decimal cost)
    {
        if (drawing.OwnerId != stay.Host || drawing.Provenance != DataProvenance.Simulated ||
            drawing.Id.Value == Guid.Empty || drawing.DesignerId is not { } designer ||
            designer == PrintResidency.Guest || !world.Characters.ContainsKey(designer) ||
            drawing.Revisions.Count == 0 || drawing.Revisions[0] is not { Number: 1 } original ||
            original.SavedOn != drawing.CreatedOn || original.SavedOn > on || on < stay.Arrival ||
            date.DayNumber - on.DayNumber is < 2 or > 30 || date >= stay.ReviewOn() && !stay.Settled ||
            created.Id != original.HistoryId || created.Id.Value == Guid.Empty || created.Date != drawing.CreatedOn ||
            created.Type != "StandDesignCreated" || created.Provenance != DataProvenance.Simulated ||
            created.RestrictedTo != null || created.RelatedEntityIds == null ||
            !created.RelatedEntityIds.SequenceEqual([drawing.Id.Value,stay.Host.Value,designer.Value]) ||
            !original.Layers.Any(l => !l.Hidden) ||
            original.Layers.Any(l => SymbolRegistry.Resolve(l.StencilId) is { } mark &&
                !SymbolRegistry.CanPrint(world,stay.Host,mark,date)) ||
            world.WorkshopProjects.Any(e => e.Project == drawing.Id.Value && !e.Goods && !e.Filing))
            return null;

        var contract = world.Career?.DesignCommissions?.FirstOrDefault(c => c.Closure?.Drawing == drawing.Id);
        if (contract != null && (contract.Closure?.Result != ArtResult.Accepted ||
            contract.Terms.Artist != designer || contract.Terms.Client != stay.Host)) return null;
        var offer = new GuestPrintOffer(stay.Host,drawing.Id,designer,original.HistoryId,stay.Opening,on,date,cost,default);
        // Bind the original layers, the dated crossing and any private release
        // without publishing an artist's contract, payment or working documents.
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new
        {
            offer, drawing.Name, original, stay.Crossing, stay.Accord, release = contract?.Closure?.Receipt, jointly = contract?.Terms.Contributor
        });
        return offer with { Seal = new Guid(SHA256.HashData(bytes).AsSpan(0,16)) };
    }
}

public sealed record GuestShowResult(bool Shown, EventId Record);

public sealed record GuestShow(GuestPrintOffer Offer, CommunityEventId Session,
    EventId Permission, GuestShowResult? Outcome = null)
{
    public const string Permit = "NorthportGuestPrintPermit";
    public const string Published = "NorthportGuestPrintShown";
    public const string Missed = "NorthportGuestPrintMissed";
    public const string PermissionText = "One local exhibition print of the original drawing, for this evening only.";
    public static readonly Guid Marker = ArtBrief.Seal("Northport/guest-print/1");
    public static bool Related(HistoricalEvent h) => h.Type is Permit or Published or Missed ||
        h.Type == "CommunityEventScheduled" && h.RelatedEntityIds?.Contains(Marker) == true;

    private Guid[] Origin(PrintResidency stay) =>
        [Offer.Host.Value, Offer.Design.Value, Offer.Edition.Value, Offer.Designer.Value,
         PrintResidency.Guest.Value, Offer.Opening.Value, stay.Crossing.Value, stay.Accord.Value, Session.Value];
    public Guid[] PermitLinks(PrintResidency stay, CommunityEvent night) =>
        [.. Origin(stay), night.SchedulingHistoryId.Value, night.TransactionId, Offer.Seal];

    public static bool Delivered(CommunityEventOutcome outcome) =>
        outcome.Result == CommunityEventResult.Completed && outcome.Participants.Contains(PrintResidency.Guest);
    public Guid[] ResultLinks(PrintResidency stay, CommunityEventOutcome outcome) =>
        [.. Origin(stay), outcome.HistoryId.Value,
         .. Delivered(outcome) && outcome.CollectibleId is { } programme ? new[]{ programme.Value } : Array.Empty<Guid>()];

    // The guest supplies the caption at the session. The illustrator is credited
    // for the original drawing, irrespective of attendance on exhibition night.
    public CharacterId? Contributor(WorldState world) => world.Career?.DesignCommissions?
        .FirstOrDefault(c=>c.Closure?.Drawing==Offer.Design)?.Terms.Contributor;

    public string Report(WorldState w, PrintResidency stay, CommunityEvent night)
    {
        if (!Delivered(night.Outcome!)) return "The visiting print was not shown. No exhibition credit was issued.";
        var title = w.StandDesigns.First(d => d.Id == Offer.Design).Name;
        var crossed = w.InternationalPrograms.First(p => p.Id == stay.Exchange).Outcome!.On;
        var caption = FormattableString.Invariant($"From Northport to {night.Locality} · the exchange of {crossed:yyyy-MM-dd}");
        var by = w.Characters[Offer.Designer].Name;
        if (Contributor(w) is { } joint) by += " & " + w.Characters[joint].Name;
        return $"{night.Venue} · {title} r1 by {by}. " +
            $"Caption by {w.Characters[PrintResidency.Guest].Name} · {caption}.";
    }
}

public sealed partial class WorldState
{
    public List<GuestShow> GuestShows { get; } = new();
}
