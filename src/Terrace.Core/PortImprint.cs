namespace Terrace.Core;

public enum ProgrammeOffice { Regional, Municipal, District }

// A view of the place on a document's own date. No proposal, voter or
// organization-restricted evidence travels with a public match result.
public sealed record PortImprint(DateOnly Date,CityId City,Guid Region,Guid Office,
    ProgrammeOffice Administration,Guid Union,SymbolRecord Flag,SymbolRecord Pennant,SymbolRecord Seal);

public sealed partial class WorldState
{
    public PortImprint? PortOn(Fixture? match)
    {
        if (match==null || match.Date>CurrentDate || match.Result==null ||
            GroundIdOf(match) is not { } ground || !Venues.TryGetValue(ground,out var venue) ||
            venue.CityId!=HarbourCharter.Port) return null;
        return PortOn(match.HomeClubId,match.Date);
    }

    public PortImprint? PortOn(ClubId club,DateOnly date)
    {
        var city=HarbourCharter.Port;
        if (CircuitOrigin?.Key!=SymbolRegistry.Pilot || date>CurrentDate ||
            RegionFor(city) is not {} region || !Cities.TryGetValue(city,out var town) ||
            town.CountryId.Value!=region.Country || !Countries.ContainsKey(town.CountryId) ||
            !Clubs.TryGetValue(club,out var team) || team.HomeVenueId is not {} home ||
            !Venues.TryGetValue(home,out var stadium) || stadium.CityId!=city ||
            RegisterFor(club)?.AssociationOn(club,date) is not {} association ||
            SymbolRegistry.Official(town.CountryId,date) is not {} flag ||
            SymbolRegistry.Union(association.Id,date) is not {} seal ||
            SymbolRegistry.Plates.SingleOrDefault(p=>p.Country==town.CountryId && p.Kind==SymbolKind.Regional &&
                p.Subject==region.Id && p.Current(date) && p.Available(SymbolUse.Archive,date)) is not {} pennant)
            return null;
        var district=DistrictOn(city,date);
        var office=district?.Extended()==true ? ProgrammeOffice.District :
            Harbour?.On(this,date) is HarbourStage.Delegated or HarbourStage.Recognized or HarbourStage.Retained
                ? ProgrammeOffice.Municipal : ProgrammeOffice.Regional;
        return new(date,city,region.Id,office switch {
            ProgrammeOffice.District=>district!.After,
            ProgrammeOffice.Municipal=>city.Value,
            _=>region.Id
        },office,association.Id,flag,pennant,seal);
    }

    public void ValidatePortMap(HarbourCharter file,DateOnly effective)
    {
        // Called before publishing a grant or adding a deserialized successor.
        // Never patch a missing ground, club, or membership in a player's save.
        if (file.City!=HarbourCharter.Port || PortOn(file.Club,effective) is not {} imprint ||
            imprint.Region!=file.Region || imprint.Union!=file.Union ||
            Clubs[file.Club].HomeVenueId!=file.Ground ||
            RegionFor(file.City) is not {} parent || !parent.Cities.ContainsKey(file.City.Value))
            throw new InvalidDataException("Invalid jurisdiction for the port register.");
        var register=RegisterFor(file.Club)!;
        register.ValidateEnrollment(this);
        var games=Fixtures.Where(f=>f.HomeClubId==file.Club || f.AwayClubId==file.Club).ToDictionary(f=>f.Id);
        foreach (var season in Seasons.Where(s=>s.Participants.Contains(file.Club) || s.FixtureIds.Any(games.ContainsKey)))
        {
            var members=season.Participants.ToHashSet();
            if (!members.Contains(file.Club) || members.Count!=season.Participants.Count ||
                members.Any(id=>!Clubs.ContainsKey(id)) ||
                season.FixtureIds.Where(games.ContainsKey).Select(id=>games[id]).Any(g=>
                    !members.Contains(g.HomeClubId) || !members.Contains(g.AwayClubId) ||
                    GroundIdOf(g) is not {} place || !Venues.ContainsKey(place)))
                throw new InvalidDataException("Invalid competition link for the port register.");
        }
    }
}
