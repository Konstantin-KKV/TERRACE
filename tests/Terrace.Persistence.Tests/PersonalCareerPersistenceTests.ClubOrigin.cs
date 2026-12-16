using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(ClubReason.Hometown)]
    [InlineData(ClubReason.Chosen)]
    [InlineData(ClubReason.Family)]
    public void ClubOrigin_preserves_residence_and_can_open_an_optional_second_interest_without_a_false_stamp(ClubReason reason)
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var who=CampaignFactory.PilotVeraId;
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(who);
        var actor=world.Characters[who];
        Assert.Equal("Kalinovka",actor.Locality);
        Assert.Equal("Moscow",world.Clubs[actor.ClubAffinity].City);
        var home=sim.UpcomingPersonalFixtures().First();
        sim.BookPersonalTrip(home.Id,PersonalTravel.HomeTicket);
        Assert.Null(sim.PreviewClubOrigin(reason));
        sim.AdvanceTo(home.Date.AddDays(1));
        Assert.Null(sim.PreviewClubOrigin(ClubReason.Family));
        sim.DoPersonalActivity(PersonalActionKind.Family);
        var memory=sim.PreviewClubOrigin(reason)!;
        Assert.Equal(reason == ClubReason.Family,memory.Visit.HasValue);
        var time=sim.PersonalFreeHours(world.CurrentDate);
        var cash=world.PersonalBalance(who);
        var signed=sim.RecordClubOrigin(memory);
        Assert.Equal(time-1,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(cash,world.PersonalBalance(who));
        Assert.Throws<InvalidOperationException>(()=>sim.RecordClubOrigin(memory));
        var away=sim.UpcomingPersonalFixtures().First();
        sim.CommitPersonalAwayDay(away.Id,AwayDayChoice.AtHome);
        Assert.Empty(sim.OtherClubChoices());
        sim.AdvanceTo(away.Date);
        Assert.Null(world.Career!.OtherClubs);
        Assert.Single(world.PassportStamps,s=>s.CharacterId==who);
        Assert.Equal(AwayDayResult.FamilyTime,world.Career.AwayDays![0].Result);
        if (reason == ClubReason.Family)
        {
            var option=Assert.Single(sim.OtherClubChoices());
            Assert.Equal(signed.Record,option.Choice!.FamilyStory);
            Assert.Equal(world.Career.AwayDays[0].Outcome,option.Choice.Away);
            sim.RecordClubChoice(option.Choice);
            var paid=Assert.Single(sim.OtherClubChoices());
            sim.VisitOtherClub(paid);
            sim.AdvanceTo(paid.Next!.Date);
            Assert.Equal(2,world.PassportStamps.Count(s=>s.CharacterId==who));
            Assert.DoesNotContain(world.PassportStamps,s=>s.CharacterId==who && s.FixtureId==away.Id);
        }
        else Assert.Empty(sim.OtherClubChoices());
        var store=new JsonCampaignStore();
        WithSave(path=>
        {
            store.Save(world,path);
            var original=JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(89,original["FormatVersion"]!.GetValue<int>());
            var changes=new List<string>{"Origin","FormatVersion","On","Reason","Home","Primary"};
            if (reason==ClubReason.Family) changes.AddRange(["FamilyStory","Visit","Away"]);
            foreach(var key in changes)
            {
                var j=original.DeepClone();
                var player=j["PersonalCareer"]!;
                var c=player["Origin"]!;
                switch(key)
                {
                    case "FormatVersion": j[key]=88; break;
                    case "Origin": player[key]=null; break;
                    case "FamilyStory": player["OtherClubs"]![0]![key]=null; break;
                    case "Away": player["OtherClubs"]![0]![key]!["Value"]=signed.Home.Value; break;
                    case "Visit": c[key]=null; break;
                    case "Home": c[key]!["Value"]=signed.Record.Value; break;
                    case "Primary": c[key]!["Value"]=away.HomeClubId.Value; break;
                    case "Reason": c[key]=reason==ClubReason.Family ? 1 : 2; break;
                    case "On": c[key]="2026-07-01"; break;
                }
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            store.Save(world,path,compress:true);
            var loaded=store.Load(path);
            Assert.Equal(actor.ClubAffinity,loaded.Characters[who].ClubAffinity);
            Assert.Equal(actor.Locality,loaded.Characters[who].Locality);
            Assert.Equal(signed,loaded.Career!.Origin);
            Assert.Equal(world.Career.OtherClubs,loaded.Career.OtherClubs);
            Assert.Equal(world.PassportStamps,loaded.PassportStamps);
        });
    }
}
