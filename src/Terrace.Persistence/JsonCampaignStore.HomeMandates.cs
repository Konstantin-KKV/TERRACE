using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void LoadHomeMandates(CampaignSnapshot snapshot,WorldState world)
    {
        var papers=world.History.Where(h=>h.Type==HomeMandate.Evidence).ToArray();
        if(snapshot.HomeMandates is not {Count:>0} votes)
        {
            if(papers.Length>0 || snapshot.HomeMandates!=null || snapshot.FormatVersion==HomeMandateVersion)
                throw new InvalidDataException("Missing home mandate.");
            return;
        }
        if(snapshot.FormatVersion<HomeMandateVersion || votes.Count!=papers.Length)
            throw new InvalidDataException("Bad home mandate register.");
        var order=world.History.Select((h,i)=>(h.Id,i)).ToLookup(x=>x.Id,x=>x.i);
        int At(EventId id)=>order[id].Count()==1 ? order[id].First() : -1;
        for(var i=0;i<votes.Count;i++)
        {
            var v=votes[i];
            var h=papers[i];
            bool Known(EventId x)=>At(x)>=0 && At(x)<At(h.Id);
            if(v?.Grounds is not {} g || !world.Organizations.TryGetValue(v.Owner,out var owner) ||
                v.Club!=owner.ClubId || v.On!=h.Date || v.On>world.CurrentDate || !Enum.IsDefined(v.Term) ||
                !Enum.IsDefined(v.Rule) || v.Ballot is not {Length:>0} roll ||
                roll.Any(s=>s==null || !world.Characters.ContainsKey(s.Person) || s.Weight is <1 or >1000 ||
                    v.Rule!=GovernanceKind.SingleLeader && s.Weight!=1) ||
                roll.DistinctBy(s=>s.Person).Count()!=roll.Length ||
                !roll.SequenceEqual(roll.OrderBy(s=>s.Person.Value)) || !Known(g.Source) || g.Since>v.On)
                throw new InvalidDataException("Invalid home electorate or source.");
            var prior=world.HomeMandates.LastOrDefault(m=>m.Owner==v.Owner);
            var active=world.HomePause(v.Owner,v.On);
            if(v.Earlier!=prior?.Paper().Id || prior!=null && v.On.DayNumber-prior.On.DayNumber<7)
                throw new InvalidDataException("Invalid order of home decisions.");
            if(v.Term==HomeTerm.Reopen)
            {
                if(active?.Grounds!=g || v.On.DayNumber-active.On.DayNumber<HomeMandate.ReviewDays ||
                    v.Hearing is not {} source || !Known(source) || world.HomeMandates.Any(m=>m.Hearing==source) ||
                    !world.CommunityEvents.Any(e=>e.OrganizationId==v.Owner && e.Cost>0 && e.Kind==CommunityEventKind.Culture &&
                        e.EventDate>active.On && v.On.DayNumber-e.EventDate.DayNumber is >0 and <=42 &&
                        e.Outcome is {Result:CommunityEventResult.Completed,Participants.Count:>=2} actual &&
                        actual.HistoryId==source && roll.All(s=>!s.Supports || actual.Participants.Contains(s.Person))))
                    throw new InvalidDataException("Invalid return hearing.");
            }
            else if(active!=null || v.Hearing!=null || !world.HomeGrievances(v.Owner,v.On,Known).Contains(g) ||
                world.HomeMandates.Any(m=>m.Owner==v.Owner && m.Grounds==g && m.Passed()))
                throw new InvalidDataException("Invalid cause or term of a home mandate.");
            var proof=v.Paper();
            if(h.Id!=proof.Id || h.Description!=proof.Description || h.RestrictedTo is not {Count:1} only ||
                !only.Contains(v.Owner) || !h.RelatedEntityIds.SequenceEqual(proof.RelatedEntityIds))
                throw new InvalidDataException("Invalid home vote receipt.");
            world.HomeMandates.Add(v);
        }

        // A pre-existing plan is protected, including one purchased earlier
        // on the vote day. A plan paid under a live mandate is inconsistent.
        var accepted=votes.Where(v=>v.Passed()).Select(v=>(Vote:v,Index:At(v.Paper().Id))).ToLookup(p=>p.Vote.Owner);
        var games=world.Fixtures.ToDictionary(f=>f.Id);
        void Check(OrganizationId owner,FixtureId game,DateOnly paid,EventId record)
        {
            var v=accepted[owner].LastOrDefault(p=>p.Vote.On<=paid && p.Index<At(record)).Vote;
            if(v==null || !v.Active(paid)) return;
            var fixture=games[game];
            if(fixture.Kind==FootballFixtureKind.Club && fixture.HomeClubId==v.Club && v.Active(fixture.Date))
                throw new InvalidDataException("A paid home order bypassed a mandate.");
        }
        foreach(var plan in world.MatchdayPlans) Check(plan.OrganizationId,plan.FixtureId,plan.ConfirmedOn,plan.ConfirmationHistoryId);
        foreach(var art in world.Choreographies)
        {
            Check(art.OrganizationId,art.FixtureId,art.ConfirmedOn,art.ConfirmationHistoryId);
            if(art.Partner is {} second) Check(second.OrganizationId,art.FixtureId,art.ConfirmedOn,art.ConfirmationHistoryId);
        }
    }
}
