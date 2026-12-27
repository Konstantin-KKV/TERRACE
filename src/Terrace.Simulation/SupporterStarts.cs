using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public IReadOnlyList<SupporterStart> SupporterStarts(ClubId? club=null)
    {
        if(_world.Career!=null) return [];
        var groups=_world.Organizations.Values.Where(g=>!_world.IsDissolved(g.Id))
            .OrderBy(g=>g.Id.Value).SelectMany(g=>g.Members.Where(m=>WorldState.IsCurrentMember(m.Value))
                .Select(m=>(Person:m.Key,Group:g,Status:m.Value))).ToLookup(m=>m.Person);
        var live=_world.Relationships.Select(r=>(r.From,r.To)).ToHashSet();
        var knows=_world.Relationships.Where(r=>r.IsKnown).Select(r=>(r.From,r.To))
            .Concat(_world.SupporterBackgrounds.SelectMany(b=>b.Ties)
                .Where(r=>r.IsKnown && !live.Contains((r.From,r.To))).Select(r=>(r.From,r.To)))
            .Where(r=>r.From!=r.To && _world.Characters.ContainsKey(r.To)).ToLookup(r=>r.From,r=>r.To);
        var service=_world.SupporterBackgrounds.Where(b=>b.Source==RecruitmentSource.CommunityActivity)
            .Select(b=>b.CharacterId).Concat(_world.CommunityEvents.Where(e=>e.Outcome?.Result==CommunityEventResult.Completed)
                .SelectMany(e=>e.Outcome!.Participants)).ToHashSet();
        var berezina=_world.CircuitOrigin?.Key==StandCompact.Circuit && _world.StandMinutes.Count>0;
        var overseas=berezina ? _world.OverseasRoom()?.BranchOrganizationId : null;
        var offers=new List<SupporterStart>();
        foreach(var person in CareerChoices())
        {
            if(club!=null && person.ClubAffinity!=club) continue;
            var id=person.Id;
            var active=groups[id].Where(g=>g.Group.ClubId==person.ClubAffinity).ToArray();
            int contacts=knows[id].Distinct().Count();
            void Offer(StartingRoute route,OrganizationId? owner=null,MembershipStatus? status=null)=>
                offers.Add(new(id,person.ClubAffinity,route,owner,status,contacts));
            if(!groups.Contains(id))
            {
                Offer(StartingRoute.Casual);
                if(person.Skills.Contains(CharacterSkill.CulturalWork)) Offer(StartingRoute.Artist);
            }
            if(service.Contains(id))
            {
                var job=active.FirstOrDefault();
                Offer(StartingRoute.Volunteer,job.Group?.Id,job.Group==null?null:job.Status);
            }
            if(person.SteppedBackOn<=_world.CurrentDate) continue;
            var organizer=active.FirstOrDefault(g=>g.Group.LeaderId==id || g.Status==MembershipStatus.Organizer);
            if(organizer.Group!=null) Offer(StartingRoute.Organizer,organizer.Group.Id,organizer.Status);
            var member=active.FirstOrDefault(g=>g.Group.LeaderId!=id && g.Status is MembershipStatus.NewMember
                or MembershipStatus.RegularMember or MembershipStatus.ActiveMember);
            if(member.Group!=null) Offer(StartingRoute.Active,member.Group.Id,member.Status);
            if(!berezina) continue;
            // Keep at most one start of a given kind per person, including after transfers.
            var local=active.FirstOrDefault(g=>_world.Compact(g.Group.Id)!=null &&
                g.Status is MembershipStatus.NewMember or MembershipStatus.RegularMember
                    or MembershipStatus.ActiveMember or MembershipStatus.Organizer or MembershipStatus.Veteran);
            if(local.Group!=null)
            {
                var group=local.Group.Id;
                var position=_world.Compact(group)!.Result;
                if(position==StandPosition.Dormant) Offer(StartingRoute.DormantMember,group,local.Status);
                if(person.Age(_world.CurrentDate)<=25 && person.Skills.Contains(CharacterSkill.CulturalWork))
                    Offer(StartingRoute.YoungCreator,group,local.Status);
                if((local.Group.LeaderId==id || local.Status==MembershipStatus.Organizer) &&
                   position is StandPosition.Boycotting or StandPosition.Divided or StandPosition.Recovering or StandPosition.Dormant)
                    Offer(StartingRoute.RevivalOrganizer,group,local.Status);
            }
            if(id==ArchiveLetter.Curator && overseas is {} branch && active.Any(g=>g.Group.Id==branch &&
                VotingMembers(g.Group).Contains(id)))
                Offer(StartingRoute.OverseasArchivist,branch,_world.Organizations[branch].Members[id]);
        }
        return offers;
    }

    public void BeginFromRoute(SupporterStart offer,CareerOpening opening,CareerApplication application)
    {
        if(offer==null || !SupporterStarts(offer.Club).Contains(offer))
            throw new InvalidOperationException("Recheck this supporter's club and current role.");
        BeginWithProfile(offer.Person,opening,application);
        var c=ActiveCareer();
        c.StartAs=offer;
        _world.History.Add(offer.Entry(c));
    }
}
