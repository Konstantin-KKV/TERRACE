using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    // One summer correspondence round after the two linked leagues have played.
    // Leave space for an old connection and a first exchange. Only an actual
    // attendee can send a report. A vacant desk never consumes money or identifiers.
    private void CirculateLetters(DateOnly day)
    {
        if(!_autonomousCommunityEvents || _world.LinkedCircuit==null ||
            _world.TwinEditions.Any(i=>i.Booked==day && i.Origins!=null)) return;
        var witnesses=new Dictionary<(OrganizationId,CharacterId),MatchdayPlan>();
        foreach(var plan in _world.MatchdayPlans)
        {
            if(plan.Outcome is not {Attendance:>0} done || !TwinEdition.Recent(done.ResolvedOn,day)) continue;
            foreach(var person in done.Attendees)
            {
                var key=(plan.OrganizationId,person);
                if(!witnesses.TryGetValue(key,out var last) || last.Outcome!.ResolvedOn<done.ResolvedOn)
                    witnesses[key]=plan;
            }
        }
        var active=witnesses.Keys.Select(p=>p.Item1).ToHashSet();
        var pool=_world.Organizations.Values.Where(o=>active.Contains(o.Id) && CanSimulateMembershipFor(o) &&
            _world.RegisterFor(o.ClubId)!=null && _world.CountryOf(o.ClubId)!=null && MatchdayRoster(o).Count>=2 &&
            !_world.CommunityEvents.Any(e=>e.OrganizationId==o.Id && e.Kind==CommunityEventKind.Culture && e.Outcome==null))
            .OrderBy(o=>o.Id.Value).ToList();
        if(pool.Count<2)return;
        var chosen=new HashSet<OrganizationId>();
        var byGroup=pool.ToDictionary(o=>o.Id,o=>_world.TwinEditions.Count(i=>i.Home.Group==o.Id || i.Guest.Group==o.Id));
        var homeCountry=pool.ToDictionary(o=>o.Id,o=>_world.CountryOf(o.ClubId)!.Id);
        var shared=_world.TwinEditions.Where(i=>i.Result==ReadingResult.Exchanged)
            .SelectMany(i=>new[]{(i.Home.Group,i.Guest.Group),(i.Guest.Group,i.Home.Group)}).ToHashSet();
        // Treat each country symmetrically. Rank by lack of opportunities,
        // personal continuity and repertoire. Use IDs only to settle ties.
        var candidates=new List<(Organization A,Organization B,bool Repeat,int Count,int Score)>();
        for(int i=0;i<pool.Count;i++)
        for(int j=i+1;j<pool.Count;j++)
        {
            var a=pool[i]; var b=pool[j];
            if(homeCountry[a.Id]==homeCountry[b.Id]) continue;
            bool repeat=shared.Contains((a.Id,b.Id));
            var score=0;
            if(repeat)
            {
                var old=_world.EditionsOf(a.Id,b.Id).Last();
                if(day.DayNumber-old.On.DayNumber<180)continue;
                var first=old.Home.Group==a.Id ? old.Home.Editor : old.Guest.Editor;
                var second=old.Guest.Group==b.Id ? old.Guest.Editor : old.Home.Editor;
                if(a.Members.TryGetValue(first,out var left) && WorldState.IsCurrentMember(left) &&
                    b.Members.TryGetValue(second,out var right) && WorldState.IsCurrentMember(right)) score+=2;
                if(old.Result==ReadingResult.Exchanged)score++;
            }
            if(a.Principles.Intersect(b.Principles,StringComparer.Ordinal).Any())score++;
            candidates.Add((a,b,repeat,byGroup[a.Id]+byGroup[b.Id],score));
        }
        foreach(bool renew in new[]{true,false})
        {
            foreach(var pair in candidates.Where(p=>p.Repeat==renew)
                .OrderBy(p=>p.Count).ThenByDescending(p=>p.Score))
            {
                var a=pair.A; var b=pair.B;
                if(chosen.Contains(a.Id) || chosen.Contains(b.Id)) continue;
                if(ReadingPitch(a.Id,b.Id) is not {CanPay:true} offer ||
                    a.Cash-offer.HomeCost<ExchangeReserveThrough(a,offer.On) ||
                    !witnesses.TryGetValue((a.Id,offer.Home.Editor),out var local) ||
                    !witnesses.TryGetValue((b.Id,offer.Guest.Editor),out var visitor)) continue;
                var trust=_world.OrganizationRelationships.FirstOrDefault(e=>e.From==a.Id && e.To==b.Id)?.Trust ?? 0;
                if(trust < -20)continue;
                // On first contact each desk wants unanimity. Returning editors
                // who have already delivered together can carry a majority, but
                // never override either side's veto or a loss of trust.
                bool acquainted=pair.Repeat && _world.EditionsOf(a.Id,b.Id).Any(i=>
                    i.Result==ReadingResult.Exchanged &&
                    (i.Home.Editor==offer.Home.Editor && i.Guest.Editor==offer.Guest.Editor ||
                     i.Home.Editor==offer.Guest.Editor && i.Guest.Editor==offer.Home.Editor)) &&
                    _world.Relationships.Any(r=>r.From==offer.Home.Editor && r.To==offer.Guest.Editor && r.Trust>0) &&
                    _world.Relationships.Any(r=>r.From==offer.Guest.Editor && r.To==offer.Home.Editor && r.Trust>0);
                bool joint=offer.SharedAllowed && trust>=0 && (acquainted ||
                    offer.Home.SeparateOnly==0 && offer.Guest.SeparateOnly==0);
                CommitReadings(offer,joint ? PressCredit.Shared : PressCredit.Separate,
                    new(local.Outcome!.HistoryId,visitor.Outcome!.HistoryId));
                chosen.Add(a.Id); chosen.Add(b.Id);
                break;
            }
        }
    }
}
