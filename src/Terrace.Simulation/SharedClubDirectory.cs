using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>Selector-safe facts about a group. No treasury, individual
/// statements, pending orders, hidden motives or draft motions.</summary>
public sealed record StandDirectoryEntry(OrganizationId Id,ClubId Club,GovernanceKind Governance,
    string? Principle,PolicyPosition? Rule,DateOnly? Founded,DateOnly? Separated,DateOnly? FirstVisit,
    int Home,int Away,int Displays,bool Closed);

public sealed partial class CampaignSimulator
{
    // One pass over public activity when the chooser opens. Do not rebuild
    // every group's minutes or inspect a member's diary on each HUD refresh.
    public IReadOnlyDictionary<OrganizationId,StandDirectoryEntry> SharedClubDirectory()
    {
        var peers=_world.Organizations.Values.GroupBy(o=>o.ClubId).Where(g=>g.Count()>1)
            .SelectMany(g=>g).ToDictionary(o=>o.Id);
        if (peers.Count==0) return new Dictionary<OrganizationId,StandDirectoryEntry>();
        var outings=_world.MatchdayPlans.Where(p=>peers.ContainsKey(p.OrganizationId) &&
            p.Outcome is {Attendance:>0}).ToLookup(p=>p.OrganizationId);
        var displays=_world.Choreographies.Where(c=>peers.ContainsKey(c.OrganizationId) &&
            c.Outcome is { Result:ChoreographyResult.Complete,OrganizerParticipants.Count:>0 })
            .ToLookup(c=>c.OrganizationId);
        var branches=_world.RegionalBranches.ToLookup(b=>b.BranchOrganizationId);
        StandDirectoryEntry Read(Organization org)
        {
            var results=outings[org.Id];
            var branch=branches[org.Id].FirstOrDefault();
            var charter=org.Principles.FirstOrDefault(s=>s is not (TerraceMandate.NeutralRule or TerraceMandate.OpenRule));
            PolicyPosition? policy=org.Principles.Contains(TerraceMandate.NeutralRule) ? PolicyPosition.For :
                org.Principles.Contains(TerraceMandate.OpenRule) ? PolicyPosition.Against : null;
            return new(org.Id,org.ClubId,org.Governance,charter,policy,
                branch?.FoundedOn ?? _world.PortRegistrations.FirstOrDefault(p=>p.Group==org.Id)?.Filed,
                branch?.Split?.On,results.Min(p=>(DateOnly?)p.Outcome!.ResolvedOn),
                results.Count(p=>p.Venue==MatchdayVenue.Home),results.Count(p=>p.Venue==MatchdayVenue.Away),
                displays[org.Id].Count(),_world.IsDissolved(org.Id));
        }
        return peers.Values.ToDictionary(g=>g.Id,Read);
    }
}
