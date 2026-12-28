using System.Security.Cryptography;
using System.Text.Json;

namespace Terrace.Core;

// A one-city administrative district for printed programmes only. The physical city,
// enclosing region, national registry and football union keep their original keys.
public sealed record PortDistrict(DateOnly Effective, CityId City, Guid Region, Guid Union,
    Guid Before, Guid After, EventId Predecessor, EventId? Display, EventId? Edition)
{
    public const string Evidence = "PortProgrammeDistrict";
    public DateOnly RecognitionDay() => Effective.AddDays(14);
    public bool Extended() => After != City.Value;

    public static bool Due(HarbourCharter file, DateOnly day)
    {
        var start=file.FootballDay();
        int elapsed=day.Year-start.Year;
        return elapsed>=5 && elapsed%5==0 && start.AddYears(elapsed)==day && day<=DateOnly.MaxValue.AddDays(-14);
    }

    // Only completed work before the review day counts. This runs before that day's
    // fixtures, and must give the same answer when replayed decades later.
    public static PortDistrict? Review(WorldState world, HarbourCharter file, DateOnly day)
    {
        if (!Due(file,day) || !file.SupporterSeat || file.On(world,day)!=HarbourStage.Retained)
            return null;
        if (world.RegionFor(file.City)?.Id!=file.Region ||
            !world.Venues.TryGetValue(file.Ground,out var site) || site.CityId!=file.City ||
            !world.Clubs.ContainsKey(file.Club) ||
            world.RegisterFor(file.Club)?.AssociationOn(file.Club,day)?.Id!=file.Union)
            throw new InvalidDataException("Invalid jurisdiction for the port register.");
        var prior=world.PortDistricts.LastOrDefault();
        var parent=prior?.Paper(file).Id ?? file.Paper(world,file.ReviewDay()).Id;
        var before=prior?.After ?? file.City.Value;
        var original=world.Choreographies.Single(c=>c.Outcome?.HistoryId==file.Show);
        var project=world.StandDesigns.Single(d=>d.Id==original.Design!.DesignId);
        var start=file.FootballDay().AddYears(day.Year-file.FootballDay().Year-5);
        var holders=original.Outcome!.OrganizerParticipants;
        var approved=world.MotifReviews.Where(m=>m.Owner==file.Owner && m.Ground==file.Ground &&
            m.Design==project.Id && m.Revision>original.Design!.Revision &&
            m.Motion is MotifMotion.Programme or MotifMotion.Charter && m.Verdict==MotifVerdict.Accepted &&
            project.Revisions.Any(r=>r.HistoryId==m.Artwork && TerraceMandate.Signed(MotifReview.Visible(r))))
            .ToLookup(m=>(m.Fixture,m.Revision));
        foreach (var order in world.Choreographies.Where(c=>c.OrganizationId==file.Owner &&
            c.Design?.DesignId==project.Id && c.Cancellation==null &&
            c.Outcome is {Result:ChoreographyResult.Complete, OrganizerParticipants.Count:>0} show &&
            show.ResolvedOn>=start && show.ResolvedOn<day)
            .OrderByDescending(c=>c.Outcome!.ResolvedOn).ThenBy(c=>c.Id.Value))
        {
            var vote=approved[(order.FixtureId,order.Design!.Revision)].LastOrDefault();
            if (vote==null || (prior?.Extended()!=true &&
                !order.Outcome!.OrganizerParticipants.Intersect(holders).Any())) continue;
            // Keep the existing district on renewal. Each new grant has a distinct
            // identity, even after an earlier district has been wound up.
            var district=prior?.Extended()==true ? before :
                new Guid(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
                    new { Scope=Evidence, Parent=parent, Date=day, file.City })).AsSpan(0,16));
            return new(day,file.City,file.Region,file.Union,before,district,parent,
                order.Outcome!.HistoryId,vote.Artwork);
        }
        return new(day,file.City,file.Region,file.Union,before,file.City.Value,parent,null,null);
    }

    public HistoricalEvent Paper(HarbourCharter file)
    {
        var id=new EventId(new Guid(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(this)).AsSpan(0,16)));
        Guid[] links=[file.Owner.Value,City.Value,file.Ground.Value,file.Club.Value,Region,Union,
            Before,After,Predecessor.Value,..Display is { } display && Edition is { } edition ?
                new[]{display.Value,edition.Value} : Array.Empty<Guid>()];
        return new(id,Effective,Evidence,"Fictional port programme district",links){RestrictedTo=[file.Owner]};
    }
}

public sealed partial class WorldState
{
    public List<PortDistrict> PortDistricts { get; } = [];

    public PortDistrict? DistrictOn(CityId city,DateOnly day,bool football=false) =>
        day>CurrentDate ? null : PortDistricts.LastOrDefault(r=>r.City==city &&
            (football ? r.RecognitionDay() : r.Effective)<=day);

    public bool DistrictEdition(EventId artwork,DateOnly day) =>
        Harbour is { } file && DistrictOn(file.City,day,true) is {Edition:{ } approved} ruling &&
        approved==artwork && RegisterFor(file.Club)?.AssociationOn(file.Club,day)?.Id==ruling.Union;
}
