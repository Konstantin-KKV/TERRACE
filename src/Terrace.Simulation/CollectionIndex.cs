using Terrace.Core;

namespace Terrace.Simulation;

// A page links to an existing object, never to a second instance of it.
// Fanzines count editions. A print run contributes one entry per delivered serial.
public enum CollectionType
{
    Ticket, Shirt, Photograph, Fanzine, Banner, Flag, Programme, Badge,
    Keepsake, Patch, Scarf, Postcard, Jacket, Poster, PrintedShirt, Sticker, PinBadge
}

public sealed record CollectionEntry(CollectionType Kind, Guid Serial, DateOnly Acquired,
    Guid? Run=null, string? Title=null, ShirtClaim? Claim=null, Guid? Ticket=null, FixtureId? Game=null);

public sealed partial class CampaignSimulator
{
    private static CollectionType PrintedKind(GoodsKind kind) => kind switch
    {
        GoodsKind.Card=>CollectionType.Postcard, GoodsKind.Patch=>CollectionType.Patch,
        GoodsKind.Scarf=>CollectionType.Scarf, GoodsKind.Cover=>CollectionType.Jacket,
        GoodsKind.Poster=>CollectionType.Poster,
        GoodsKind.Shirt=>CollectionType.PrintedShirt, GoodsKind.Sticker=>CollectionType.Sticker,
        GoodsKind.PinBadge=>CollectionType.PinBadge,
        _=>throw new ArgumentOutOfRangeException(nameof(kind))
    };

    private static CollectionEntry[] Latest(IEnumerable<CollectionEntry> items) =>
        items.OrderByDescending(row=>row.Acquired).ThenBy(row=>row.Kind).ThenBy(row=>row.Serial).ToArray();

    public IReadOnlyList<CollectionEntry> PrivateCollection()
    {
        var career=ActiveCareer();
        var player=career.CharacterId;
        var entries=PersonalTickets().Where(t=>t.Owner==player)
            .Select(t=>new CollectionEntry(CollectionType.Ticket,t.Stub.Id,t.Stub.Acquired,Game:t.Stub.Fixture)).ToList();
        var sold=(career.ShirtTransfers??[]).Select(t=>t.Serial).ToHashSet();
        foreach (var slip in career.ShirtSlips??[])
            if (slip.Customer==player && slip.Action==ShirtAction.Purchase && !sold.Contains(slip.Piece.Serial))
                entries.Add(new(CollectionType.Shirt,slip.Piece.Serial,slip.On,Claim:slip.Piece.Claim,
                    Ticket:slip.Ticket,Game:slip.Piece.Fixture));
        foreach (var move in ProgrammeMove.Holdings(career.Programmes ?? []).Values)
            entries.Add(new(CollectionType.Programme,move.Item.Serial,move.On,Game:move.Item.Fixture));
        foreach (var negative in career.Press?.Film??[])
            if (negative.Owner==player)
                entries.Add(new(CollectionType.Photograph,negative.Id.Value,negative.Developed,
                    Title:negative.Print.Ground,Game:negative.Fixture));
        foreach (var run in _world.GoodsRuns)
            if (run.Transfer() is { } sale && sale.Holder==player)
                entries.Add(new(PrintedKind(run.Proof.Kind),sale.Item,sale.On,run.Id,run.Proof.Caption));
        return Latest(entries);
    }

    public IReadOnlyList<CollectionEntry> GroupCollection(OrganizationId owner)
    {
        if (!IsPlayerControlled(owner)) return [];
        var entries=MuseumTicketsOf(owner).Select(t=>new CollectionEntry(CollectionType.Ticket,t.Id,t.Acquired,Game:t.Fixture)).ToList();
        var sources=CommunityEventsOf(owner).ToDictionary(e=>e.Id);
        foreach (var item in CollectiblesOf(owner))
        {
            var kind=sources.GetValueOrDefault(item.SourceEventId)?.Kind switch
            {
                CommunityEventKind.Culture=>CollectionType.Programme,
                CommunityEventKind.Tournament=>CollectionType.Badge,
                _=>CollectionType.Keepsake
            };
            entries.Add(new(kind,item.Id.Value,item.AcquiredOn));
        }
        foreach (var cloth in BannersOf(owner).Where(b=>b.OwnerId==owner))
            entries.Add(new(cloth.FlagSize ? CollectionType.Flag : CollectionType.Banner,
                cloth.Id.Value,cloth.CreatedOn,Title:cloth.Name));
        if (_world.OldEnd is { } end && end.OwnsPlate(owner,end.Plate()))
            entries.Add(new(CollectionType.Keepsake,end.Plate(),end.ClosedOn()));
        foreach (var issue in FanzineIssuesOf(owner))
            entries.Add(new(CollectionType.Fanzine,issue.Id.Value,issue.PublishedOn,Title:issue.Title));
        foreach (var run in _world.GoodsRuns.Where(r=>r.Owner==owner))
        {
            var unsold=run.OwnedCopies().ToHashSet();
            foreach (var lot in run.Lots)
                foreach (var serial in lot.Items)
                    if (unsold.Contains(serial))
                        entries.Add(new(PrintedKind(run.Proof.Kind),serial,lot.On,run.Id,run.Proof.Caption));
        }
        return Latest(entries);
    }
}
