using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Interest_sessions_team_photographs_and_local_sport_stay_independent_of_office_or_skill_awards()
    {
        var (world,photo,game)=PhotographStart(true);
        var negative=photo.DevelopDisplay(photo.FrameDisplay(game.Id,PressLens.Detail)!);
        Assert.Equal(CareerAim.Photography,photo.NextDirection()!.Aim);
        Assert.Equal(negative.Id,photo.NextDirection()!.Source);
        Assert.Null(photo.InterestWork(CareerAim.Photography));
        Assert.Null(world.Career!.Aims);
        var local=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(local);
        sim.BeginPersonalCareer(Nikita);
        var start=local.CurrentDate;
        var skills=local.Characters[Nikita].Skills.ToArray();
        var standing=local.Career!.Reputation;
        sim.RegisterForCourt(sim.CourtCalendar().First());
        sim.SetPersonalAim(CareerAim.LocalSport);
        var second=sim.RegisterForCourt(sim.CourtCalendar().Single(s=>s.Slot.Day==start.AddDays(7)));
        Assert.Null(second.Result);
        Assert.Single(local.Career.InterestExamples());
        sim.AdvanceTo(start.AddDays(8));
        Assert.Equal(2,local.Career.InterestExamples().Count());
        var offer=sim.InterestInvitations().First();
        var agreed=sim.MeetThroughInterest(offer);
        var after=CivicSave(local);
        Assert.Equal(skills,after.Characters[Nikita].Skills);
        Assert.Equal(standing,after.Career!.Reputation);
        Assert.Equal(agreed,Assert.Single(after.Career.InterestSessions!));
    }

    [Theory]
    [InlineData(CareerAim.Community)]
    [InlineData(CareerAim.Collecting)]
    public void Interest_sessions_link_two_real_dates_to_a_private_meeting_for_an_independent_supporter(CareerAim aim)
    {
        var (world,sim,_)=StubCareer();
        var career=world.Career!;
        Assert.Empty(sim.InterestInvitations());
        Assert.Null(sim.NextDirection());
        void Work(DateOnly date)
        {
            sim.AdvanceTo(date);
            if (aim==CareerAim.Community) sim.DoPersonalActivity(PersonalActionKind.Volunteer);
            else
            {
                var copy=sim.ProgrammeMarket().Listings.First();
                sim.ConfirmProgramme(sim.ReviewProgramme(ProgrammeAction.Purchase,copy.Serial));
            }
        }
        Work(FairDay);
        Assert.Equal(aim,sim.NextDirection()!.Aim);
        Assert.Null(career.Aims);
        sim.SetPersonalAim(aim);
        Assert.Null(sim.NextDirection());
        Assert.Null(sim.InterestWork(aim));
        Work(FairDay.AddDays(7));
        Assert.Empty(sim.InterestInvitations());
        sim.AdvanceTo(FairDay.AddDays(8));
        var review=sim.InterestInvitations().First();
        var peer=review.Session.Contact;
        var hours=sim.PersonalFreeHours(world.CurrentDate);
        var cash=world.PersonalBalance(Nikita);
        var ledger=world.Transactions.Count;
        var seats=world.Organizations.Values.Where(o=>o.Members.ContainsKey(Nikita)).Select(o=>o.Id).ToArray();
        var original=world.Relationships.LastOrDefault(t=>t.From==Nikita && t.To==peer)?.Trust;
        Assert.Throws<InvalidOperationException>(()=>sim.MeetThroughInterest(review with
            { Session=review.Session with {Contact=Nikita} }));
        Assert.Equal(hours,sim.PersonalFreeHours(world.CurrentDate));
        var result=sim.MeetThroughInterest(review);
        Assert.Equal(hours-2,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(FairDay,result.Work.First.Day);
        Assert.Equal(FairDay.AddDays(7),result.Work.Latest.Day);
        Assert.Equal(ledger,world.Transactions.Count);
        Assert.Equal(cash,world.PersonalBalance(Nikita));
        Assert.Equal(seats,world.Organizations.Values.Where(o=>o.Members.ContainsKey(Nikita)).Select(o=>o.Id));
        Assert.True(world.Relationships.Single(t=>t.From==Nikita && t.To==peer).Trust>(original??0));
        Assert.Single(sim.PersonalHistory(Nikita),h=>h.Id==result.Meeting && h.RestrictedTo is {Count:0});
        Assert.Empty(sim.PersonalHistory(peer));
        Assert.Empty(sim.InterestInvitations());
        Assert.Throws<InvalidOperationException>(()=>sim.MeetThroughInterest(review));
        var next=sim.NextDirection();
        Assert.Equal(DirectionReason.Completion,next!.Reason);
        Assert.Equal(aim==CareerAim.Collecting ? CareerAim.Archive : CareerAim.Grounds,next.Aim);
        Assert.Equal(aim,career.Aims!.Last().Aim);
        sim.SetPersonalAim(next.Aim);
        Assert.Null(sim.NextDirection());
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var json=File.ReadAllText(path);
            var saved=store.Load(path);
            var play=CampaignSimulator.ForLivePilot(saved);
            Assert.Equal(result,Assert.Single(saved.Career!.InterestSessions!));
            Assert.Equal(hours-2,play.PersonalFreeHours(saved.CurrentDate));
            Assert.Empty(play.InterestInvitations());
            Assert.Equal(2,saved.Career!.Aims!.Count);
            void Reject(Action<JsonNode,JsonNode> edit)
            {
                var node=JsonNode.Parse(json)!;
                edit(node,node["PersonalCareer"]!["InterestSessions"]![0]!);
                File.WriteAllText(path,node.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((node,_)=>node["FormatVersion"]=186);
            Reject((_,row)=>row["Contact"]!["Value"]=Nikita.Value);
            Reject((_,row)=>row["Work"]!["First"]!["Day"]="2026-07-14");
            Reject((_,row)=>row["Plan"]!["Value"]=Guid.Empty);
            Reject((node,_)=>node["PersonalCareer"]!.AsObject().Remove("InterestSessions"));
        });
    }

    [Fact]
    public void Interest_sessions_require_fresh_work_and_cannot_reuse_one_match_or_a_stale_goal()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var play=CampaignSimulator.ForLivePilot(world);
        play.BeginPersonalCareer(Nikita);
        var start=world.CurrentDate;
        play.SetPersonalAim(CareerAim.Community);
        play.DoPersonalActivity(PersonalActionKind.Volunteer);
        play.AdvanceTo(start.AddDays(1));
        play.DoPersonalActivity(PersonalActionKind.Volunteer);
        play.AdvanceTo(start.AddDays(2));
        var invite=play.InterestInvitations().First();
        play.SetPersonalAim(CareerAim.Photography);
        Assert.Throws<InvalidOperationException>(()=>play.MeetThroughInterest(invite));
        Assert.Null(world.Career!.InterestSessions);
        play.AdvanceTo(start.AddDays(44));
        Assert.Null(play.InterestWork(CareerAim.Community));
        var pair=invite.Session.Work;
        Assert.Null(PersonalCareer.PairFor(CareerAim.Community,start.AddDays(3),
            [pair.First,pair.Latest with { Subject=pair.First.Subject }],[]));
    }
}
