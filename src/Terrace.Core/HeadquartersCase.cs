namespace Terrace.Core;

/// <summary>One shelf for small objects in a fitted room. The original acquisition and
/// improvement remain the authority for the object and the physical case.</summary>
public sealed record HeadquartersCase(OrganizationId Owner, HeadquartersDecisionId Tenancy,
    EventId Fitting, Guid Item, EventId Acquisition, EventId Record, DateOnly Since)
{
    public const string Placed = "HeadquartersCasePlaced";
    public const string Removed = "HeadquartersCaseRemoved";
    public static bool IsRecord(string type) => type is Placed or Removed;
    public static string Description(bool placing) => placing
        ? "The group moved a collection object from storage to the headquarters case."
        : "The group returned its headquarters display to museum storage.";

    public Guid[] References(bool placing) => placing
        ? [Owner.Value,Tenancy.Value,Fitting.Value,Item,Acquisition.Value]
        : [Owner.Value,Tenancy.Value,Fitting.Value,Item,Acquisition.Value,Record.Value];
}

public sealed partial class WorldState
{
    // Banners have separate hanging, matchday and restoration rules. Only physical paper
    // and small community souvenirs qualify for the cabinet fitted during room improvement.
    public (EventId Source,DateOnly Acquired)? CabinetSource(OrganizationId owner, Guid item)
    {
        if (Collectibles.FirstOrDefault(c => c.OwnerId == owner && c.Id.Value == item) is { } souvenir)
            return (souvenir.HistoryId,souvenir.AcquiredOn);
        if (Career?.TicketGifts?.FirstOrDefault(g => g.Group == owner && g.Stub.Id == item) is { } gift)
            return (gift.Accession,gift.On);
        if (OldEnd is { Settlement: { } close } && OldEnd.OwnsPlate(owner,item))
            return (close.Record,close.On);
        return null;
    }
}
