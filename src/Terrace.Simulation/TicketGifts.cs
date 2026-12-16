using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public IReadOnlyList<MuseumTicket> MuseumTicketsOf(OrganizationId owner)
    {
        GetOrganization(owner);
        return (_world.Career?.TicketGifts ?? []).Where(g => g.Group == owner).Select(g => g.Exhibit()).ToArray();
    }

    /// <summary>Only a joined local member may offer their own stub. The museum accepts it
    /// into storage. Exhibition decisions still belong to the organization.</summary>
    public IReadOnlyList<Organization> TicketMuseums(Guid item)
    {
        var career = ActiveCareer();
        var player = GetCharacter(career.CharacterId);
        if (career.IsRetired || player.Age(_world.CurrentDate) < 18 || PersonalFreeHours(_world.CurrentDate) < 1 ||
            career.TicketGifts?.Any(g => g.Stub.Id == item) == true ||
            career.Charity?.Auctions.Any(a => a.Stub.Id == item && (a.Result == null || a.Result.Buyer != null)) == true ||
            !career.TicketStubs(_world).Any(t => t.Id == item) ||
            _world.Collectibles.Any(c => c.Id.Value == item) || _world.Banners.Any(b => b.Id.Value == item)) return [];
        return CareerOrganizations().Where(group => !_world.IsDissolved(group.Id) &&
            LocalityOf(group) == LocalityOf(player) && group.Members.TryGetValue(player.Id,out var role) &&
            TicketGift.Joined(role)).ToArray();
    }

    public TicketGift DonateTicket(Guid item, OrganizationId recipient)
    {
        var career = ActiveCareer();
        if (TicketMuseums(item).FirstOrDefault(group => group.Id == recipient) is not { } target)
            throw new InvalidOperationException("The selected ticket cannot be donated to this museum.");
        var stub = career.TicketStubs(_world).Single(s => s.Id == item);
        var gift = new TicketGift(stub,recipient,target.Members[career.CharacterId],_world.CurrentDate,default,default);
        var piece = gift.Exhibit();
        var accession = AddRestrictedHistory(MuseumTicket.Received,piece.Receipt(),[recipient],piece.References());
        gift = gift with { Accession = accession.Id };
        var receipt = AddPersonalHistory(TicketGift.Given,gift.PrivateText(),gift.PrivateLinks());
        gift = gift with { Receipt = receipt.Id };
        (career.TicketGifts ??= []).Add(gift);
        return gift;
    }
}
