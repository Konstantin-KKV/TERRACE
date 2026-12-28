using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void LoadUnions(List<AssociationUnion>? unions,WorldState world,int version)
    {
        bool Document(string type)=>type is AssociationUnion.Accepted or AssociationUnion.Refused;
        var count=world.History.Count(h=>Document(h.Type));
        if(unions==null && count==0 && version!=AssemblyUnionVersion &&
            !world.Transactions.Any(t=>t.Category==AssociationUnion.Category)) return;
        static InvalidDataException Bad()=>new("Invalid association merger, register or treasury trail.");
        if(version<AssemblyUnionVersion || unions is not {Count:>0} || count!=unions.Count) throw Bad();
        var index=IndexFor(world);
        var used=new HashSet<EventId>();
        var decisions=new HashSet<EventId>();
        var receipts=new HashSet<Guid>();
        var positions=world.History.Select((h,i)=>(h,i))
            .Where(x=>Document(x.h.Type) || x.h.Type is OrganizationLifecycle.DissolvedHistoryType or
                PersonalCareer.PublicArrival or "MembershipChanged" or "MemberRecruited")
            .Where(x=>index.History[x.h.Id].Count()==1).ToDictionary(x=>x.h.Id,x=>x.i);
        int last=-1;
        foreach(var entry in unions)
        {
            if(entry?.Terms is not {} t || t.From==t.Host || !used.Add(t.Closure) ||
                !world.Organizations.TryGetValue(t.From,out var source) ||
                !world.Organizations.TryGetValue(t.Host,out var host) || source.ClubId!=host.ClubId ||
                !world.Characters.ContainsKey(t.Chair) || t.Day>world.CurrentDate || t.Treasury<0 || t.Copies<0 ||
                !Enum.IsDefined(t.Rule) || t.Votes is not {Length:>0} || t.Votes.Length>world.Characters.Count ||
                t.Votes.Any(v=>v==null || v.Weight is <1 or >10000 || t.Rule!=GovernanceKind.SingleLeader && v.Weight!=1 ||
                    !world.Characters.ContainsKey(v.Person)) || t.Votes.DistinctBy(v=>v.Person).Count()!=t.Votes.Length ||
                t.Volunteers is not {Length:OrganizationLifecycle.RevivalCoreSize} ||
                t.Volunteers.Distinct().Count()!=t.Volunteers.Length || t.Volunteers.Any(c=>!world.Characters.ContainsKey(c) ||
                    world.Characters[c].Age(t.Day)<18 || t.Votes.Any(v=>v.Person==c)) ||
                !source.Members.ContainsKey(t.Volunteers[0]) || t.Leaving==null || t.Leaving.Distinct().Count()!=t.Leaving.Length ||
                t.Leaving.Any(c=>!source.Members.ContainsKey(c)) || entry.Entries==null || entry.Departures==null ||
                index.History[t.Closure] is not [{Type:OrganizationLifecycle.DissolvedHistoryType} closure] ||
                closure.RelatedEntityIds.FirstOrDefault()!=t.From.Value ||
                index.History[t.Intake] is not [{Type:PersonalCareer.PublicArrival} arrival] ||
                !arrival.RelatedEntityIds.Contains(source.ClubId.Value) || arrival.Date<=closure.Date || arrival.Date>t.Day)
                throw Bad();
            var threshold=t.Rule switch {
                GovernanceKind.Democratic=>t.Votes.Length/2+1,
                GovernanceKind.CollectiveCouncil=>(2*t.Votes.Length+2)/3,
                _=>(t.Votes.Sum(v=>(long)v.Weight)+1)/2
            };
            var paper=entry.Paper();
            if(t.Required!=threshold || !decisions.Add(paper.Id) || !positions.TryGetValue(paper.Id,out int pos) ||
                pos<=last || positions[t.Closure]>=positions[t.Intake] || positions[t.Intake]>=pos ||
                index.History[paper.Id] is not [{RestrictedTo.Count:2} original] ||
                original.Date!=paper.Date || original.Type!=paper.Type || original.Provenance!=DataProvenance.Simulated ||
                original.Description!=paper.Description || !original.RelatedEntityIds.SequenceEqual(paper.RelatedEntityIds) ||
                !original.RestrictedTo.SequenceEqual(paper.RestrictedTo!) ||
                entry.Departures.Length!=(t.Accepted()?t.Leaving.Length:0) ||
                entry.Entries.Length!=(t.Accepted()?t.Volunteers.Length:0)) throw Bad();
            last=pos;
            int previous=positions[t.Intake];
            void CheckMoves(EventId[] records,CharacterId[] people,bool exit)
            {
                for(int i=0;i<records.Length;i++)
                {
                    if(!positions.TryGetValue(records[i],out int at) || at<=previous || at>=pos ||
                        index.History[records[i]] is not [{ } change] || change.Date!=t.Day ||
                        change.Type!=(exit?"MembershipChanged":"MemberRecruited") ||
                        !change.RelatedEntityIds.SequenceEqual(new[]{people[i].Value,exit?t.From.Value:t.Host.Value}) ||
                        exit && RosterTransition.Read(change) is not
                            {From:MembershipStatus.InactiveMember,To:MembershipStatus.FormerMember}) throw Bad();
                    previous=at;
                }
            }
            CheckMoves(entry.Departures,t.Leaving,true);
            CheckMoves(entry.Entries,t.Volunteers,false);
            if(t.Accepted())
            {
                if(source.LeaderId!=null || source.Members.Values.Any(WorldState.IsCurrentMember) ||
                    source.Cash!=0 || t.Volunteers.Any(c=>!host.Members.ContainsKey(c)) ||
                    world.GoodsRuns.Where(r=>r.Owner==t.From).Sum(r=>r.Stock)!=t.Copies ||
                    world.LatestLifecycleRecord(t.From)?.Id!=paper.Id) throw Bad();
            }
            if(t.Accepted() && t.Treasury>0)
            {
                if(entry.Debit is not {} debit || entry.Credit is not {} credit || !receipts.Add(debit) || !receipts.Add(credit) ||
                    index.Transactions[debit] is not [{Category:AssociationUnion.Category} paid] ||
                    index.Transactions[credit] is not [{Category:AssociationUnion.Category} received] ||
                    paid.Date!=t.Day || received.Date!=t.Day || paid.Amount!=-t.Treasury || received.Amount!=t.Treasury ||
                    paid.Source!=t.From.Value.ToString() || received.Destination!=t.Host.Value.ToString()) throw Bad();
            }
            else if(entry.Debit!=null || entry.Credit!=null) throw Bad();
            world.Unions.Add(entry);
        }
        if(receipts.Count!=world.Transactions.Count(t=>t.Category==AssociationUnion.Category)) throw Bad();
    }
}
