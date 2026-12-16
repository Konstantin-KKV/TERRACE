using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true,false)]
    [InlineData(false,false)]
    [InlineData(false,true)]
    public void ClubConversation_depends_on_actual_absence_and_never_relays_private_opinions(bool decline,bool lapse)
    {
        var who=decline ? new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000006")) : Nikita;
        var (world,sim,choice)=TwoGrounds(who);
        sim.RecordClubChoice(choice.Choice!);
        var ticket=Assert.Single(sim.OtherClubChoices());
        sim.VisitOtherClub(ticket);
        Assert.Empty(sim.ClubContacts(choice.Team));
        sim.AdvanceTo(ticket.Next!.Date.AddDays(1));
        var entry=Assert.Single(sim.ClubContacts(choice.Team));
        var friend=entry.Friend;
        Assert.Equal(decline ? "Mikhail Orlov" : "Aida Karimova",world.Characters[friend].Name);
        var links=world.Relationships.ToArray();
        var before=sim.PersonalFreeHours(world.CurrentDate);
        var funds=world.PersonalBalance(who);
        Assert.Null(world.Career!.Conversations);
        Assert.Throws<InvalidOperationException>(()=>sim.DiscussTrip(entry with { Friend=who }));
        var reply=sim.DiscussTrip(entry);
        Assert.Equal(decline ? ClubReply.Decline : ClubReply.Invite,reply.Reply);
        Assert.Empty(sim.ClubContacts(choice.Team));
        Assert.Equal(before-1,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(funds,world.PersonalBalance(who));
        Assert.Equal(links,world.Relationships);
        Assert.Contains(sim.PersonalHistory(who),e=>e.Id==reply.Record && e.RestrictedTo is { Count:0 });
        Assert.Throws<InvalidOperationException>(()=>sim.DiscussTrip(entry));
        var store=new JsonCampaignStore();
        WithSave(path=>
        {
            store.Save(world,path);
            var original=JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(88,original["FormatVersion"]!.GetValue<int>());
            foreach (var key in new[]{"FormatVersion","Conversations","Missed","Friend","Admission","Reply","Day"})
            {
                var j=original.DeepClone();
                var player=j["PersonalCareer"]!;
                var c=player["Conversations"]![0]!;
                switch (key)
                {
                    case "FormatVersion": j[key]=87; break;
                    case "Conversations": player[key]=null; break;
                    case "Missed": c[key]!["Value"]=ticket.Next.Id.Value; break;
                    case "Friend": c[key]!["Value"]=who.Value; break;
                    case "Admission": c[key]!["Value"]=reply.Following.Value; break;
                    case "Reply": c[key]=decline ? 0 : 1; break;
                    case "Day": c[key]="2026-08-20"; break;
                }
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            store.Save(world,path,compress:true);
            var continued=store.Load(path);
            var play=CampaignSimulator.ForLivePilot(continued);
            play.AdvanceTo(reply.Day.AddDays(lapse ? 15 : 1));
            if (decline || lapse)
            {
                Assert.Empty(play.ClubContacts(choice.Team));
                Assert.Throws<InvalidOperationException>(()=>play.DiscussTrip(reply.Meeting(continued.CurrentDate)));
                Assert.Single(continued.Career!.Conversations!);
                return;
            }
            var meet=Assert.Single(play.ClubContacts(choice.Team));
            int hours=play.PersonalFreeHours(continued.CurrentDate);
            var response=play.DiscussTrip(meet);
            Assert.Equal(ClubReply.Compare,response.Reply);
            Assert.Equal(reply.Record,response.Invitation);
            Assert.Equal(hours-2,play.PersonalFreeHours(continued.CurrentDate));
            Assert.Empty(play.ClubContacts(choice.Team));
            Assert.Throws<InvalidOperationException>(()=>play.DiscussTrip(meet));
            Assert.Contains(continued.Relationships,r=>r.From==friend && r.To==who && r.Trust==51 && r.Affinity==44);
            store.Save(continued,path);
            var final=store.Load(path);
            Assert.Equal(continued.Career!.Conversations,final.Career!.Conversations);
            Assert.Equal(continued.Relationships,final.Relationships);
        });
    }

    [Fact]
    public void ClubConversation_returning_the_ticket_creates_no_absence_story()
    {
        var (world,sim,choice)=TwoGrounds();
        sim.RecordClubChoice(choice.Choice!);
        var option=Assert.Single(sim.OtherClubChoices());
        sim.VisitOtherClub(option);
        var trip=world.Career!.Trips.Last();
        sim.ReturnPersonalTicket(trip.FixtureId,sim.PreviewTicketReturn(trip.FixtureId)!);
        sim.AdvanceTo(option.Next!.Date.AddDays(1));
        Assert.Empty(sim.ClubContacts(choice.Team));
        Assert.Null(world.Career.Conversations);
    }
}
