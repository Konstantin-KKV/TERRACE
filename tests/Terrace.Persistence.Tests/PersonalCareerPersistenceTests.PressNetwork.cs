using System.Diagnostics;
using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Circuit_network_needs_eyewitnesses_and_creates_new_links_without_a_player_request()
    {
        var world=CircuitStarts.CreateLinked(99,EditorialRegister.Group(105));
        var player=world.SelectedOrganizationId!.Value;
        var start=world.CurrentDate;
        var clock=Stopwatch.StartNew();
        var output=Environment.GetEnvironmentVariable("TERRACE_QA_NETWORK_OUT");
        int[] years=string.IsNullOrEmpty(output) ? [2,5] : [2,5,10,25,50];
        if(!string.IsNullOrEmpty(output)) Assert.True(Path.IsPathFullyQualified(output) && Directory.Exists(output));
        foreach(int y in years)
        {
            var game=CampaignSimulator.ForLivePilot(world);
            game.AdvanceTo(new DateOnly(start.Year+y,7,31));
            var issues=world.TwinEditions.Where(i=>i.Origins!=null).ToArray();
            var pairs=issues.GroupBy(i=>(i.Home.Group,i.Guest.Group)).ToList();
            var fresh=pairs.Count(p=>p.First().Booked.Year>start.Year+y/2);
            var held=issues.Where(i=>i.Result==ReadingResult.Exchanged).ToArray();
            var repeated=pairs.Count(p=>p.Count(e=>e.Result==ReadingResult.Exchanged)>1);
            var separate=held.Where(i=>i.Credit==PressCredit.Separate).ToList();
            var concerns=issues.SelectMany(i=>new[]{i.Home,i.Guest}).Where(s=>s.Reservation!=null).ToList();
            var returningPrivate=pairs.Count(p=>p.Any(i=>i.Announced) && p.Any(i=>i.Credit==PressCredit.Separate && i.Previous!=null));
            var resumed=pairs.Count(p=>p.Any(i=>i.Credit==PressCredit.Separate && p.Any(later=>later.Booked>i.Booked && later.Announced)));
            string measure=$"CIRCUIT_POST y={y} agreements={issues.Length} held={held.Length} titles={held.Count(i=>i.Announced)} pairs={pairs.Count} late={fresh} returning={repeated} separate={separate.Count} objections={concerns.Count} retained={returningPrivate} resumed={resumed} fixtures={world.Fixtures.Count} ms={clock.ElapsedMilliseconds}";
            Console.WriteLine(measure);
            if(!string.IsNullOrEmpty(output))
            {
                string log=Path.Combine(output,$"year-{y}.txt");
                Assert.False(File.Exists(log)); File.WriteAllText(log,measure);
            }
            Assert.NotEmpty(held);
            var seen=game.VisibleHistory(player).Select(h=>h.Id).ToHashSet();
            Assert.All(issues,issue=>
            {
                Assert.NotEqual(player,issue.Home.Group);
                Assert.NotEqual(player,issue.Guest.Group);
                Assert.NotNull(world.RegisterFor(world.Organizations[issue.Home.Group].ClubId));
                Assert.NotNull(world.RegisterFor(world.Organizations[issue.Guest.Group].ClubId));
                Assert.NotEqual(world.CountryOf(world.Organizations[issue.Home.Group].ClubId)!.Id,
                    world.CountryOf(world.Organizations[issue.Guest.Group].ClubId)!.Id);
                Assert.DoesNotContain(issue.Agreement,seen);
                Assert.DoesNotContain(issue.Receipt!.Value,seen);
            });
            Assert.True(fresh>0,measure);
            if(y>=5)
            {
                Assert.Contains(held,i=>i.Announced);
                Assert.NotEmpty(separate);
                Assert.NotEmpty(concerns);
                Assert.True(resumed>0,measure);
                Assert.All(held.Where(i=>i.Announced && (i.Home.SeparateOnly>0 || i.Guest.SeparateOnly>0)),
                    issue=>Assert.Contains(held,i=>i.On<issue.Booked && i.Home.Editor==issue.Home.Editor &&
                        i.Guest.Editor==issue.Guest.Editor));
            }
            Assert.True(repeated>0,measure);
            if(y==5 && !string.IsNullOrEmpty(output))
            {
                string slot=Path.Combine(output,"network.json");
                Assert.False(File.Exists(slot));
                new JsonCampaignStore().Save(world,slot,compress:true);
            }
            var restored=CoastsLoad(world);
            Assert.Equal(world.TwinEditions,restored.TwinEditions);
            world=restored;
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Circuit_offers_show_only_installed_associations(bool linked)
    {
        var world=linked ? CircuitStarts.CreateLinked(99,EditorialRegister.Group(105))
            : CircuitStarts.CreateCountry(CircuitStarts.Serbia,99,EditorialRegister.Group(105));
        var game=CampaignSimulator.ForLivePilot(world);
        var g=world.SelectedOrganizationId!.Value;
        Assert.Empty(game.InternationalExchangePartners(g));
        Assert.Equal(linked,game.EditionPartners(g).Any());
        Assert.All(game.EditionPartners(g),id=>Assert.Equal(CircuitStarts.Germany,
            world.RegisterFor(world.Organizations[id].ClubId)!.Key));
        var sequence=world.IdentifierSequence;
        foreach(var kind in new[]{InternationalProgramKind.HostExchange,InternationalProgramKind.VisitAbroad,InternationalProgramKind.NationalMatch})
        {
            var offer=game.PreviewInternationalProgram(g,kind);
            Assert.NotNull(offer.UnavailableReason);
            Assert.Empty(offer.Destination);
            Assert.Throws<InvalidOperationException>(()=>game.ArrangeInternationalProgram(g,kind));
        }
        Assert.Equal(sequence,world.IdentifierSequence);
        Assert.Empty(world.InternationalPrograms);
    }

    [Theory]
    [InlineData(MatchdayPlanCatalog.AwayRail)]
    [InlineData(MatchdayPlanCatalog.AwayCharter)]
    public void A_lost_seat_changes_the_next_credit_without_ending_the_friendship(string travel)
    {
        var local=EditorialRegister.Group(239);
        var other=EditorialRegister.Group(101);
        var w=CircuitStarts.CreateLinked(99,local);
        var game=new CampaignSimulator(w);
        var principles=w.Organizations[local].Principles.ToArray();
        for(int i=0;i<2;i++)
        {
            var signed=game.PublishTogether(game.EditionOffer(local,other)!,PressCredit.Shared);
            game.AdvanceTo(signed.On.AddDays(28));
        }
        Assert.True(PressLink.From(w.EditionsOf(local,other),w.CurrentDate).Friends);
        MatchdayOutcome Ride(string mode)
        {
            var match=game.UpcomingMatchdays(local).First(f=>f.AwayClubId==w.Organizations[local].ClubId &&
                f.Date>=w.CurrentDate.AddDays(4) && game.PreviewMatchdayOptions(local,f.Id).Any(p=>
                    p.Option.Id==MatchdayPlanCatalog.AwayCharter && p.UnavailableReason==null && p.BalanceAfter>=40 &&
                    p.ProjectedAttendance==p.EligibleRoster));
            game.ConfirmMatchdayPlan(local,match.Id,mode);
            game.AdvanceTo(match.Date.AddDays(1));
            return game.MatchdayPlanFor(local,match.Id)!.Outcome!;
        }
        var actual=Ride(travel);
        var proposal=game.EditionOffer(local,other)!;
        Assert.NotNull(proposal);
        var rail=travel==MatchdayPlanCatalog.AwayRail;
        Console.WriteLine($"ROAD_LETTER {travel} day={w.CurrentDate:yyyy-MM-dd} attended={actual.Attendance} absent={actual.LeftBehind.Count} required={proposal.Home.SeparateOnly}/{proposal.Home.Consulted} allowed={proposal.SharedAllowed}");
        Assert.True(proposal.Link.Friends);
        Assert.True(proposal.SharedAllowed);
        Assert.Equal(rail ? 1 : 0,proposal.Home.SeparateOnly);
        Assert.Equal(rail ? actual.HistoryId : (EventId?)null,proposal.Home.Reservation?.Matchday);
        Assert.Null(proposal.Guest.Reservation);
        var output=Environment.GetEnvironmentVariable("TERRACE_QA_BYLINE_OUT");
        if(!string.IsNullOrEmpty(output))
        {
            Assert.True(Path.IsPathFullyQualified(output) && Directory.Exists(output));
            var slot=Path.Combine(output,travel+".json");
            Assert.False(File.Exists(slot));
            new JsonCampaignStore().Save(w,slot,compress:true);
        }
        var third=game.PublishTogether(proposal,rail ? PressCredit.Separate : PressCredit.Shared);
        game.AdvanceTo(third.On.AddDays(28));
        w=CoastsLoad(w);
        game=new CampaignSimulator(w);
        Assert.Equal(3,PressLink.From(w.EditionsOf(local,other),w.CurrentDate).Exchanges);
        Assert.Equal(principles,w.Organizations[local].Principles);
        var paper=w.TwinEditions.Last();
        Assert.Equal(proposal.Home.Reservation,paper.Home.Reservation);
        if(!rail)return;
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var j=JsonNode.Parse(original)!;
                Assert.Equal(138,j["FormatVersion"]!.GetValue<int>());
                change(j,j["TwinEditions"]![2]!["Home"]!);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((j,_)=>j["FormatVersion"]=137);
            Reject((_,q)=>q["Reservation"]=null);
            Reject((_,q)=>q["Reservation"]!["Readers"]=4);
            Reject((_,q)=>q["Reservation"]!["Matchday"]!["Value"]=third.Agreement.Value);
        });
        var next=Ride(MatchdayPlanCatalog.AwayCharter);
        Assert.Empty(next.LeftBehind);
        var renewed=game.EditionOffer(local,other)!;
        Assert.NotNull(renewed);
        Assert.Null(renewed.Home.Reservation);
        Assert.True(renewed.SharedAllowed);
        var fourth=game.PublishTogether(renewed,PressCredit.Shared);
        game.AdvanceTo(fourth.On);
        var chain=CoastsLoad(w).EditionsOf(local,other).ToArray();
        Assert.Equal(4,PressLink.From(chain,w.CurrentDate).Exchanges);
        Assert.Equal(paper.Receipt,chain.Last().Previous);
        Assert.Equal(actual.HistoryId,chain[2].Home.Reservation!.Matchday);
    }

    [Fact]
    public void Circuit_network_rechecks_the_reporter_and_the_public_notice_on_load()
    {
        var world=CircuitStarts.CreateLinked(99,EditorialRegister.Group(105));
        CampaignSimulator.ForLivePilot(world).AdvanceTo(new DateOnly(2027,7,31));
        var issue=Assert.Single(world.TwinEditions);
        Assert.NotNull(issue.Origins);
        Assert.Equal(PressCredit.Shared,issue.Credit);
        Assert.True(issue.Announced);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var j=JsonNode.Parse(original)!;
                Assert.Equal(136,j["FormatVersion"]!.GetValue<int>());
                change(j,j["TwinEditions"]![0]!);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((j,_)=>j["FormatVersion"]=135);
            Reject((_,q)=>q["Origins"]=null);
            Reject((_,q)=>q["Origins"]!["Guest"]=q["Origins"]!["Home"]!.DeepClone());
        });
    }
}
