using System.Security.Cryptography;
using System.Text.Json;

namespace Terrace.Core;

public sealed record BenchMeeting(HistoricalEvent Receipt,CharacterId Iara,CharacterId Gil,bool Met);

public sealed partial record OralLeaf
{
    public const string BenchFee="Two scarves invitation";
    public const int BenchTrust=3;

    // These are the two volunteers who proposed the meeting in their own
    // words. The player cannot consent on behalf of a career character.
    public static bool BenchPair(WorldState world,OrganizationId group,CharacterId first,CharacterId second)
    {
        if(world.CircuitOrigin?.Key!=LeagueCalendar.Varzea) return false;
        int slot=group==EditorialRegister.Group(1502) ? 1502 : group==EditorialRegister.Group(1503) ? 1503 : 0;
        if(slot==0) return false;
        int opposite=slot==1502 ? 1503 : 1502;
        return NeighbourhoodVoices.VolunteeredAt(world,EditorialRegister.Group(opposite),EditorialRegister.Author(opposite,0)) &&
            (first==EditorialRegister.Author(slot,0) && second==EditorialRegister.Author(slot,1) ||
             first==EditorialRegister.Author(slot,1) && second==EditorialRegister.Author(slot,0));
    }

    // One bench in the concourse before the match. Each supporter has to enter
    // on their own group's paid allocation. No third ticket or public portrait.
    public BenchMeeting? BenchReport(WorldState world)
    {
        if(Edition!=OralEdition.BenchInvitation || Derby is not { } target ||
            world.Fixtures.FirstOrDefault(f=>f.Id==target) is not { Result:not null } game) return null;
        var iara=EditorialRegister.Author(1502,0);
        var gil=EditorialRegister.Author(1503,0);
        List<Guid> ids=[Entry().Id.Value,target.Value];
        bool Arrived(int slot,CharacterId who)
        {
            var owner=EditorialRegister.Group(slot);
            var plan=world.MatchdayPlans.FirstOrDefault(p=>p.FixtureId==target && p.OrganizationId==owner);
            if(plan==null) return false;
            ids.Add(plan.Id.Value);
            if(plan.Cancellation is { } cancelled)
            {
                ids.Add(cancelled.HistoryId.Value);
                return false;
            }
            if(plan.Outcome is not { } result) return false;
            ids.Add(result.HistoryId.Value);
            if(!result.Attendees.Contains(who)) return false;
            ids.Add(who.Value);
            return true;
        }
        var a=Arrived(1502,iara);
        var b=Arrived(1503,gil);
        var bytes=JsonSerializer.SerializeToUtf8Bytes(new{ids,game.Date,a,b});
        var receipt=new HistoricalEvent(new EventId(new Guid(SHA256.HashData(bytes).AsSpan(0,16))),
            game.Date,UseEvidence,Edition.ToString(),ids){RestrictedTo=[],Provenance=DataProvenance.Simulated};
        return new(receipt,iara,gil,a && b);
    }
}
