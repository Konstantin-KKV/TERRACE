namespace Terrace.Core;

public enum WishStatus { Waiting, Acquired, Missed, Withdrawn, Disbanded }

/// <summary>Private collecting goal, never an order. Only an accession of this exact
/// fixture before the deadline can close it successfully.</summary>
public sealed record MuseumWish(OrganizationId Owner,Fixture Fixture,EventId Request,DateOnly Asked,
    WishStatus Status, MuseumTicket? Object = null)
{
    public const string Requested = "MuseumTicketWanted";
    public const string Withdrawn = "MuseumTicketWishWithdrawn";
    public const int Limit = 3;
    public const int CollectionDays = 14;
    public const int LeadDays = 42;
    public DateOnly Due => Fixture.Date.AddDays(CollectionDays);
    public static bool IsRecord(string type) => type is Requested or Withdrawn;
    public static bool Eligible(Organization group,Fixture game,DateOnly day) =>
        (game.HomeClubId == group.ClubId || game.AwayClubId == group.ClubId) &&
        game.Date.DayNumber - day.DayNumber is > -CollectionDays and <= LeadDays &&
        game.Date.DayNumber <= DateOnly.MaxValue.DayNumber - CollectionDays;

    public static string Text(Fixture fixture,bool opening) => opening
        ? FormattableString.Invariant($"The museum is seeking a used ticket for {fixture.Date:yyyy-MM-dd} until {fixture.Date.AddDays(CollectionDays):yyyy-MM-dd}. No order or payment.")
        : FormattableString.Invariant($"The museum withdrew its ticket request for {fixture.Date:yyyy-MM-dd}.");

    // Replaying the same private stream on load and in the museum preserves the order
    // of requests, withdrawals and gifts that happened on a single date.
    public static void Validate(WorldState world) => _ = Replay(world,null);

    public static IReadOnlyList<MuseumWish> Read(WorldState world,OrganizationId owner) =>
        world.SelectedOrganizationId == owner && world.Career?.IsPersonalMode != true && !world.IsDissolved(owner)
            ? Replay(world,owner) : [];

    private static IReadOnlyList<MuseumWish> Replay(WorldState world,OrganizationId? only)
    {
        if (!world.History.Any(h => IsRecord(h.Type))) return [];
        var fixtures = world.Fixtures.ToDictionary(f => f.Id);
        var objects = (world.Career?.TicketGifts ?? []).Where(g => only == null || g.Group == only)
            .ToDictionary(g => g.Accession,g => g.Exhibit());
        var filed = new Dictionary<(OrganizationId Owner,FixtureId Match),MuseumWish>();
        var active = new Dictionary<OrganizationId,List<FixtureId>>();
        var held = new HashSet<(OrganizationId Owner,FixtureId Match)>();
        var closed = new HashSet<OrganizationId>();
        var latest = new Dictionary<OrganizationId,DateOnly>();
        foreach (var h in world.History)
        {
            if (!IsRecord(h.Type) && h.Type is not (MuseumTicket.Received or
                OrganizationLifecycle.DissolvedHistoryType or OrganizationLifecycle.RevivedHistoryType)) continue;
            var ids = h.RelatedEntityIds.ToArray();
            var owner = new OrganizationId(ids.FirstOrDefault());
            if (only.HasValue && only != owner) continue;
            if (latest.GetValueOrDefault(owner) > h.Date || h.Date > world.CurrentDate)
                throw new InvalidDataException("A ticket wishlist contradicts the archive chronology.");
            latest[owner] = h.Date;
            if (!active.TryGetValue(owner,out var pending)) active.Add(owner,pending = []);
            void Close(FixtureId id,WishStatus status,MuseumTicket? item = null)
            {
                if (pending.Remove(id)) filed[(owner,id)] = filed[(owner,id)] with { Status = status, Object = item };
            }
            foreach (var id in pending.ToArray())
                if (filed[(owner,id)].Due < h.Date) Close(id,WishStatus.Missed);
            if (h.Type == OrganizationLifecycle.DissolvedHistoryType)
            {
                closed.Add(owner);
                foreach (var id in pending.ToArray()) Close(id,WishStatus.Disbanded);
                continue;
            }
            if (h.Type == OrganizationLifecycle.RevivedHistoryType) { closed.Remove(owner); continue; }
            if (h.Type == MuseumTicket.Received)
            {
                if (objects.TryGetValue(h.Id,out var ticket) && ticket.Owner == owner)
                {
                    held.Add((owner,ticket.Fixture));
                    Close(ticket.Fixture,WishStatus.Acquired,ticket);
                }
                continue;
            }
            bool opening = h.Type == Requested;
            if (ids.Length != (opening ? 2 : 3) || h.RestrictedTo is not { Count: 1 } ||
                !h.RestrictedTo.Contains(owner) || h.Id.Value == Guid.Empty || closed.Contains(owner) ||
                !world.Organizations.TryGetValue(owner,out var group) ||
                !fixtures.TryGetValue(new(ids[1]),out var match) ||
                opening && !Eligible(group,match,h.Date) || h.Description != Text(match,opening))
                throw new InvalidDataException("Unknown, inaccessible or inconsistent museum target.");
            var key = (owner,match.Id);
            if (opening)
            {
                if (pending.Count >= Limit || held.Contains(key) ||
                    !filed.TryAdd(key,new(owner,match,h.Id,h.Date,WishStatus.Waiting)))
                    throw new InvalidDataException("Invalid fixture, duplicate target or full museum wishlist.");
                pending.Add(match.Id);
            }
            else
            {
                if (!pending.Contains(match.Id) || filed[key].Request.Value != ids[2])
                    throw new InvalidDataException("A museum withdrawal lost its open request.");
                Close(match.Id,WishStatus.Withdrawn);
            }
        }
        return filed.Values.Select(w => w.Status == WishStatus.Waiting && world.CurrentDate > w.Due
            ? w with {Status = WishStatus.Missed} : w).ToArray();
    }
}
