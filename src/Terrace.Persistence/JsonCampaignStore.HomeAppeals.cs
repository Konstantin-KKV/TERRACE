using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateTrialMatches(WorldState w,int version)
    {
        var seen=new HashSet<(OrganizationId,FixtureId)>();
        foreach(var policy in w.ClubTransitions)
        foreach(var c in policy.Credentials)
        {
            if(c.TrialMatch is not {} id) continue;
            if(version<TrialMatchVersion || c.SponsorId is not {} group ||
               !seen.Add((group,id)) || !w.Organizations.TryGetValue(group,out var owner) || owner.ClubId!=policy.ClubId ||
               policy.Credentials.Count(other=>other.RecordId==c.RecordId)!=1 ||
               IndexFor(w).Fixtures[id] is not [{Kind:FootballFixtureKind.Club} match] ||
               match.HomeClubId!=owner.ClubId || w.StadiumIdentificationOn(match)!=policy ||
               match.Date.DayNumber-c.IssuedOn.DayNumber!=1 || WorldState.AdoptedAccessOn(policy,match.Date)!=null ||
               w.PriceOrder(id) is not {} order || order.OrganizationId==group || w.HomeReduction(id,c.IssuedOn)<=0 ||
               !w.MatchdayPlans.Any(p=>p.FixtureId==id && p.OrganizationId==group &&
                   p.Venue==MatchdayVenue.Home && p.Cost>0 && p.ConfirmedOn==c.IssuedOn))
                throw new InvalidDataException("A local access delegation lacks a public concession or its own booking.");
        }
        if(version==TrialMatchVersion && seen.Count==0)
            throw new InvalidDataException("Missing local delegation.");
    }

    private static void ValidateHomeAppeals(WorldState w,int version)
    {
        var index=IndexFor(w);
        var notes=new Dictionary<EventId,int>();
        bool heard=false;
        var renewals=new HashSet<EventId>();
        for(int i=0;i<w.History.Count;i++)
            if(w.History[i].Type is HomeAppeal.FiledKind or HomeAppeal.LetterKind or TicketMeeting.Kind &&
               !notes.TryAdd(w.History[i].Id,i))
                throw new InvalidDataException("Repeated price ballot or reply.");
        for(int i=0;i<w.MatchdayPlans.Count;i++)
        {
            var plan=w.MatchdayPlans[i];
            if(plan.AdmissionVote is not { } p) continue;
            var id=plan.FixtureId;
            var group=plan.OrganizationId;
            if(version<HomePriceVersion || plan.Venue!=MatchdayVenue.Home || plan.Cancellation!=null ||
               plan.Cost<=0 || plan.OptionId!="home-banner" || !w.HomePricePlans.TryAdd(id,i) ||
               index.Fixtures[id] is not [{Kind:FootballFixtureKind.Club} game] ||
               !w.Organizations.TryGetValue(group,out var owner) || game.HomeClubId!=owner.ClubId ||
               p.Filed<plan.ConfirmedOn || p.Filed>w.CurrentDate || game.Date.DayNumber-p.Filed.DayNumber<2 ||
               p.Reduction is not (2 or 6) || !Enum.IsDefined(p.Rule) ||
               p.Ballot is not {Length:>0} votes || votes.Length>w.Characters.Count ||
               votes.Any(v=>v==null || !w.Characters.ContainsKey(v.Person) || v.Weight is <1 or >10000 ||
                    p.Rule!=GovernanceKind.SingleLeader && v.Weight!=1) ||
               votes.DistinctBy(v=>v.Person).Count()!=votes.Length ||
               HomeAppeal.Precedent(w,group,p.Filed)!=p.Previous)
                throw new InvalidDataException("Invalid home price proposal.");
            if (p.Partnership is { } link &&
                (version<PricePartnershipVersion || p.Previous!=null || p.Reduction!=6 ||
                 !renewals.Add(link.Renewal) || PricePartnership.Read(w,group,game,p.Filed)!=link))
                throw new InvalidDataException("Invalid or repeated community price evidence.");
            var required=p.Rule switch
            {
                GovernanceKind.Democratic=>votes.Length/2+1,
                GovernanceKind.CollectiveCouncil=>(votes.Length*2+2)/3,
                _=>(votes.Sum(v=>v.Weight)+1)/2
            };
            bool due=p.Mandate && w.CurrentDate>=p.Due;
            if(required!=p.Required || due!=(p.Reply!=null) || due && p.Decide(game)!=p.Reply)
                throw new InvalidDataException("Invalid home price mandate or decision.");
            int Check(HistoricalEvent proof)
            {
                if(!notes.Remove(proof.Id,out var pos) || index.History[proof.Id] is not [{ } actual] ||
                   actual.RestrictedTo is not {Count:1} scope || !scope.Contains(group) ||
                   actual.Type!=proof.Type || actual.Date!=proof.Date || actual.Description!=proof.Description ||
                   actual.Provenance!=DataProvenance.Simulated ||
                   !actual.RelatedEntityIds.SequenceEqual(proof.RelatedEntityIds))
                    throw new InvalidDataException("Missing price appeal record.");
                return pos;
            }
            int vote=Check(p.Evidence(plan,game,false));
            int letter=due ? Check(p.Evidence(plan,game,true)) : -1;
            if(w.History.FindIndex(h=>h.Id==plan.ConfirmationHistoryId)>=vote || due && letter<=vote)
                throw new InvalidDataException("A club answered before the home vote.");
            if(p.Meeting is {} m)
            {
                if(version<TicketMeetingVersion || !due || p.Reduction!=6 ||
                    p.Reply is not (PricingAnswer.EvidenceRequired or PricingAnswer.PrintDeadline) ||
                    m.On<p.Due || m.On>w.CurrentDate || game.Date.DayNumber-m.On.DayNumber<2 ||
                    !Enum.IsDefined(m.Ask) || !votes.Any(v=>v.Supports && v.Person==m.Delegate) ||
                    TicketMeeting.Read(w,plan,game,m.On,m.Delegate,m.Ask)!=m ||
                    Check(m.Evidence(plan,game))<=letter)
                    throw new InvalidDataException("Invalid ticket counter meeting.");
                heard=true;
            }
            if(p.Mandate && !due) w.OpenHomeAppeals.Add(id);
        }
        if(version==PricePartnershipVersion && renewals.Count==0)
            throw new InvalidDataException("Missing community price evidence.");
        if(notes.Count>0 || version==TicketMeetingVersion && !heard || version==HomePriceVersion && w.HomePricePlans.Count==0)
            throw new InvalidDataException("Unclaimed price records.");
        if(w.HomePricePlans.Count==0 || w.Career==null) return;
        foreach(var t in w.Career.Trips)
        {
            if(t.Travel!=PersonalTravel.HomeTicket || t.ClubCard!=null || w.PriceOrder(t.FixtureId)==null) continue;
            var club=index.Fixtures[t.FixtureId].Single().HomeClubId;
            int cut=w.HomeReduction(t.FixtureId,t.BookedOn);
            var payer=cut>0 ? club : w.Characters[w.Career.CharacterId].ClubAffinity;
            if(t.Cost!=w.EconomyAt(payer,t.BookedOn).Quote(HomeBook.Single-cut,false) ||
               index.Transactions[t.TransactionId] is not [{Category:"Personal: Home ticket"}])
                throw new InvalidDataException("Wrong price on an individual home ticket.");
        }
    }
}
