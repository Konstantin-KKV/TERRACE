using System.Globalization;
using System.Text.Json;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.SimulationHarness;

internal static partial class CareerHorizon
{
    // Matched starting member, calendar, home aim and club. The experiment
    // uses player commands and observes the ordinary payroll. No subsidy,
    // admin decisions, season edits or substitute actors on poor outcomes.
    public static int RegionalBudget(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        if (args.Length != 6 || !int.TryParse(args[1],out var years) || years is not (1 or 5 or 10 or 25 or 50) ||
            !int.TryParse(args[2],out var slot) || slot is not (101 or 201 or 301 or 1501 or 1521) ||
            !int.TryParse(args[3],out var seed) ||
            args[4] is not ("quiet" or "notice" or "family" or "sunday" or "road" or "registered-road" or "work" or "local" or "work-rest" or "work-first") || Path.Exists(args[5]))
        {
            Console.Error.WriteLine("--regional-budget years slot seed quiet|notice|family|sunday|road|registered-road|work|local|work-rest|work-first new-directory");
            return 2;
        }
        try
        {
            SampleRegion(years,slot,seed,args[4],args[5]);
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    private static void SampleRegion(int years,int slot,int seed,string route,string directory,
        string? circuit=null,bool chair=false)
    {
        string country = circuit ?? slot switch
        {
            101 => CircuitStarts.Serbia, 201 => CircuitStarts.Germany,
            301 => CircuitStarts.Belarus, _ => CircuitStarts.Brazil
        };
        Directory.CreateDirectory(directory);
        var group = EditorialRegister.Group(slot);
        var world = CircuitStarts.CreateCountry(country,seed,group);
        var team = world.Organizations[group];
        var founder=team.LeaderId;
        var who = chair ? team.LeaderId ?? throw new InvalidDataException("No founding chair.") :
            team.Members.Keys.First(id=>id!=team.LeaderId);
        var game = CampaignSimulator.ForLivePilot(world);
        game.BeginPersonalCareer(who);
        CommunityEvent? meeting=null;
        if (circuit!=null)
        {
            if (game.IsPlayerControlled(group) || game.NextStoryEvening(group)!=null)
                throw new InvalidDataException("Personal actor has group spending power.");
            if (chair)
            {
                game.SetPersonalMode(false);
                if (!game.IsPlayerControlled(group)) throw new InvalidDataException("No group control.");
                if (game.NextStoryEvening(group) is {} draft)
                    meeting=game.ScheduleCommunityEvent(group,CommunityEventKind.Culture,draft.Scale,
                        draft.Preview.Date,draft.Funding.FundId);
                game.SetPersonalMode(true);
            }
        }
        game.SetPersonalAim(CareerAim.Home);
        var start=world.CurrentDate;
        var source=who.Value.ToString();
        int offset=world.Transactions.Count;
        var opening=world.PersonalBalance(who);
        var floor=opening;
        var store=new JsonCampaignStore();
        if (route is "work" or "work-rest" or "work-first") game.ChangePersonalEmployment(PersonalEmployment.FullTime);
        int notices=0, cooked=0, sundays=0, rests=0, considered=0, unaffordable=0, unavailable=0, tickets=0;
        int visits=0, periods=0, lowHealth=0, unsupported=0, activityHours=0;
        var next=start;
        using var log=new StreamWriter(Path.Combine(directory,"decisions.jsonl"));
        using var gate = slot == 101 && circuit == null && route is "road" or "registered-road"
            ? new StreamWriter(Path.Combine(directory,"gates.jsonl")) : null;
        foreach (var target in new[]{1,5,10,25,50}.Where(y=>y<=years))
        {
            var end=start.AddYears(target);
            while (next<end)
            {
                if (world.CurrentDate<next) game.AdvanceTo(next);
                if (game.SupporterIntakeProblem != null) throw new InvalidDataException(game.SupporterIntakeProblem);
                if (world.CurrentDate!=next || world.Career?.CharacterId!=who || !world.Career.IsPersonalMode)
                    throw new InvalidDataException("Unexpected change of actor or schedule.");
                var career=world.Career;
                var before=world.PersonalBalance(who);
                var actions=new List<string>();
                periods++;
                if (career.Health<40) lowHealth++;
                if (career.FamilySupport==0) unsupported++;
                bool Can(PersonalActionKind kind) => game.PersonalActivityUnavailableReason(kind)==null;
                void Act(PersonalActionKind kind)
                {
                    game.DoPersonalActivity(kind);
                    activityHours+=CampaignSimulator.ActivityTerms(kind).Hours;
                    actions.Add(kind.ToString());
                }
                if (route=="work-first" && career.Health<70 && Can(PersonalActionKind.Rest))
                {
                    Act(PersonalActionKind.Rest);
                    rests++;
                }
                var home=game.PreviewHouseholdSlot();
                if (home!=null) notices++;
                if (route!="quiet" && (home!=null || route!="notice" && periods%2==0) && Can(PersonalActionKind.Housework))
                {
                    Act(PersonalActionKind.Housework);
                    cooked++;
                }
                if (route is not ("quiet" or "notice"))
                {
                    if (career.Health<70 && Can(PersonalActionKind.Rest)) { Act(PersonalActionKind.Rest); rests++; }
                    else if (route=="work-rest" && career.Health<70 && next.AddDays(1)<start.AddYears(years) &&
                        game.PreviewRest(next.AddDays(1)) is { } plan)
                    {
                        game.ReserveRest(plan);
                        actions.Add("PlanRest");
                    }
                    var family=route=="sunday" ? PersonalActionKind.SingleSunday : PersonalActionKind.FamilySundays;
                    if (route is "family" or "sunday" && career.FamilySupport<55 && Can(family) &&
                        game.PreviewHousehold()?.Remaining>=PersonalCareer.WeeklyEssentials+CampaignSimulator.ActivityTerms(family).Cost)
                    {
                        Act(family);
                        sundays++;
                    }
                    var match=game.UpcomingPersonalFixtures()
                        .Where(f=>f.Date>next && f.Date<=next.AddDays(7) && (route!="local" || f.HomeClubId==team.ClubId))
                        .OrderBy(f=>f.Date).ThenBy(f=>f.Id.Value).FirstOrDefault();
                    if (match!=null)
                    {
                        considered++;
                        bool identification = world.RequiresIdentification(match, who);
                        var registration = identification ? game.PersonalRegistrationBlockedReason() : null;
                        bool applied = false;
                        var firstGate = Path.Combine(directory,"first-gate.json");
                        if (gate != null && identification && registration == null && !File.Exists(firstGate))
                            store.Save(world, firstGate, compress:true);
                        if (route == "registered-road" && identification && registration == null &&
                            Math.Min(world.PersonalBalance(who),game.PreviewHousehold()?.Remaining??0) >=
                                ClubTransition.CredentialPrice + PersonalCareer.WeeklyEssentials)
                        {
                            var hours = game.PersonalFreeHours(next);
                            var funds = world.PersonalBalance(who);
                            game.RegisterPersonalCredential();
                            if (world.RequiresIdentification(match,who) || game.PersonalFreeHours(next) != hours-1 ||
                                world.PersonalBalance(who) != funds-ClubTransition.CredentialPrice)
                                throw new InvalidDataException("Incorrect personal registration");
                            actions.Add("Register");
                            activityHours++;
                            applied = true;
                        }
                        var terms = game.PersonalTripOffers(match.Id);
                        if (gate != null) gate.WriteLine(JsonSerializer.Serialize(new
                        {
                            on=next, match=match.Id.Value, date=match.Date, home=match.HomeClubId==team.ClubId,
                            identification, registration, applied, after=world.RequiresIdentification(match,who),
                            reasons=terms.Select(t=>t.UnavailableReason)
                        }));
                        var offers=new List<(decimal Price,PersonalTravel Mode,AwayStayOffer? Stay)>();
                        foreach (var t in terms)
                        {
                            if (t.UnavailableReason==null) offers.Add((t.Cost,t.Travel,null));
                            else if (t.Hours>10 && game.PreviewAwayStay(match.Id,t.Travel) is {Block:null} option)
                                offers.Add((option.Stay.Total(),t.Travel,option));
                        }
                        if (offers.Count==0) unavailable++;
                        else
                        {
                            var fare=offers.OrderBy(x=>x.Price).ThenBy(x=>x.Mode).First();
                            var cash=world.PersonalBalance(who);
                            if (Math.Min(cash,game.PreviewHousehold()?.Remaining??cash)<fare.Price+PersonalCareer.WeeklyEssentials)
                                unaffordable++;
                            else
                            {
                                if (fare.Stay!=null) game.BookAwayStay(fare.Stay);
                                else game.BookPersonalTrip(match.Id,fare.Mode);
                                if (cash-world.PersonalBalance(who)!=fare.Price) throw new InvalidDataException("Fare reconciliation failed.");
                                tickets++;
                                actions.Add(fare.Mode+(fare.Stay==null?"":"+rooms"));
                            }
                        }
                    }
                }
                var after=world.PersonalBalance(who);
                floor=Math.Min(floor,Math.Min(before,after));
                if (actions.Count>0) visits++;
                log.WriteLine(JsonSerializer.Serialize(new{on=next,before,after,actions,home}));
                next=next.AddDays(7);
            }
            game.AdvanceTo(end);
            var careerAtEnd=world.Career!;
            var payments=world.Transactions.Skip(offset).Where(t=>t.Destination==source || t.Source==source).ToArray();
            decimal income=payments.Where(t=>t.Amount>0).Sum(t=>t.Amount);
            decimal spent=-payments.Where(t=>t.Amount<0).Sum(t=>t.Amount);
            var cashEnd=world.PersonalBalance(who);
            if (opening+income-spent!=cashEnd || cashEnd<0) throw new InvalidDataException("Personal ledger mismatch.");
            var paid=payments.Where(t=>t.Category=="Personal: "+PersonalCareer.HouseholdCategory ||
                t.Category=="Personal: "+PersonalCareer.CoverCategory).GroupBy(t=>t.Date).ToDictionary(g=>g.Key,g=>-g.Sum(t=>t.Amount));
            int weeks=0,underpaid=0,services=0;
            decimal gap=0;
            for (var monday=careerAtEnd.FirstHouseholdBill!.Value;monday<=end;monday=monday.AddDays(7))
            {
                weeks++;
                var cover=careerAtEnd.NeedsCover(monday);
                if (cover) services++;
                var expected=careerAtEnd.WeeklyCost(monday,careerAtEnd.HasHousework(monday))+(cover?PersonalCareer.CoverCost:0m);
                var loss=expected-paid.GetValueOrDefault(monday);
                if (loss<0) throw new InvalidDataException("Household overpayment.");
                if (loss>0){underpaid++; gap+=loss;}
            }
            var date=world.CurrentDate;
            var passport=game.IndividualPassport(who);
            var stays=careerAtEnd.Trips.Count(t=>t.Stay!=null);
            var admitted=careerAtEnd.Trips.Count(t=>t.Result is PersonalTripResult.Attended or PersonalTripResult.AttendedWithGroup);
            var pending=careerAtEnd.Trips.Count(t=>t.Result==null);
            if (tickets!=careerAtEnd.Trips.Count || considered!=tickets+unavailable+unaffordable ||
                careerAtEnd.Trips.Any(t=>t.Result==null && world.Fixtures.Single(f=>f.Id==t.FixtureId).Date<=end))
                throw new InvalidDataException("Booking count or matchday settlement failed.");
            var path=Path.Combine(directory,$"year-{target}.json");
            store.Save(world,path,compress:true);
            string digest=Digest(path);
            world=store.Load(path);
            game=CampaignSimulator.ForLivePilot(world);
            var copy=Path.Combine(directory,$"reload-{target}.json");
            store.Save(world,copy,compress:true);
            if (Digest(copy)!=digest || world.CurrentDate!=end || world.Career?.CharacterId!=who ||
                world.PersonalBalance(who)!=cashEnd || game.IndividualPassport(who).Matches!=passport.Matches)
                throw new InvalidDataException("Round trip diverged.");
            if (circuit!=null)
            {
                var settled=meeting==null ? null : world.CommunityEvents.Single(e=>e.Id==meeting.Id);
                if (settled!=null && (settled.Outcome==null || settled.TransactionId!=meeting!.TransactionId))
                    throw new InvalidDataException("No original local event settlement.");
                var role=new {chair,openingChair=founder?.Value,now=world.Organizations[group].LeaderId?.Value,
                    evening=settled?.Id.Value,cost=settled?.Cost,result=settled?.Outcome?.Result.ToString(),
                    participants=settled?.Outcome?.Participants.Count,receipt=settled?.TransactionId};
                File.WriteAllText(Path.Combine(directory,$"role-{target}.json"),JsonSerializer.Serialize(role));
            }
            var plans=careerAtEnd.RestPlans?.Count??0;
            var recovered=careerAtEnd.RestPlans?.Count(p=>p.Result==RestOutcome.Taken)??0;
            var record=new{country,slot,seed,route,target,date,person=who.Value,opening,cashEnd,income,spent,floor,
                weeks,underpaid,gap,services,periods,notices,cooked,sundays,rests,visits,activityHours,
                lowHealth,unsupported,plans,recovered,health=careerAtEnd.Health,support=careerAtEnd.FamilySupport,
                considered,unavailable,unaffordable,tickets,stays,admitted,pending,home=passport.HomeMatches,away=passport.AwayMatches,
                grounds=passport.Grounds.Count,history=world.History.Count,digest};
            log.Flush();
            File.WriteAllText(Path.Combine(directory,$"summary-{target}.json"),JsonSerializer.Serialize(record));
            Console.WriteLine(JsonSerializer.Serialize(record));
        }
    }
}
