using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void GateDiscussion_DistinguishesSourcesAndRechecksConsentBeforeSpending()
    {
        var w=BeforeSecondDecision();
        var id=w.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(w);
        sim.AdvanceTo(w.ClubTransitions.Single().AccessReviews!.First().Decision!.RevisitOn!.Value.AddDays(AccessInquiry.CommentDays));
        var vote=w.ClubTransitions.Single().Boycotts[0];
        var witness=Assert.Single(w.MatchdayPlans.First(p=>p.OrganizationId==id && p.FixtureId==vote.FixtureId).Outcome!.Attendees);
        sim.ChangeMembershipStatus(id,witness,MembershipStatus.FormerMember);
        var newcomer=SupporterIntake.CharacterIdFor(2027,1);
        sim.RecruitMember(id,newcomer);
        var voters=vote.Result!.Participation.ToArray();
        Assert.Equal(2,voters.Length);
        var original=w.Organizations[id];
        Assert.Equal(1,sim.GateReaders(id)!.Unreached);
        w.Organizations[id]=original with {LeaderId=newcomer};
        Assert.Equal(1,sim.GateReaders(id)!.Readers);
        w.Organizations[id]=original;
        w.Relationships.RemoveAll(r=>r.From==newcomer || r.To==newcomer);
        w.Relationships.Add(new(newcomer,voters[0],5,0,false));
        Assert.Equal(0,sim.GateReaders(id)!.Contacts);
        w.Relationships[^1]=w.Relationships[^1] with {IsKnown=true};
        Assert.Equal(1,sim.GateReaders(id)!.Contacts);
        w.Relationships.Add(new(voters[0],newcomer,-5,0,true));
        var quoted=sim.GateReaders(id)!;
        Assert.NotNull(quoted.Offer);
        w.Relationships.Add(new(newcomer,voters[1],-1,0,true));
        Assert.Null(sim.GateReaders(id)!.Offer);
        Assert.Throws<InvalidOperationException>(()=>sim.ReadGateRuling(quoted));
        Assert.Equal(original.Cash,w.Organizations[id].Cash);
        Assert.DoesNotContain(w.History,h=>h.Type==GateDiscussion.Type);
    }

    [Theory]
    [InlineData(true,false)]
    [InlineData(false,false)]
    [InlineData(true,true)]
    public void GateDiscussion_OnlyARealSharedReadingCounts(bool read,bool leaves)
    {
        var w=BeforeSecondDecision();
        var id=w.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(w);
        var date=w.ClubTransitions.Single().AccessReviews!.First().Decision!.RevisitOn!.Value.AddDays(AccessInquiry.CommentDays);
        sim.AdvanceTo(date.AddDays(-1));
        Assert.Null(sim.GateReaders(id));
        if(read && !leaves) SavePriorities(w,"hearing-open");
        sim.AdvanceTo(date);
        var policy=w.ClubTransitions.Single();
        var ruling=policy.AccessReviews!.Last().Decision!;
        Assert.Null(sim.GateReaders(id)!.Offer);
        var witness=Assert.Single(w.MatchdayPlans.First(p=>p.OrganizationId==id &&
            p.FixtureId==policy.Boycotts[0].FixtureId).Outcome!.Attendees);
        sim.ChangeMembershipStatus(id,witness,MembershipStatus.FormerMember);
        var newcomer=SupporterIntake.CharacterIdFor(2027,1);
        sim.RecruitMember(id,newcomer);
        var room=sim.GateReaders(id)!;
        Console.WriteLine($"GATE direct={room.Witnesses} readers={room.Readers} contacts={room.Contacts} unknown={room.Unreached} new={room.LaterIntake}");
        Assert.Equal(2,room.Witnesses);
        Assert.Equal(1,room.LaterIntake);
        Assert.Equal(3,room.Witnesses+room.Readers+room.Contacts+room.Unreached);
        Assert.NotNull(room.Offer);
        var before=w.Organizations[id].Cash;
        if(!leaves && read) SavePriorities(w,"hearing-published");
        if(read)
        {
            var night=sim.ReadGateRuling(room);
            Assert.Throws<InvalidOperationException>(()=>sim.ReadGateRuling(room));
            var proof=sim.GateReaders(id)!.Receipt!;
            Assert.Null(sim.PublishedNewsItem(id,proof.Id));
            Assert.NotNull(sim.PublishedNewsItem(id,room.Ruling));
            Assert.Equal(35m,night.Cost);
            Assert.Equal(before-35,w.Organizations[id].Cash);
            WithSave(path=>
            {
                var store=new JsonCampaignStore();
                store.Save(w,path,compress:false);
                var text=File.ReadAllText(path);
                foreach(var field in new[]{"FormatVersion","RestrictedTo","RelatedEntityIds","Date"})
                {
                    var doc=System.Text.Json.Nodes.JsonNode.Parse(text)!;
                    var record=doc["History"]!.AsArray().Single(n=>n!["Type"]!.GetValue<string>()==GateDiscussion.Type)!;
                    if(field=="FormatVersion") doc[field]=228;
                    if(field=="RestrictedTo") record[field]=null;
                    if(field=="RelatedEntityIds") record[field]![1]=Guid.Empty.ToString();
                    if(field=="Date") record[field]="2027-07-29";
                    File.WriteAllText(path,doc.ToJsonString());
                    Assert.Throws<InvalidDataException>(()=>store.Load(path));
                }
            });
            if(leaves) sim.ChangeMembershipStatus(id,newcomer,MembershipStatus.FormerMember);
            w=CoastsLoad(w);
            sim=CampaignSimulator.ForLivePilot(w);
            sim.AdvanceTo(night.EventDate);
            Assert.Equal(leaves ? 2 : 3,sim.GateReaders(id)!.Witnesses);
        }
        else sim.ScheduleCommunityEvent(id,CommunityEventKind.Culture,CommunityEventScale.Local,
            room.Offer!.Preview.Date,room.Offer!.Funding.FundId);
        sim.AdvanceTo(ruling.EffectiveOn);
        w=CoastsLoad(w);
        sim=CampaignSimulator.ForLivePilot(w);
        var income=w.Transactions.Where(t=>t.Category=="Membership dues" && t.Destination==id.Value.ToString() &&
            t.Date>date && t.Date<=ruling.EffectiveOn).Sum(t=>t.Amount);
        Assert.Equal(before-35+income,w.Organizations[id].Cash);
        Assert.Null(sim.GateReaders(id)!.Offer);
        Assert.Throws<InvalidOperationException>(()=>sim.ReadGateRuling(room));
        var reopening=sim.StandReturnAfterVote(id)!;
        if(leaves)
        {
            Assert.True(reopening.MissingContact);
            Assert.Null(reopening.Offer);
        }
        else
        {
            var follow=reopening.Offer!;
            sim.ArrangeReturnEvening(follow);
            sim.AdvanceTo(follow.Preview.Date);
        }
        Assert.Equal(read && !leaves ? 0 : 2,sim.StandReturnAfterVote(id)!.Waiting);
        var game=sim.UpcomingMatchdays(id).First(f=>f.HomeClubId==w.Organizations[id].ClubId &&
            f.Date>w.CurrentDate.AddDays(5) && f.Kind==FootballFixtureKind.Club);
        sim.ConfirmMatchdayPlan(id,game.Id,MatchdayPlanCatalog.HomeBanner);
        sim.AdvanceTo(game.Date);
        var loaded=CoastsLoad(w);
        Assert.Equal(leaves ? 0 : read ? 3 : 1,loaded.MatchdayPlans.Single(p=>p.FixtureId==game.Id && p.OrganizationId==id).Outcome!.Attendance);
    }
}
