using Terrace.Core;

namespace Terrace.Simulation;

public sealed record CityBulletin(DateOnly AsOf,CityOuting Outing,CharacterId[]? Present,CharacterId? Contact,OrganizationId? Group);

public sealed partial class CampaignSimulator
{
    // Social plans are independent of the holder's attendance, paid meetings and organization.
    // One resident initiates each local outing after two shared matches. First call goes to
    // someone who sat out the previous one. No evidence is written just for viewing the city.
    private void AdvanceCityOutings(DateOnly day)
    {
        if(day.Day is not (1 or 8)) return;
        if(day.Day==8)
        {
            SettleRelief(day);
            foreach(var entry in EvidenceOf(CityOuting.Notice).Where(h=>day.DayNumber-h.Date.DayNumber==7).ToArray())
            {
                var outing=CityOuting.Read(entry);
                var city=_world.PassportStamps.First(s=>s.FixtureId==outing.Latest && s.CharacterId==outing.Crew[0]).City;
                var present=outing.Crew.Where(id=>OutingFree(id,city,day) &&
                    InterestSession.Interested(GetCharacter(id),outing.Interest)).ToArray();
                var actual=new List<CharacterId>();
                var shifts=new List<HistoricalEvent>();
                foreach(var id in present)
                {
                    if(!actual.All(other=>CompatibleNeighbours(id,other))) continue;
                    var person=GetCharacter(id);
                    var lastShift=EvidenceOf(ResidentShift.Type).LastOrDefault(h=>
                        day.DayNumber-h.Date.DayNumber is >0 and <=ResidentShift.PlanningMemory && ResidentShift.Covers(h,id,h.Date));
                    var work=ResidentShift.Choose(outing,person,_world.EconomyAt(person.ClubAffinity,day),
                        _world.PassportStamps.Where(s=>s.CharacterId==id),lastShift,ReliefReserve(id,day));
                    if(work!=null) shifts.Add(work);
                    else actual.Add(id);
                }
                _world.History.AddRange(shifts);
                _world.History.Add(outing.Result(actual.ToArray(),shifts));
                foreach(var shift in shifts) OfferRelief(shift);
                if(actual.Count<2) continue;
                foreach(var person in actual) IntroduceBackgroundTies(person);
                foreach(var person in actual)
                foreach(var other in actual.Where(id=>id!=person))
                {
                    var i=_world.Relationships.FindIndex(r=>r.From==person && r.To==other);
                    if(i<0) _world.Relationships.Add(new(person,other,0,2,true));
                    else
                    {
                        var tie=_world.Relationships[i];
                        // Repetition can keep people acquainted. It cannot manufacture
                        // a recommendation or indefinitely increase personal standing.
                        _world.Relationships[i]=tie.WithDelta(0,Math.Clamp(12-tie.Affinity,0,2));
                    }
                }
            }
            return;
        }
        if(!_autonomousCommunityEvents || DateOnly.MaxValue.DayNumber-day.DayNumber<7) return;
        var due=day.AddDays(7);
        var recent=_world.PassportStamps.Where(s=>day.DayNumber-s.Date.DayNumber is >0 and <=CityOuting.Lookback &&
            s.CharacterId!=_world.Career?.CharacterId && s.City==LocalityOf(GetCharacter(s.CharacterId))).ToList();
        if(recent.Count<4) return;
        // Keep last season's actual partners through the winter break. A cancelled
        // appointment never counts as a friendship or an activity people just tried.
        var past=EvidenceOf(CityOuting.Notice).Where(h=>day.DayNumber-h.Date.DayNumber is >0 and <=CityOuting.Lookback).Select(CityOuting.Read).ToList();
        var met=EvidenceOf(CityOuting.Held).Where(h=>day.DayNumber-h.Date.DayNumber is >0 and <=400)
            .Select(h=>(h.Date,h.Description,People:h.RelatedEntityIds.Skip(1).Select(g=>new CharacterId(g)).ToArray())).ToList();
        var last=met.SelectMany(h=>h.People.Select(id=>(id,h.Date)))
            .GroupBy(x=>x.id).ToDictionary(g=>g.Key,g=>g.Max(x=>x.Date));
        var led=met.GroupBy(h=>h.People[0]).ToDictionary(g=>g.Key,g=>g.Max(h=>h.Date));
        DateOnly LastTogether(CharacterId a,CharacterId b)=>met.Where(h=>h.People.Contains(a) && h.People.Contains(b))
            .Select(h=>h.Date).DefaultIfEmpty().Max();
        // The neighbourhood remembers what was on even when all the faces
        // change. Use the actual host ground, never a later home address.
        var playedAt=_world.PassportStamps.Where(s=>day.DayNumber-s.Date.DayNumber is >0 and <=497)
            .GroupBy(s=>s.FixtureId.Value).ToDictionary(g=>g.Key,g=>g.First().City);
        var towns=EvidenceOf(CityOuting.Notice).Where(h=>day.DayNumber-h.Date.DayNumber is >0 and <=407)
            .ToDictionary(h=>h.Id.Value,h=>playedAt.GetValueOrDefault(h.RelatedEntityIds.ElementAt(1)));
        var posters=EvidenceOf(CityOuting.Held).Where(h=>day.DayNumber-h.Date.DayNumber is >0 and <=400)
            .GroupBy(h=>(towns.GetValueOrDefault(h.RelatedEntityIds.First()),h.Description))
            .ToDictionary(g=>g.Key,g=>g.Max(h=>h.Date));
        foreach(var town in recent.GroupBy(s=>s.City).OrderBy(g=>g.Key,StringComparer.Ordinal))
        {
            var pairs=town.GroupBy(s=>s.CharacterId)
                .Select(g=>g.OrderByDescending(s=>s.Date).ThenBy(s=>s.FixtureId.Value).DistinctBy(s=>s.Date).Take(2).ToArray())
                .Where(a=>a.Length==2 && OutingFree(a[0].CharacterId,town.Key,due))
                .GroupBy(a=>(Latest:a[0].FixtureId,First:a[1].FixtureId))
                .Where(g=>g.Count()>=2 && !past.Any(p=>p.Latest==g.Key.Latest))
                .OrderByDescending(g=>g.First()[0].Date).ThenBy(g=>g.Key.Latest.Value).ThenBy(g=>g.Key.First.Value);
            foreach(var pair in pairs)
            {
                var ids=pair.Select(a=>a[0].CharacterId).OrderBy(id=>last.GetValueOrDefault(id))
                    .ThenBy(id=>led.GetValueOrDefault(id)).ThenBy(id=>id.Value).ToList();
                var proposals=new List<CityOuting>();
                foreach(var topic in CityOuting.Topics)
                {
                    var interested=ids.Where(id=>InterestSession.Interested(GetCharacter(id),topic)).ToArray();
                    foreach(var host in interested)
                    {
                        var crew=new List<CharacterId>{host};
                        // A returning host invites an actual old partner first. The
                        // spare place goes to the least recently included resident.
                        var candidates=interested.Where(id=>id!=host && CompatibleNeighbours(host,id)).ToList();
                        if(candidates.Count==0) continue;
                        var partner=candidates.OrderByDescending(id=>LastTogether(host,id)).First();
                        crew.Add(partner);
                        foreach(var guest in candidates.Where(id=>id!=partner))
                            if(CompatibleNeighbours(partner,guest)) { crew.Add(guest); break; }
                        proposals.Add(new(day,pair.Key.First,pair.Key.Latest,topic,crew.ToArray()));
                        break;
                    }
                }
                var choice=proposals.OrderBy(p=>posters.GetValueOrDefault((town.Key,p.Interest.ToString()))).ThenByDescending(p=>p.Crew.Length)
                    .ThenBy(p=>last.GetValueOrDefault(p.Crew[0]))
                    .ThenBy(p=>led.GetValueOrDefault(p.Crew[0])).FirstOrDefault();
                if(choice==null) continue;
                _world.History.Add(choice.Announcement());
                break;
            }
        }
    }

