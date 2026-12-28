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

    public CupSlot? SaturdayOffer()
    {
        if (_world.Interruption is not {Saturday:null, Reissued:not null} notice ||
            !IsPlayerControlled(HarbourLease.Assembly) || _world.Career?.IsPersonalMode==true ||
            _world.Fixtures.FirstOrDefault(f=>f.Id==InterruptedSeason.Second) is not {Result:null} match ||
            match!=notice.Printed()[1] ||
            _world.MatchdayPlans.Where(p=>p.FixtureId==match.Id).ToArray() is not [{Cancellation:null,Outcome:null}] ||
            _world.Career?.Trips.Any(t=>t.FixtureId==match.Id)==true ||
            _world.Choreographies.Any(c=>c.FixtureId==match.Id)) return null;
        return CupSlot.Terms(_world,notice,_world.CurrentDate);
    }

    public void TakeSaturday(CupSlot offered)
    {
        if (offered==null || SaturdayOffer()!=offered)
            throw new InvalidOperationException("The clubs no longer hold this date for the assembly.");
        var amended=_world.Interruption! with {Saturday=offered};
        int index=_world.Fixtures.FindIndex(f=>f.Id==InterruptedSeason.Second);
        var replacement=amended.Programme()[1];
        var notice=offered.Announcement();
        var ticket=offered.Endorsement();
        _world.Fixtures[index]=replacement;
        _world.Interruption=amended;
        _world.History.Add(notice);
        _world.History.Add(ticket);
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
