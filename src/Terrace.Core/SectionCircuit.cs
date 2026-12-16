namespace Terrace.Core;

/// <summary>Two public performances of one original revision in different halls.
/// The citation belongs to this group and year. It does not award the whole society
/// or everyone who later joins the organization.</summary>
public sealed record SectionCircuit(SectionPrint First,SectionPrint Second)
{
    public static IEnumerable<SectionCircuit> Earned(IEnumerable<SectionPrint> prints)
    {
        foreach (var group in prints.Where(p=>p.Result==SectionDisplay.Shown)
            .GroupBy(p=>(p.Owner,p.Day.Year,p.Design,p.Revision,p.Artwork)))
        {
            var first=group.MinBy(p=>p.Day)!;
            var second=group.Where(p=>p.Game!=first.Game && p.Day>first.Day).MinBy(p=>p.Day);
            if (second!=null) yield return new(first,second);
        }
    }

    // One season of confidence in the crew, only for a return to a hall the
    // named volunteer has actually worked. A later drawing is a fresh proposal.
    public static SectionCircuit? ReturnVisit(WorldState world,OrganizationId owner,EventId artwork,
        CharacterId member,SectionGame game,DateOnly date) =>
        Earned(world.SectionPrints.Where(p=>p.Owner==owner && p.Artwork==artwork && p.Day<=world.CurrentDate))
        .Where(pair=>date>pair.Second.Day && date.DayNumber-pair.Second.Day.DayNumber<=365 &&
            (pair.First.Volunteer==member && pair.First.Game==game || pair.Second.Volunteer==member && pair.Second.Game==game))
        .MaxBy(pair=>pair.Second.Day);
}
