using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    // Alternative to reviving the same ID. The assembly can propose one
    // consolidation per dissolution. No person on a private career is signed up.
    public IReadOnlyList<AssemblyTerms> UnionOffers(OrganizationId id)
    {
        if(id!=_world.SelectedOrganizationId || _world.Career?.IsPersonalMode==true ||
            !_world.IsDissolved(id) || _world.MergedInto(id)!=null) return [];
        var source=GetOrganization(id);
        if(source.Cash<0 || HasOutstandingGroupBusiness(source) ||
            RevivalAssembly(source) is not {} meeting ||
            _world.Unions.Any(u=>u.Terms.Closure==meeting.Dissolution)) return [];
        var exits=source.Members.Where(kv=>WorldState.IsCurrentMember(kv.Value))
            .OrderBy(kv=>kv.Key.Value).ToArray();
        if(exits.Any(kv=>kv.Value!=MembershipStatus.InactiveMember || kv.Key==_world.Career?.CharacterId))
            return [];
        var core=meeting.Members.ToArray();
        var offers=new List<AssemblyTerms>();
        var copies=_world.GoodsRuns.Where(r=>r.Owner==id).Sum(r=>r.Stock);
        foreach(var host in _world.Organizations.Values.Where(o=>o.ClubId==source.ClubId && o.Id!=id).OrderBy(o=>o.Id.Value))
        {
            if(host.LeaderId is not {} chair || _world.LifecycleStageOf(host.Id)!=OrganizationLifecycleStage.Operating ||
                _world.RegionalBranches.Any(b=>b.BranchOrganizationId==host.Id && b.IsAffiliated) ||
                _world.LeadershipDecisions.Any(q=>q.OrganizationId==host.Id && q.IsOpen) ||
                core.Any(host.Members.ContainsKey)) continue;
            var (panel,required)=ConsentRule(Politics(host));
            if(panel.Count==0 || required<1) continue;
            int members=VotingMembers(host).Count;
            bool Signs(CharacterId voter)
            {
                if(voter==_world.Career?.CharacterId ||
                    core.Any(c=>TieOf(voter,c) is {Known:true,Trust:<0})) return false;
                // When the newcomers would outnumber the existing electorate,
                // or arrive without reserves, a known sponsor must vouch for them.
                return members>=core.Length && source.Cash>0 ||
                    core.Any(c=>TieOf(voter,c) is {Known:true,Trust:>=OrganizationLifecycle.RevivalTieTrust});
            }
            var roll=panel.Select(seat=>new GuestVote(seat.Id,seat.Weight,Signs(seat.Id))).ToArray();
            offers.Add(new(id,host.Id,_world.CurrentDate,meeting.Dissolution,meeting.Occasion,core,
                exits.Select(e=>e.Key).ToArray(),chair,host.Governance,roll,required,source.Cash,copies));
        }
        return offers;
    }

    public AssociationUnion SubmitUnion(AssemblyTerms draft)
    {
        if(draft==null || UnionOffers(draft.From).FirstOrDefault(t=>t.Host==draft.Host) is not {} terms ||
            !terms.Matches(draft))
            throw new InvalidOperationException("The assembly, signatories or treasury changed.");
        var source=GetOrganization(terms.From);
        var host=GetOrganization(terms.Host);
        Guid? debit=null, credit=null;
        List<EventId> exits=[], entries=[];
        if(terms.Accepted())
        {
            foreach(var who in terms.Leaving)
            {
                source.Members[who]=MembershipStatus.FormerMember;
                var text=new RosterTransition(MembershipStatus.InactiveMember,MembershipStatus.FormerMember)
                    .Describe(GetCharacter(who).Name,source.Name);
                exits.Add(RecordOrganizationEvent(source,"MembershipChanged",text,[who.Value,source.Id.Value],[who]).Id);
            }
            foreach(var who in terms.Volunteers)
            {
                RecruitMember(host.Id,who);
                entries.Add(_world.History[^1].Id);
            }
            if(terms.Treasury>0)
            {
                Transfer(source,host,terms.Treasury,AssociationUnion.Category);
                debit=_world.Transactions[^2].Id;
                credit=_world.Transactions[^1].Id;
            }
        }
        var result=new AssociationUnion(terms,debit,credit,exits.ToArray(),entries.ToArray());
        var paper=result.Paper();
        _world.History.Add(paper);
        _world.Unions.Add(result);
        if(terms.Accepted())
            AddMemories(terms.Volunteers,paper,$"Joined {host.Name} at the assembly of {source.Name}.",4,true);
        return result;
    }
}
