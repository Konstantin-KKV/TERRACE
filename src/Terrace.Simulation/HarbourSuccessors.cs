using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public bool CanSponsorHarbour(OrganizationId sponsor, HarbourBid offer) =>
        _world.NorthportLease is { Ruling.Renewed:false } file && file.Visitor==sponsor &&
        IsPlayerControlled(sponsor) && HarbourBid.Bids().Contains(offer) && offer.Unclaimed(_world) &&
        _world.PortRegistrations.All(c=>c.Claim!=offer.Claim) && GetOrganization(sponsor).Cash>=offer.Fee &&
        _world.Venues.TryGetValue(file.Ground,out var ground) && _world.Cities.TryGetValue(ground.CityId,out var port) &&
        port.CountryId==PilotWorldGeography.Norhaven && _world.Countries.ContainsKey(port.CountryId);

    public PortRegistration SponsorHarbour(OrganizationId sponsor, HarbourBid offer)
    {
        if (!CanSponsorHarbour(sponsor,offer))
            throw new InvalidOperationException("Recheck the registration, the visiting group and its available funds.");
        var file=_world.NorthportLease!;
        var port=_world.Cities[_world.Venues[file.Ground].CityId];
        var payer=GetOrganization(sponsor);
        var day=_world.CurrentDate;
        var charter=new PortRegistration(offer.Claim,offer.Club,offer.Venue,offer.Group,port.CountryId,file.Club,
            file.Ruling!.Id,sponsor,day,_world.NextDeterministicGuid(),new(_world.NextDeterministicGuid()));
        var yard=offer.Claim==HarbourClaim.Dockers;
        Character Local(CharacterId id,string name,int age,CharacterSkill skill) =>
            new(id,name,day.AddYears(-age).AddDays(id==offer.First ? -57 : -170),offer.Club) {Skills=[skill],Provenance=DataProvenance.Simulated};
        var group=new Organization(offer.Group,offer.End,offer.Club,0m,offer.Rules)
        {
            LeaderId=offer.First,Seat=offer.Field,Principles=[offer.Principle],
            Members={[offer.First]=MembershipStatus.Organizer,[offer.Second]=MembershipStatus.RegularMember},
            Provenance=DataProvenance.Simulated
        };
        _world.Venues.Add(offer.Venue,new(offer.Venue,port.Id,offer.Field,DataProvenance.Simulated));
        _world.Clubs.Add(offer.Club,new(offer.Club,offer.ClubName,port.Name)
            {HomeVenueId=offer.Venue,Ground=offer.Field,Provenance=DataProvenance.Simulated});
        _world.Characters.Add(offer.First,Local(offer.First,offer.Convenor,yard ? 39 : 28,
            yard ? CharacterSkill.CommunityWork : CharacterSkill.CulturalWork));
        _world.Characters.Add(offer.Second,Local(offer.Second,offer.Steward,yard ? 24 : 47,
            yard ? CharacterSkill.Logistics : CharacterSkill.Mentorship));
        _world.Organizations.Add(group.Id,group);
        _world.Organizations[sponsor]=payer with {Cash=payer.Cash-offer.Fee};
        _world.Transactions.Add(charter.Fee(offer));
        _world.History.Add(charter.Entry(offer));
        _world.PortRegistrations.Add(charter);
        return charter;
    }
}