    private bool CompatibleNeighbours(CharacterId a,CharacterId b) =>
        TieOf(a,b) is not {Trust:<0} && TieOf(b,a) is not {Trust:<0};

    private bool OutingFree(CharacterId id,string city,DateOnly date,bool checkingContract=false)
    {
        var person=GetCharacter(id);
        return !_world.ReadingJourney(id,date) && _world.Career?.CharacterId!=id && !(person.SteppedBackOn<=date) && person.Age(date)>=18 &&
            LocalityOf(person)==city && (checkingContract || !WorkingExtra(id,date)) && !_world.FootballOn(_world.PrimaryClub(id),date) &&
            !_world.SectionDuty(id,date) && !_world.CourtDuty(id,date) &&
            !_world.PassportStamps.Any(s=>s.CharacterId==id && s.Date==date) &&
            _world.Career?.Commitments.Any(c=>c.On==date && c.Counterpart==id)!=true &&
            !_world.CommunityEvents.Any(e=>e.EventDate==date && (e.Outcome?.Participants.Contains(id)==true ||
                GetOrganization(e.OrganizationId).Members.TryGetValue(id,out var status) && WorldState.IsCurrentMember(status)));
    }

    private bool WorkingExtra(CharacterId id,DateOnly day) => day.Day==8 &&
        (ReliefReserved(id,day) || EvidenceOf(ResidentShift.Type).Any(h=>ResidentShift.Covers(h,id,day)));

