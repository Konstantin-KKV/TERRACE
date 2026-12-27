using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(CivicRate.Low,CivicRate.High)]
    [InlineData(CivicRate.High,CivicRate.Low)]
    [InlineData(CivicRate.Preset,CivicRate.Standard)]
    [InlineData(CivicRate.High,CivicRate.Preset)]
    [InlineData(CivicRate.Preset,CivicRate.Preset)]
    public void CivicControls_ReplayOpeningAndCalendarWithoutReroll(CivicRate reforms,CivicRate swings)
    {
        WorldState Start()
        {
            var w=CivicPilot.Create(23,AccessClimate.Standard,CoastStart.Application,reforms,swings);
            var play=CampaignSimulator.ForLivePilot(w);
            play.FollowClubTransition(w.SelectedOrganizationId!.Value);
            return w;
        }
        var original=Start();
        var copy=Start();
        var same=CampaignSimulator.ForLivePilot(original);
        var date=original.CurrentDate.AddYears(5);
        same.AdvanceTo(date);
        for(int i=0;i<5;i++)
        {
            var play=CampaignSimulator.ForLivePilot(copy);
            play.AdvanceTo(new DateOnly(2026+i,9,30));
            copy=CoastsLoad(copy);
            CampaignSimulator.ForLivePilot(copy).AdvanceTo(new DateOnly(2026+i,10,1));
            copy=CoastsLoad(copy);
        }
        CampaignSimulator.ForLivePilot(copy).AdvanceTo(date);
        Assert.Equal(original.CivicLife,copy.CivicLife);
        Assert.Equal(original.CoastAgreements,copy.CoastAgreements);
        Assert.Equal(original.History.Select(e=>e.Id),copy.History.Select(e=>e.Id));
        Assert.Equal(original.Transactions,copy.Transactions);
        Assert.All(copy.CivicLife,entry=>
        {
            Assert.Equal(reforms,entry.Charter.Reviews);
            Assert.Equal(swings,entry.Charter.Swings);
        });
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(copy,path,compress:false);
            var bytes=File.ReadAllText(path);
            store.Save(original,path,compress:false);
            Assert.Equal(bytes,File.ReadAllText(path));
            var root=JsonNode.Parse(bytes)!;
            if(reforms==CivicRate.Preset && swings==CivicRate.Preset)
            {
                Assert.False(root["CivicLife"]![0]!["Charter"]!.AsObject().ContainsKey("Reviews"));
                Assert.False(root["CivicLife"]![0]!["Charter"]!.AsObject().ContainsKey("Swings"));
                Assert.True(root["FormatVersion"]!.GetValue<int>()<228);
                return;
            }
            Assert.Equal(228,root["FormatVersion"]!.GetValue<int>());
            void Reject(Action<JsonNode> edit)
            {
                var data=JsonNode.Parse(bytes)!;
                edit(data);
                File.WriteAllText(path,data.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject(data=>data["FormatVersion"]=227);
            Reject(data=>data["CivicLife"]![0]!["Charter"]!["Swings"]=100);
            Reject(data=>data["CivicLife"]![2]!["Charter"]!["Reviews"]=((int)reforms+1)%4);
            Reject(data=>data["CivicLife"]![1]!["Charter"]!["Volatility"]=0);
        });
    }

    [Theory]
    [InlineData(3)]
    [InlineData(23)]
    [InlineData(99)]
    public void CivicControls_LaterGenerationCanStudyAfterFiftyUninterruptedYears(int seed)
    {
        var world=CivicPilot.Create(seed,AccessClimate.Deliberate,CoastStart.Application,CivicRate.Low,CivicRate.Low);
        var owner=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var start=world.CurrentDate;
        var visit=sim.ArrangeInternationalProgram(owner,InternationalProgramKind.VisitAbroad);
        sim.ConfirmMatchdayPlan(owner,visit.FixtureId,MatchdayPlanCatalog.InternationalRail);
        var change=sim.FollowClubTransition(owner,AccessClimate.Deliberate);
        sim.AdvanceTo(change.TransferOn);
        sim.FileExchangeLicence(Assert.Single(sim.ExchangeLicences(owner)));
        sim.AdvanceTo(start.AddYears(50));
        var after=CoastsLoad(world);
        var policy=after.ClubTransitions.Single();
        Assert.DoesNotContain(policy.AccessReviews!,h=>h.Decision is {After:AccessScope.Repealed or AccessScope.Suspended} settled &&
            settled.EffectiveOn<=after.CurrentDate);
        var next=CampaignSimulator.ForLivePilot(after);
        var student=next.CareerChoices().First(p=>p.ClubAffinity==change.ClubId && p.Age(after.CurrentDate) is >=18 and <=32);
        var funds=after.Organizations[owner].Cash;
        next.BeginPersonalCareer(student.Id);
        var money=after.PersonalBalance(student.Id);
        var hours=next.PersonalFreeHours(after.CurrentDate);
        SavePriorities(after,$"generation-{seed}");
        next.DoPersonalActivity(PersonalActionKind.Study);
        Assert.Equal(hours-3,next.PersonalFreeHours(after.CurrentDate));
        var closed=CoastsLoad(after);
        Assert.Equal(money-12m,closed.PersonalBalance(student.Id));
        Assert.Equal(funds,closed.Organizations[owner].Cash);
        Assert.Equal(1,closed.Career!.EducationSessions);
        Assert.Equal(policy.AccessReviews!.Last().Record,closed.ClubTransitions.Single().AccessReviews!.Last().Record);
    }

    [Fact]
    public void CivicControls_IndependentRatesMoveSeparateDistributions()
    {
        (int Steps,int Turnover,int Drift) Series(CivicRate frequency,CivicRate swings)
        {
            int steps=0,turnover=0,drift=0;
            foreach(var seed in Enumerable.Range(0,128))
            {
                var country=NationalInstitutionalProfile.Opening(PilotWorldGeography.DomesticCountry,
                    new DateOnly(2026,7,1),seed,AccessClimate.Standard,frequency,swings);
                foreach(var year in Enumerable.Range(2026,50))
                {
                    var next=country.Review(seed,new DateOnly(year,10,1),new(0,0,0,0,0,0));
                    steps+=next.Consultation==country.Consultation ? 0 : 1;
                    turnover+=next.Cabinet-country.Cabinet;
                    drift+=Math.Abs(next.Stability-country.Stability);
                    country=next;
                }
            }
            Console.WriteLine($"CIVIC RATE {frequency} {swings} steps={steps} cabinets={turnover} drift={drift}");
            return (steps,turnover,drift);
        }
        var slow=Series(CivicRate.Low,CivicRate.Standard);
        var usual=Series(CivicRate.Standard,CivicRate.Standard);
        var often=Series(CivicRate.High,CivicRate.Standard);
        Assert.True(slow.Steps<usual.Steps && usual.Steps<often.Steps);
        Assert.Equal(slow.Turnover,often.Turnover);
        var mild=Series(CivicRate.Standard,CivicRate.Low);
        var volatileRun=Series(CivicRate.Standard,CivicRate.High);
        Assert.True(mild.Turnover<usual.Turnover && usual.Turnover<volatileRun.Turnover);
        Assert.True(mild.Drift<usual.Drift && usual.Drift<volatileRun.Drift);
    }

    [Fact]
    public void CivicControls_ChangingOneSettingKeepsTheOtherOpeningDraws()
    {
        var world=CivicPilot.Create(5,AccessClimate.Standard,CoastStart.Application,CivicRate.Low,CivicRate.Low);
        var primary=world.CivicLife[0];
        var more=CivicPilot.Create(5,AccessClimate.Standard,CoastStart.Application,CivicRate.High,CivicRate.Low).CivicLife[0];
        Assert.Equal(primary with {Charter=primary.Charter with {Reviews=CivicRate.High}},more);
        var high=CivicPilot.Create(5,AccessClimate.Standard,CoastStart.Application,CivicRate.Low,CivicRate.High).CivicLife[0];
        Assert.Equal(primary with {Charter=primary.Charter with {Swings=CivicRate.High,Volatility=primary.Charter.Volatility+36}},high);
        Assert.Throws<ArgumentOutOfRangeException>(()=>CivicPilot.Create(5,reviews:(CivicRate)100));
        Assert.Throws<ArgumentOutOfRangeException>(()=>CivicPilot.Create(5,swings:(CivicRate)100));
    }
}
