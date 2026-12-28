using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData("Šest Lukova","Ivan Radić",105,false)]
    [InlineData("Crveni Tramvaj","Jelena Dukić",101,true)]
    public void QuayExchange_one_shared_society_two_football_clubs_two_real_visits(
        string team,string name,int slot,bool linked)
    {
        var (world,sim,home)=QuaySociety(99,team,linked);
        var me=world.Career!.CharacterId;
        var club=world.PrimaryClub(me);
        var guest=world.Characters.Values.Single(c=>c.Name==name).Id;
        var circle=EditorialRegister.Group(slot);
        var theirClub=world.PrimaryClub(guest);
        Assert.NotEqual(theirClub,club);
        Assert.Empty(sim.PersonalProgressionChoices(circle));
        var hoops=sim.BuySocietyTicket(sim.SocietyCalendar().First());
        var net=sim.BuySocietyTicket(sim.SocietyCalendar().Last());
        Assert.Empty(sim.SectionContacts(hoops.Match));
        sim.AdvanceTo(hoops.Day);
        var hours=sim.PersonalFreeHours(world.CurrentDate);
        var offer=Assert.Single(sim.SectionContacts(hoops.Match).Where(o=>o.Contact==guest));
        Assert.Null(offer.Blocked);
        Assert.Equal(circle,offer.Circle);
        Assert.Throws<InvalidOperationException>(()=>sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,circle,guest));
        Assert.Throws<InvalidOperationException>(()=>sim.AcceptSectionContact(offer with { Circle=home }));
        Assert.Throws<InvalidOperationException>(()=>sim.AcceptSectionContact(offer with { Hours=0 }));
        sim.SetSocietyEnabled(false);
        Assert.Throws<InvalidOperationException>(()=>sim.AcceptSectionContact(offer));
        sim.SetSocietyEnabled(true);
        var first=sim.AcceptSectionContact(offer);
        Assert.Equal(hours-2,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Throws<InvalidOperationException>(()=>sim.AcceptSectionContact(offer));
        Assert.Empty(world.History.Single(e=>e.Id==first.Action).RestrictedTo!);
        Assert.Empty(world.History.Single(e=>e.Id==first.Receipt).RestrictedTo!);
        var initial=world.Relationships.Single(t=>t.From==guest && t.To==me).Trust;
        Assert.True(initial>0);
        world=CivicSave(world);
        sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(net.Day);
        Assert.Empty(sim.SectionContacts(hoops.Match));
        var next=Assert.Single(sim.SectionContacts(net.Match).Where(o=>o.Contact==guest));
        Assert.Null(next.Blocked);
        Assert.Equal(first.Receipt,next.Intro);
        var left=sim.PersonalFreeHours(net.Day);
        var last=sim.AcceptSectionContact(next);
        Assert.Equal(left-3,sim.PersonalFreeHours(net.Day));
        world=CivicSave(world);
        sim=CampaignSimulator.ForLivePilot(world);
        Assert.Equal(last.Action,world.Career!.Activities.Last().RecordId);
        Assert.Equal(last,world.Career.SectionFriends!.Last());
        Assert.Equal(initial+3,world.Relationships.Single(t=>t.From==guest && t.To==me).Trust);
        Assert.Equal(club,world.PrimaryClub(me));
        Assert.Equal(theirClub,world.PrimaryClub(guest));
        Assert.Empty(sim.PersonalProgressionChoices(circle));
        Assert.False(world.Organizations[circle].Members.ContainsKey(me));
        Assert.Empty(sim.SectionContacts(net.Match));
        Assert.Throws<InvalidOperationException>(()=>sim.DoCareerChoice(CareerCommitmentKind.Apply,circle));
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var original=JsonNode.Parse(File.ReadAllText(path))!;
            foreach (var corrupt in new Action<JsonNode>[] {
                x=>x["PersonalCareer"]!["SectionFriends"]![0]!["Circle"]!["Value"]=home.Value,
                x=>x["PersonalCareer"]!["SectionFriends"]![1]!["Introduction"]=null,
                x=>x["History"]!.AsArray().Single(h=>(string?)h!["Id"]==first.Action.Value.ToString())!["RestrictedTo"]=null,
                x=>x["PersonalCareer"]!["SectionPasses"]![0]!["Society"]="north-society"
            })
            {
                var j=original.DeepClone();
                corrupt(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }

    [Fact]
    public void QuayExchange_absent_or_untrusted_guests_never_gain_a_second_shift()
    {
        var (world,sim,_)=QuaySociety();
        var me=world.Career!.CharacterId;
        var other=world.Characters.Values.Single(c=>c.Name=="Ivan Radić").Id;
        var offer=sim.SocietyCalendar().Last();
        var pass=sim.BuySocietyTicket(offer);
        sim.AdvanceTo(pass.Day);
        var once=sim.SectionContacts(pass.Match).Single(x=>x.Contact==other);
        Assert.Null(once.Intro);
        sim.SetRelationship(new(other,me,-7,0,true));
        Assert.DoesNotContain(sim.SectionContacts(pass.Match),o=>o.Contact==other);
        Assert.Throws<InvalidOperationException>(()=>sim.AcceptSectionContact(once));
        Assert.Null(world.Career.SectionFriends);
    }
}
