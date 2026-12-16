using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public IReadOnlyList<MuseumWish> MuseumWishesOf(OrganizationId owner) =>
        IsPlayerControlled(owner) ? MuseumWish.Read(_world,owner) : [];

    public IReadOnlyList<Fixture> MuseumTargetsFor(OrganizationId owner)
    {
        if (!IsPlayerControlled(owner)) return [];
        var group = GetOrganization(owner);
        var records = MuseumWishesOf(owner);
        if (records.Count(w => w.Status == WishStatus.Waiting) >= MuseumWish.Limit) return [];
        var skip = records.Select(w => w.Fixture.Id).Concat(MuseumTicketsOf(owner).Select(t => t.Fixture)).ToHashSet();
        return _world.Fixtures.Where(f => MuseumWish.Eligible(group,f,_world.CurrentDate) && !skip.Contains(f.Id))
            .OrderBy(f => f.Date).ThenBy(f => f.Id.Value).ToArray();
    }

    public MuseumWish SeekMuseumTicket(OrganizationId owner,FixtureId target)
    {
        if (MuseumTargetsFor(owner).FirstOrDefault(f => f.Id == target) is not { } game)
            throw new InvalidOperationException("The selected ticket is unavailable for the museum wishlist.");
        var h = AddRestrictedHistory(MuseumWish.Requested,MuseumWish.Text(game,true),[owner],owner.Value,game.Id.Value);
        return new(owner,game,h.Id,h.Date,WishStatus.Waiting);
    }

    public void WithdrawMuseumWish(OrganizationId owner,EventId request)
    {
        if (MuseumWishesOf(owner).FirstOrDefault(w => w.Request == request) is not { Status: WishStatus.Waiting } wish)
            throw new InvalidOperationException("The selected museum request is no longer active.");
        AddRestrictedHistory(MuseumWish.Withdrawn,MuseumWish.Text(wish.Fixture,false),[owner],
            owner.Value,wish.Fixture.Id.Value,wish.Request.Value);
    }
}
