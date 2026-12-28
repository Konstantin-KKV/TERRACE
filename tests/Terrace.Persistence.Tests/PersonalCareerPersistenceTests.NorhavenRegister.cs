using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true,99)]
    [InlineData(false,99)]
    [InlineData(true,18)]
    [InlineData(false,2026)]
    public void NorhavenRegister_gazette_membership_and_cup_use_separate_dates(bool attend,int seed)
    {
        var world=NorthernCircuitCampaign.Charter(seed);
        var file=world.NorthernFile!;
        var slot=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        Assert.Equal(PilotWorldGeography.Norhaven,file.Country);
        Assert.Equal(NorhavenLeague.FoundingSeason,file.First);
        var site=world.Cities[file.City];
        var venue=world.Venues[file.Venue];
        Assert.Equal(file.City,venue.CityId);
        Assert.Equal(site.CountryId,file.Country);
        Assert.False(file.MayEnter(world,world.CurrentDate));
        Assert.Single(CivicSave(world).History,e=>e.Type==NorhavenRegister.Evidence);
        var exchange=sim.ArrangeInternationalProgram(slot,InternationalProgramKind.VisitAbroad,PilotWorldGeography.NorthportAssembly);
        if(attend) sim.ConfirmMatchdayPlan(slot,exchange.FixtureId,MatchdayPlanCatalog.InternationalRail);
        sim.AdvanceTo(file.Council);
        Assert.NotEqual(file.Administration(world.CurrentDate,false),file.Recognised(world.CurrentDate,false));
        Assert.Equal(attend?2:0,world.InternationalPrograms.Single(p=>p.Id==exchange.Id).Outcome!.Participants.Count);
        if(attend && seed==99) MotionSlot(world,"register-gap");
        sim.AdvanceTo(file.Gazette);
        Assert.Equal(file.Administration(world.CurrentDate,true),file.Recognised(world.CurrentDate,true));
        var last=file.Season(world).FixtureIds.Max(id=>world.Fixtures.Single(f=>f.Id==id).Date);
        sim.AdvanceTo(last);
        var paper=file.Terms(world,last)!.Value;
        Assert.Equal(last.AddDays(7),paper.Member);
        Assert.Equal(attend?7:28,paper.Eligible.DayNumber-paper.Member.DayNumber);
        Assert.Equal(attend,paper.Evidence!=null);
        sim.AdvanceTo(paper.Member);
        var loaded=CivicSave(world);
        Assert.False(file.MayEnter(loaded,loaded.CurrentDate));
        sim=CampaignSimulator.ForLivePilot(loaded);
        sim.AdvanceTo(paper.Eligible.AddDays(-1));
        var first=sim.ArrangeInternationalProgram(slot,InternationalProgramKind.NationalMatch);
        var game=loaded.Fixtures.Single(f=>f.Id==first.FixtureId);
        Assert.Null(sim.NationsOfferFor(slot,game.Id));
        if(seed==99) MotionSlot(loaded,attend?"register-wait":"register-normal");
        var person=sim.CareerChoices().Single(c=>c.Name=="Aida Karimova");
        sim.BeginPersonalCareer(person.Id);
        var privateChoice=sim.FollowNational(sim.NationalOption(file.Team)!);
        var original=loaded.History.Single(e=>e.Id==privateChoice.Note);
        Assert.Equal(file.Team,privateChoice.Team);
        sim.SetPersonalMode(false);
        var waiting=CivicSave(loaded);
        var run=CampaignSimulator.ForLivePilot(waiting);
        var before=waiting.Organizations[slot].Cash;
        var n=waiting.Transactions.Count;
        Assert.Null(run.NationsOfferFor(slot,game.Id));
        Assert.Equal(n,waiting.Transactions.Count);
        run.AdvanceTo(paper.Eligible);
        Assert.Equal(before,waiting.Organizations[slot].Cash);
        if(seed==99 && attend) MotionSlot(waiting,"register-open");
        var quote=Assert.IsType<NationsOffer>(run.NationsOfferFor(slot,game.Id));
        var signed=run.OpenNationsCup(quote);
        Assert.Equal(before-NationsCup.Cost,waiting.Organizations[slot].Cash);
        Assert.Single(waiting.Transactions,t=>t.Category==NationsCup.Account);
        Assert.Equal(privateChoice,waiting.Career!.National);
        Assert.Equal(original.Description,privateChoice.Caption(waiting));
        var saved=CivicSave(waiting);
        Assert.Equal(signed,saved.Nations);
        Assert.Equal(5,saved.History.Count(e=>e.Type==NorhavenRegister.Evidence));
        var history=CampaignSimulator.ForLivePilot(saved);
        foreach(var observer in saved.Organizations.Keys)
        {
            foreach(var notice in Enum.GetValues<PortNotice>())
                Assert.NotNull(history.HistoryTextFor(NorhavenRegister.Id(notice),observer));
            Assert.Null(history.HistoryTextFor(privateChoice.Note,observer));
        }
        Console.WriteLine($"NORHAVEN visit={attend} member={paper.Member:yyyy-MM-dd} cup={paper.Eligible:yyyy-MM-dd} game={game.Date:yyyy-MM-dd} cash={saved.Organizations[slot].Cash}");
        if(!attend || seed!=99) return;
        CheckNorhavenRegister(saved);
        CampaignSimulator.ForLivePilot(saved).AdvanceTo(new DateOnly(2031,12,30));
        var late=CivicSave(saved);
        Assert.Equal(site,late.Cities[file.City]);
        Assert.Equal(venue,late.Venues[file.Venue]);
        Assert.Equal(privateChoice,late.Career!.National);
        Assert.Equal(original.Description,privateChoice.Caption(late));
        Assert.Equal(paper,file.Terms(late,late.CurrentDate));
        Assert.Equal(5,late.History.Count(e=>e.Type==NorhavenRegister.Evidence));
        Assert.True(late.Seasons.Single(s=>s.Id==NationsCup.Edition).IsComplete);
        MotionSlot(late,"register-past");
    }

    private static void CheckNorhavenRegister(WorldState saved)
    {
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(saved,path,compress:false);
            var original=File.ReadAllText(path);
            foreach(var change in new[]{"Version","Remove","City","Team","Association","Gazette","Record","EarlyCup"})
            {
                var j=JsonNode.Parse(original)!;
                Assert.Equal(302,j["FormatVersion"]!.GetValue<int>());
                var file=j["NorthernFile"]!;
                switch(change)
                {
                    case "Version": j["FormatVersion"]=301;break;
                    case "Remove": j.AsObject().Remove("NorthernFile");break;
                    case "City": case "Team": file[change]=file["Country"]!.DeepClone();break;
                    case "Association": file[change]=Guid.Empty;break;
                    case "Gazette": file[change]=file["Council"]!.DeepClone();break;
                    case "Record": j["History"]!.AsArray().First(h=>h!["Type"]!.GetValue<string>()==NorhavenRegister.Evidence)!["Description"]="edited";break;
                    case "EarlyCup": j["Nations"]!["Filed"]=saved.Nations!.Filed.AddDays(-1).ToString("yyyy-MM-dd");break;
                }
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
