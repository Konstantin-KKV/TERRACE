using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public static void OpenInterruptedSeason(WorldState world)
    {
        if (world.Interruption!=null || world.CoastAgreements is not [{Opening:CoastStart.Interrupted} opening] ||
            opening.Issued!=world.CurrentDate || world.Organizations.ContainsKey(HarbourLease.Assembly))
            throw new InvalidOperationException("The interrupted opening requires a fresh Two Coasts campaign.");
        PilotWorldGeography.InviteNorthport(world);
        var notice=new InterruptedSeason(world.CurrentDate,new(world.NextDeterministicGuid()),world.NextDeterministicGuid());
        var town=InterruptedSeason.Town;
        world.Cities.Add(town.Id,town);
        world.Venues.Add(InterruptedSeason.Yard.Id,InterruptedSeason.Yard);
        world.Venues.Add(InterruptedSeason.Park.Id,InterruptedSeason.Park);
        world.Clubs.Add(InterruptedSeason.TownClub.Id,InterruptedSeason.TownClub);
        var house=world.Organizations[HarbourLease.Assembly];
        var guest=world.Characters[PrintResidency.Guest];
        world.Characters[guest.Id]=guest with {Locality=town.Name};
        world.Organizations[house.Id]=house with
        {
            Cash=house.Cash-InterruptedSeason.Relocation,Locality=town.Name,Seat=InterruptedSeason.Room
        };
        world.Transactions.Add(notice.Payments().Single());
        world.History.Add(notice.Evidence().Single());
        world.Interruption=notice;
    }

    public bool CanShareYard(OrganizationId owner,InterruptedSeason shown) =>
        shown is { Share:null,Reissued:null } && _world.Interruption==shown && _world.CurrentDate<shown.Review() &&
        IsPlayerControlled(owner) && _world.Organizations.TryGetValue(owner,out var house) &&
        _world.CountryOf(house.ClubId)?.Id==PilotWorldGeography.DomesticCountry && house.Cash>=InterruptedSeason.Rent;

    public InterruptedSeason ShareYard(OrganizationId owner,InterruptedSeason shown)
    {
        if (!CanShareYard(owner,shown)) throw new InvalidOperationException("Recheck the first date and your group balance.");
        var house=_world.Organizations[owner];
        var receipt=shown with {Share=new(owner,_world.CurrentDate,_world.NextDeterministicGuid(),new(_world.NextDeterministicGuid()))};
        _world.Organizations[owner]=house with { Cash=house.Cash-InterruptedSeason.Rent };
        _world.Transactions.Add(receipt.Payments().Last());
        _world.History.Add(receipt.Evidence().Last());
        return _world.Interruption=receipt;
    }

    private void ReissueHarbourCup(DateOnly day)
    {
        if (_world.Interruption is not {Reissued:null} notice || day!=notice.Release()) return;
        var issued=notice with {Reissued=new EventId(_world.NextDeterministicGuid())};
        _world.Fixtures.AddRange(issued.Programme());
        _world.AddSeason(issued.Season());
        _world.History.Add(issued.Evidence().Last());
        _world.Interruption=issued;
    }
}
