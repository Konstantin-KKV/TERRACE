using System.Security.Cryptography;
using System.Text.Json;

namespace Terrace.Core;

public sealed partial record OralLeaf
{
    // One copy, two possible uses. A translation can be brought to a public
    // reading, or the two speakers can teach the team on a Thursday instead.
    public const int DrillDays=8, DrillPoints=2;
    public bool PassingCard(WorldState world) => Group==EditorialRegister.Group(1401)
        && world.CircuitOrigin?.Key==LeagueCalendar.Carmel && Bilingual(world);

    public static bool Thursday(CityActivity activity,DateOnly date) =>
        activity==CityActivity.Training && date.DayOfWeek==DayOfWeek.Thursday;

    public static OralLeaf? PassingOffer(WorldState world,OrganizationId group,CityActivity activity,DateOnly day)
    {
        if(!Thursday(activity,day) || world.CircuitOrigin?.Key!=LeagueCalendar.Carmel) return null;
        return world.Career?.OralHistory?.FindLast(p=>p.Group==group && p.PassingCard(world) &&
            day>p.Day && day.DayNumber-p.Day.DayNumber<=DrillDays &&
            (p.Drill(world) is not { } used || used.On>=day) && p.FirstReading(world)==null);
    }

    public CityVisit? Drill(WorldState world) => PassingCard(world)
        ? world.Career?.CityVisits?.Find(v=>v.Group==Group && Thursday(v.Activity,v.On) &&
            v.On>Day && v.On.DayNumber-Day.DayNumber<=DrillDays) : null;

    private bool TrainedFor(CityVisit visit,DateOnly day,IReadOnlyList<CharacterId> players) =>
        day>visit.On && day.DayNumber-Day.DayNumber<=Days && Partner is { } other &&
        players.Contains(Host) && players.Contains(other) && players.Contains(Editor);

    public CommunityEvent? PassingCup(WorldState world)
    {
        if(Drill(world) is not { } practice) return null;
        return world.CommunityEvents.Where(e=>e.OrganizationId==Group && e.Kind==CommunityEventKind.Tournament &&
            e.Outcome is {Result:CommunityEventResult.Completed} o && TrainedFor(practice,e.EventDate,o.Participants))
            .MinBy(e=>e.EventDate);
    }

    private IEnumerable<HistoricalEvent> DrillReceipts(WorldState world,CityVisit practice)
    {
        Guid[] links=[Entry().Id.Value,practice.Receipt.Value,practice.Meeting.Value,practice.Payment,
            practice.Venue!.Value,Editor.Value,Host.Value,Partner!.Value.Value,..practice.Participants.Select(id=>id.Value)];
        yield return Proof(links,practice.On,new{links,practice.Rate,practice.Place,practice.City,practice.Host});
        if(PassingCup(world) is { } cup)
        {
            var result=cup.Outcome!;
            Guid[] match=[Entry().Id.Value,cup.Id.Value,result.HistoryId.Value,practice.Receipt.Value,
                Editor.Value,Host.Value,Partner.Value.Value];
            yield return Proof(match,cup.EventDate,new{match,result.Impact,result.TournamentPlace,result.Participants});
        }
        static HistoricalEvent Proof(Guid[] ids,DateOnly day,object details)
        {
            var bytes=JsonSerializer.SerializeToUtf8Bytes(new{day,details});
            var proof=new EventId(new Guid(SHA256.HashData(bytes).AsSpan(0,16)));
            return new HistoricalEvent(proof,day,UseEvidence,"PassingDrill",ids)
                {RestrictedTo=[],Provenance=DataProvenance.Simulated};
        }
    }
}
