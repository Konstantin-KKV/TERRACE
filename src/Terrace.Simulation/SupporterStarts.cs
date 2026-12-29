using Terrace.Core;

namespace Terrace.Simulation;

public sealed record OpeningWeek(string Residence, IReadOnlyList<int> AvailableHours, DateOnly Payday,
    decimal ExpectedPay, DateOnly? FirstHouseholdBill, IReadOnlyList<CharacterId> Known,
    ContributionForecast? Dues);

public sealed partial class CampaignSimulator
{
    // Only the outward, known side is visible. A live tie supersedes a
    // recruitment memory even if the live tie is no longer disclosed.
    private IEnumerable<(CharacterId From, CharacterId To)> StartingContacts(CharacterId? person = null)
    {
        bool Include(CharacterId from) => person == null || person == from;
        var live = _world.Relationships.Where(r => Include(r.From)).ToArray();
        var pairs = live.Select(r => (r.From,r.To)).ToHashSet();
        return live.Where(r => r.IsKnown).Select(r => (r.From,r.To))
            .Concat(_world.SupporterBackgrounds.SelectMany(b => b.Ties)
                .Where(r => Include(r.From) && r.IsKnown && !pairs.Contains((r.From,r.To)))
                .Select(r => (r.From,r.To)))
            .Where(r => r.From != r.To && _world.Characters.ContainsKey(r.To)).Distinct();
    }

    private static PersonalCareer OpeningPlan(CharacterId id, DateOnly start, EventId entry, CareerOpening opening) =>
        new(id, start, entry)
        {
            IsPersonalMode = true,
            StandingVersion = 1,
            Opening = opening == CareerOpening.Regular ? null : opening,
            Employment = PersonalCareer.OpeningJob(opening)
        };

    // No receipt, relationship, identifier or private profile is created.
    public OpeningWeek PreviewOpeningWeek(CharacterId id, CareerOpening opening)
    {
        var today = _world.CurrentDate;
        if (_world.Career != null || !Enum.IsDefined(opening) ||
            !_world.Characters.TryGetValue(id,out var person) || !CanStartCareer(person))
            throw new InvalidOperationException("Choose an eligible supporter and contract first.");
        var plan = OpeningPlan(id,today,default,opening);
        var payday = PersonalCareer.NextPayDay(today);
        var week = plan.PayWeek(payday,_world.EconomyAt(person.ClubAffinity,payday).HouseholdIncome);
        var available = Enumerable.Range(0,7).Select(day =>
            Math.Max(0,PersonalDayHours(plan,today.AddDays(day)))).ToArray();
        var contacts = StartingContacts(id).Select(r => r.To)
            .OrderBy(peer => _world.Characters[peer].Name,StringComparer.Ordinal)
            .ThenBy(peer => peer.Value).ToArray();
        return new(person.Locality ?? _world.Clubs[person.ClubAffinity].City, available, payday, week.Amount,
            _recurringPilotSeasons ? plan.EarliestHouseholdBill() : null, contacts, ForecastMemberDues(plan,PersonalCareer.SavingsFor(opening)));
    }

    public IReadOnlyList<SupporterStart> SupporterStarts(ClubId? club=null)
    {
        if(_world.Career!=null) return [];
        var groups=_world.Organizations.Values.Where(g=>!_world.IsDissolved(g.Id))
            .OrderBy(g=>g.Id.Value).SelectMany(g=>g.Members.Where(m=>WorldState.IsCurrentMember(m.Value))
                .Select(m=>(Person:m.Key,Group:g,Status:m.Value))).ToLookup(m=>m.Person);
        var knows=StartingContacts().ToLookup(r=>r.From,r=>r.To);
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
            int contacts=knows[id].Count();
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
