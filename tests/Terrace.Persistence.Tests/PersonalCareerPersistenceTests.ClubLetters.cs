using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,ClubConversation Meetup) ClippingInvitation()
    {
        var (world,sim,choice)=TwoGrounds();
        sim.RecordClubChoice(choice.Choice!);
        var career=world.Career!;
        Assert.Equal(ClubInterest.Following,career.OtherInterest(choice.Team));
        var ticket=Assert.Single(sim.OtherClubChoices());
        sim.VisitOtherClub(ticket);
        Assert.Equal(ClubInterest.Following,career.OtherInterest(choice.Team));
        sim.AdvanceTo(ticket.Next!.Date.AddDays(1));
        Assert.Equal(ClubInterest.Travelling,career.OtherInterest(choice.Team));
        var invite=sim.DiscussTrip(Assert.Single(sim.ClubContacts(choice.Team)));
        Assert.Null(sim.PreviewClubLetter(invite.Record));
        sim.AdvanceTo(invite.Day.AddDays(1));
        var meeting=sim.DiscussTrip(Assert.Single(sim.ClubContacts(choice.Team)));
        Assert.Null(sim.PreviewClubLetter(meeting.Record));
        sim.AdvanceTo(meeting.Day.AddDays(1));
        return (CivicSave(world),meeting);
    }

    [Theory]
    [InlineData(true,false)]
    [InlineData(false,false)]
    [InlineData(false,true)]
    public void ClubLetters_the_reader_can_continue_independently_only_from_a_kept_exchange(bool pause,bool loseTouch)
    {
        var (world,meeting)=ClippingInvitation();
        var sim=CampaignSimulator.ForLivePilot(world);
        var today=world.CurrentDate;
        var offer=Assert.IsType<ClubLetter>(sim.PreviewClubLetter(meeting.Record));
        var free=sim.PersonalFreeHours(today);
        var club=world.PrimaryClub(Nikita);
        var amount=world.PersonalBalance(Nikita);
        if (!pause && !loseTouch) SavePriorities(world,"clipping");
        Assert.Throws<InvalidOperationException>(()=>sim.SendClubLetter(offer with {Team=club}));
        Assert.Equal(free,sim.PersonalFreeHours(today));
        var post=sim.SendClubLetter(offer);
        Assert.Equal(free-1,sim.PersonalFreeHours(today));
        Assert.Equal(amount,world.PersonalBalance(Nikita));
        Assert.Throws<InvalidOperationException>(()=>sim.SendClubLetter(offer));
        if (pause) sim.RecordClubChoice(Assert.Single(sim.OtherClubChoices()).Choice!);
        if (loseTouch) sim.SetRelationship(new(post.Reader,Nikita,-5,0,true));
        var trust=world.Relationships.Single(t=>t.From==post.Reader && t.To==Nikita).Trust;
        Assert.Equal(ClubInterest.Following,post.Interest(today));
        world=CivicSave(world);
        sim=CampaignSimulator.ForLivePilot(world);
        var next=world.Fixtures.Where(f=>f.Date>today && (f.HomeClubId==post.Team || f.AwayClubId==post.Team)
            && f.HomeClubId!=club && f.AwayClubId!=club && f.Kind==FootballFixtureKind.Club).MinBy(f=>f.Date);
        Assert.NotNull(next);
        sim.AdvanceTo(next.Date.AddDays(-1));
        Assert.Null(Assert.Single(world.Career!.ClubLetters!).Cutting);
        sim.AdvanceTo(next.Date);
        world=CivicSave(world);
        var career=world.Career!;
        var reply=Assert.Single(career.ClubLetters!);
        var cut=Assert.IsType<ClubCutting>(reply.Cutting);
        Assert.Equal(!loseTouch,cut.Returned);
        Assert.Equal(next.Id,cut.Match);
        Assert.Equal(loseTouch?ClubInterest.Paused:ClubInterest.Regular,reply.Interest(next.Date));
        Assert.Equal(ClubInterest.Paused,reply.Interest(today.AddDays(366)));
        Assert.Equal(pause?ClubInterest.Paused:ClubInterest.Travelling,career.OtherInterest(post.Team));
        Assert.Equal(trust+(loseTouch?0:2),world.Relationships.Single(t=>t.From==post.Reader && t.To==Nikita).Trust);
        Assert.Equal(club,world.PrimaryClub(post.Reader));
        Assert.Equal(club,world.PrimaryClub(Nikita));
        Assert.Null(career.National);
        Assert.DoesNotContain(world.PassportStamps,s=>s.CharacterId==Nikita && s.FixtureId==cut.Match);
        Assert.Equal(2,CampaignSimulator.ForLivePilot(world).PersonalHistory(Nikita)
            .Count(h=>h.Type is ClubLetter.Posted or ClubLetter.Answered && h.RestrictedTo is {Count:0}));
        Console.WriteLine($"CLUB POST {today:yyyy-MM-dd} to {next.Date:yyyy-MM-dd} reader={world.Characters[post.Reader].Name} returned={cut.Returned} pause={pause}");
        if (pause || loseTouch) return;
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var original=JsonNode.Parse(File.ReadAllText(path))!;
            JsonNode Mail(JsonNode saved)=>saved["PersonalCareer"]!["ClubLetters"]![0]!;
            foreach (var corrupt in new Action<JsonNode>[] {
                x=>x["FormatVersion"]=235,
                x=>Mail(x)["Sent"]=meeting.Day.ToString("yyyy-MM-dd"),
                x=>Mail(x)["Reader"]!["Value"]=Nikita.Value,
                x=>Mail(x)["Meeting"]!["Value"]=meeting.Invitation!.Value.Value,
                x=>Mail(x)["Cutting"]=null,
                x=>Mail(x)["Cutting"]!["Returned"]=false,
                x=>Mail(x)["Cutting"]!["Report"]!["Value"]=meeting.Admission.Value,
                x=>x["History"]!.AsArray().Single(e=>(string?)e!["Type"]==ClubLetter.Answered)!["RestrictedTo"]=null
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
    public void ClubLetters_unanswered_offer_expires_without_an_automatic_interest()
    {
        var (world,meeting)=ClippingInvitation();
        var sim=CampaignSimulator.ForLivePilot(world);
        var offer=Assert.IsType<ClubLetter>(sim.PreviewClubLetter(meeting.Record));
        sim.AdvanceTo(meeting.Day.AddDays(15));
        Assert.Null(sim.PreviewClubLetter(meeting.Record));
        Assert.Throws<InvalidOperationException>(()=>sim.SendClubLetter(offer));
        Assert.Null(CivicSave(world).Career!.ClubLetters);
    }
}