    private bool ResidentBusy(CharacterId id,DateOnly day) => AtCityOuting(id,day) || WorkingExtra(id,day);

    public bool ShiftOnBulletin(CityOuting notice) =>
        _world.History.Any(h=>h.Type==ResidentShift.Type && h.Date==notice.Due &&
            h.RelatedEntityIds.First()==notice.Announcement().Id.Value);

    private bool AtCityOuting(CharacterId id,DateOnly day) => day.Day==8 && _world.History.Any(h=>
        h.Date==day && h.Type is CityOuting.Held or CityOuting.Lapsed && h.RelatedEntityIds.Skip(1).Contains(id.Value));

    // Only the open session and the actual roll call are on the town board.
    // Neither the private relationship graph nor absentees' reasons are public.
    public CityBulletin? NeighbourhoodBulletin()
    {
        var c=ActiveCareer();
        var day=_world.CurrentDate;
        var city=LocalityOf(GetCharacter(c.CharacterId));
        var entry=_world.History.LastOrDefault(h=>h.Type==CityOuting.Notice && h.Date.Month==day.Month &&
            h.Date.Year==day.Year && _world.PassportStamps.Any(s=>s.City==city && s.FixtureId.Value==h.RelatedEntityIds.ElementAt(1)));
        if(entry==null) return null;
        var outing=CityOuting.Read(entry);
        var result=_world.History.FirstOrDefault(h=>h.Type is CityOuting.Held or CityOuting.Lapsed &&
            h.RelatedEntityIds.First()==entry.Id.Value);
        if(result==null) return new(day,outing,null,null,null);
        var present=result.RelatedEntityIds.Skip(1).Select(id=>new CharacterId(id)).ToArray();
        if(present.Length>=2 && day.DayNumber-outing.Due.DayNumber is >=1 and <=7 &&
            ItineraryAt(c,day)==null && !c.Commitments.Any(m=>m.On>outing.Due &&
                m.Kind==CareerCommitmentKind.MeetSupporter && m.Counterpart is { } p && present.Contains(p)))
        {
            // Honour a requested introduction only when both people came.
            // Keep the original open meeting if the introduced person is unavailable.
            var call=c.Commitments.LastOrDefault(m=>m.Lead!=null && m.Subject==entry.Id.Value);
            var preferred=call?.Counterpart is { } source && present.Contains(source) ? call.Lead!.Target : (CharacterId?)null;
            foreach(var id in present.OrderByDescending(id=>id==preferred))
            foreach(var group in CareerOrganizations())
            {
                if(!VotingMembers(group).Contains(id) || LocalityOf(group)!=city || !OutingFree(id,city,day) ||
                    !CompatibleNeighbours(c.CharacterId,id) || GuestInvitations(c,group).ContainsKey(id) ||
                    CareerChoiceBlockedReason(c,CareerCommitmentKind.MeetSupporter,group,id,null)!=null) continue;
                return new(day,outing,present,id,group.Id);
            }
        }
        return new(day,outing,present,null,null);
    }

    public void MeetCityContributor(CityBulletin invite)
    {
        if(invite?.Outing==null || invite.AsOf!=_world.CurrentDate || NeighbourhoodBulletin() is not {Contact:{ } person,Group:{ } team} current ||
            current.Outing.Announcement().Id!=invite.Outing.Announcement().Id ||
            invite.Contact!=person || invite.Group!=team)
            throw new InvalidOperationException("Recheck this month's gathering and the available contributor.");
        DoCareerChoice(CareerCommitmentKind.MeetSupporter,team,person);
    }
}
