using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateNorthernFile(WorldState world,int version)
    {
        var papers=world.History.Where(h=>h.Type==NorhavenRegister.Evidence).ToArray();
        if(world.NorthernFile is not {} file)
        {
            if(version==NorhavenRegisterVersion || papers.Length!=0)
                throw new InvalidDataException("A northern association register is missing.");
            return;
        }
        if(version<NorhavenRegisterVersion || file!=NorhavenRegister.Opening || file.Filed>world.CurrentDate ||
            !world.Countries.TryGetValue(file.Country,out var nation) || nation.Name!="Norhaven" ||
            !world.Cities.TryGetValue(file.City,out var city) || city.CountryId!=file.Country || city.Name!="Northport" ||
            !world.Venues.TryGetValue(file.Venue,out var venue) || venue.CityId!=file.City ||
            world.Seasons.Where(s=>s.Id==file.First).ToArray() is not [var initial] ||
            initial.CompetitionId!=file.League || !initial.Participants.Contains(HarbourLease.Northport) ||
            initial.Participants.Count!=4 || initial.FixtureIds.Count!=12 ||
            initial.CompletedOn is {} end && (initial.CompletionHistoryId==null || end.Year!=file.Filed.Year || end>world.CurrentDate))
            throw new InvalidDataException("Invalid Northport city, ground, association, calendar or effective dates.");
        var expected=file.Papers(world,world.CurrentDate).OrderBy(h=>h.Date).ToArray();
        if(expected.Length!=papers.Length || expected.Where((p,i)=>
            papers[i] with {RelatedEntityIds=p.RelatedEntityIds}!=p ||
            !papers[i].RelatedEntityIds.SequenceEqual(p.RelatedEntityIds)).Any())
            throw new InvalidDataException("Missing, changed or out-of-period municipal or association paper.");
        if(world.Nations is {} cup && (!file.MayEnter(world,cup.Filed) ||
            world.History.FindIndex(e=>e.Id==cup.Record)<=world.History.FindIndex(e=>e.Id==NorhavenRegister.Id(PortNotice.Admitted))))
            throw new InvalidDataException("The national side entered before its competition clearance.");
    }
}
