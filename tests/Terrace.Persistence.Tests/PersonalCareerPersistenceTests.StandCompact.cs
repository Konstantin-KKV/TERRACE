using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static StandCompact Charter(int slot) => StandCompact.Charters.Values.Single(c=>c.Slot==slot);

    [Fact]
    public void Compact_closes_every_collective_order_but_preserves_private_admission_and_loyalty()
    {
        var c=Charter(301);
        var w=CircuitStarts.CreateCountry(CircuitStarts.Belarus,99,c.Group);
        var group=w.Organizations[c.Group];
        var sim=CampaignSimulator.ForLivePilot(w);
        var home=w.Fixtures.Where(f=>f.HomeClubId==group.ClubId).MinBy(f=>f.Date)!;
        var away=w.Fixtures.Where(f=>f.AwayClubId==group.ClubId).MinBy(f=>f.Date)!;
        var ledger=w.Transactions.Count;
        foreach(var fixture in new[]{home,away})
        {
            Assert.Empty(sim.ProjectedMatchdayMembers(c.Group,fixture.Id));
            var offers=sim.PreviewMatchdayOptions(c.Group,fixture.Id);
            Assert.NotEmpty(offers);
            foreach(var q in offers)
            {
                Assert.Equal(StandCompact.Blocked,q.UnavailableReason);
                Assert.Throws<InvalidOperationException>(()=>sim.ConfirmMatchdayPlan(c.Group,fixture.Id,q.Option.Id));
            }
        }
        var display=sim.PreviewChoreographyOptions(c.Group,home.Id).First(q=>q.PartnerId==null);
        Assert.Equal(StandCompact.Blocked,display.UnavailableReason);
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmChoreography(c.Group,home.Id,display.Layout.Id));
        Assert.Equal(ledger,w.Transactions.Count);
        var actor=c.Founder(2);
        sim.BeginPersonalCareer(actor);
        var balance=w.PersonalBalance(actor);
        var price=Assert.Single(sim.PersonalTripOffers(home.Id));
        Assert.Null(price.UnavailableReason);
        sim.BookPersonalTrip(home.Id,price.Travel);
        Assert.Equal(balance-price.Cost,w.PersonalBalance(actor));
        Assert.Equal(group.Cash,w.Organizations[c.Group].Cash);
        w=CoastsLoad(w);
        CampaignSimulator.ForLivePilot(w).AdvanceTo(home.Date);
        w=CoastsLoad(w);
        Assert.Equal(PersonalTripResult.Attended,Assert.Single(w.Career!.Trips).Result);
        Assert.Equal(group.ClubId,w.Characters[actor].ClubAffinity);
        Assert.Equal(MembershipStatus.RegularMember,w.Organizations[c.Group].Members[actor]);
        Assert.DoesNotContain(w.MatchdayPlans,p=>p.OrganizationId==c.Group);
        Assert.True(w.CollectivePaused(c.Group));
        Assert.Contains(w.PassportStamps,p=>p.CharacterId==actor && p.FixtureId==home.Id);
    }

    private static WorldState CompactVote(WorldState world,StandMotion request)
    {
        var sim=CampaignSimulator.ForLivePilot(world);
        var g=world.SelectedOrganizationId!.Value;
        var proposal=sim.NextStandEvening(g)!;
        var balance=world.Organizations[g].Cash;
        var evening=sim.ScheduleCommunityEvent(g,CommunityEventKind.Culture,CommunityEventScale.Local,proposal.Date,null);
        Assert.Equal(balance-35m,world.Organizations[g].Cash);
        sim.AdvanceTo(evening.EventDate.AddDays(13));
        Assert.Throws<InvalidOperationException>(()=>sim.ReviewStand(g,request));
        world=CoastsLoad(world);
        sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(evening.EventDate.AddDays(14));
        var vote=sim.ReviewStand(g,request);
        Assert.Equal(evening.Id,vote.Source);
        Assert.Throws<InvalidOperationException>(()=>sim.ReviewStand(g,request));
        return CoastsLoad(world);
    }

    [Fact]
    public void Compact_archive_then_two_separate_volunteer_meetings_reopen_only_the_willing()
    {
        var c=Charter(301);
        var w=CircuitStarts.CreateCountry(CircuitStarts.Belarus,99,c.Group);
        w=CompactVote(w,StandMotion.Archive);
        Assert.Equal(StandPosition.Boycotting,w.Compact(c.Group)!.Result);
        w=CompactVote(w,StandMotion.Volunteers);
        Assert.Equal(StandPosition.Recovering,w.Compact(c.Group)!.Result);
        Assert.True(w.CollectivePaused(c.Group));
        w=CompactVote(w,StandMotion.Volunteers);
        var result=w.Compact(c.Group)!;
        Assert.Equal(StandPosition.Active,result.Result);
        Assert.Equal(3,result.For);
        Assert.Equal(1,result.Against);
        var sim=CampaignSimulator.ForLivePilot(w);
        var home=sim.UpcomingMatchdays(c.Group).First(f=>f.HomeClubId==w.Organizations[c.Group].ClubId && f.Date>w.CurrentDate.AddDays(1));
        var order=sim.ConfirmMatchdayPlan(c.Group,home.Id,MatchdayPlanCatalog.HomeBanner);
        sim.AdvanceTo(home.Date);
        w=CoastsLoad(w);
        var outcome=w.MatchdayPlans.Single(p=>p.Id==order.Id).Outcome!;
        Assert.Equal(3,outcome.Attendance);
        Assert.DoesNotContain(c.Founder(0),outcome.Attendees);
        Assert.Equal(3,outcome.EligibleRoster);
        Assert.All(w.CommunityEvents.Where(e=>e.OrganizationId==c.Group),e=>Assert.Contains(c.Founder(0),e.Outcome!.Participants));
        Assert.True(WorldState.IsCurrentMember(w.Organizations[c.Group].Members[c.Founder(0)]));
    }

    [Theory]
    [InlineData(7,StandPosition.Boycotting)]
    [InlineData(99,StandPosition.Active)]
    [InlineData(2026,StandPosition.Boycotting)]
    public void Compact_autonomous_persistence_dissent_and_annual_review(int seed,StandPosition first)
    {
        var w=CircuitStarts.CreateCountry(CircuitStarts.Belarus,seed,Charter(304).Group);
        var g=Charter(301).Group;
        var opposed=Charter(309).Group;
        var sim=CampaignSimulator.ForLivePilot(w);
        sim.AdvanceTo(new DateOnly(2026,12,10));
        w=CoastsLoad(w);
        Assert.Equal(first,w.Compact(g)!.Result);
        Assert.Equal(StandPosition.Boycotting,w.Compact(opposed)!.Result);
        Assert.Equal(StandPosition.Dormant,w.Compact(Charter(308).Group)!.Result);
        Assert.DoesNotContain(w.MatchdayPlans,p=>p.OrganizationId==opposed);
        Assert.False(w.TakesGroupPlace(Charter(304).Group,Charter(304).Founder(2)));
        Assert.True(w.TakesGroupPlace(Charter(304).Group,Charter(304).Founder(0)));
        Assert.True(w.StandMinutes.Count(e=>e.Group==g)>=3);
        CampaignSimulator.ForLivePilot(w).AdvanceTo(new DateOnly(2027,12,10));
        w=CoastsLoad(w);
        Assert.Equal(StandPosition.Active,w.Compact(g)!.Result);
        Assert.False(w.Compact(g)!.Restricted);
        Assert.Equal(StandPosition.Boycotting,w.Compact(opposed)!.Result);
        Assert.DoesNotContain(w.MatchdayPlans,p=>p.OrganizationId==opposed);
    }

    [Fact]
    public void Compact_previous_edition_has_no_retroactive_mandate()
    {
        var g=Charter(301).Group;
        var w=CircuitStarts.CreateCountry(CircuitStarts.Belarus,99,g);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var prior=JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            prior["FormatVersion"]=44;
            prior.Remove("StandMinutes");
            var list=prior["History"]!.AsArray();
            foreach(var paper in list.Where(h=>h!["Type"]!.GetValue<string>()==StandMinute.Record).ToList()) list.Remove(paper);
            File.WriteAllText(path,prior.ToJsonString());
            var old=store.Load(path);
            Assert.Null(old.Compact(g));
            var sim=CampaignSimulator.ForLivePilot(old);
            var fixture=sim.UpcomingMatchdays(g).First(f=>f.HomeClubId==old.Organizations[g].ClubId);
            sim.ConfirmMatchdayPlan(g,fixture.Id,MatchdayPlanCatalog.HomeBanner);
            sim.AdvanceTo(fixture.Date);
            old=CoastsLoad(old);
            Assert.Null(old.Compact(g));
            Assert.Equal(4,old.MatchdayPlans.Single(p=>p.OrganizationId==g).Outcome!.Attendance);
        });
    }

    [Fact]
    public void Compact_review_requires_time_a_treasury_and_confidence_and_lapses_without_a_motion()
    {
        var g=Charter(301).Group;
        var w=CircuitStarts.CreateCountry(CircuitStarts.Belarus,99,g);
        var sim=CampaignSimulator.ForLivePilot(w);
        var proposal=sim.NextStandEvening(g)!;
        sim.ScheduleCommunityEvent(g,CommunityEventKind.Culture,CommunityEventScale.Local,proposal.Date,null);
        sim.AdvanceTo(proposal.Date.AddDays(42));
        var group=w.Organizations[g];
        Assert.NotNull(sim.PreviewStandReview(g,StandMotion.Volunteers));
        foreach(var changed in new[]{group with {LeadershipConfidence=39},group with {Cash=59m},group with {LeaderId=null}})
        {
            w.Organizations[g]=changed;
            Assert.Null(sim.PreviewStandReview(g,StandMotion.Volunteers));
            Assert.NotNull(sim.PreviewStandReview(g,StandMotion.Archive));
        }
        w.Organizations[g]=group;
        sim.AdvanceTo(proposal.Date.AddDays(43));
        Assert.Null(sim.PreviewStandReview(g,StandMotion.Volunteers));
        Assert.NotNull(sim.NextStandEvening(g));
        Assert.Equal(StandPosition.Boycotting,CoastsLoad(w).Compact(g)!.Result);
    }

    [Fact]
    public void Compact_minutes_reject_substitution_visibility_and_duplicate_votes()
    {
        var world=CompactVote(CircuitStarts.CreateCountry(CircuitStarts.Belarus,99,Charter(301).Group),StandMotion.Volunteers);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var original=File.ReadAllText(path);
            foreach(var edit in new Action<JsonObject>[]
            {
                j=>j["FormatVersion"]=119,
                j=>j.Remove("StandMinutes"),
                j=>j["StandMinutes"]![0]!["On"]="2026-01-02",
                j=>j["StandMinutes"]![0]!["Result"]=j["StandMinutes"]![3]!["Result"]!.DeepClone(),
                j=>j["StandMinutes"]!.AsArray().Last()!["For"]=4,
                j=>j["StandMinutes"]!.AsArray().Last()!["Source"]=null,
                j=>j["StandMinutes"]!.AsArray().Last()!["Restricted"]=true,
                j=>j["StandMinutes"]!.AsArray().Add(j["StandMinutes"]!.AsArray().Last()!.DeepClone()),
                j=>j["History"]!.AsArray().First(h=>h!["Type"]!.GetValue<string>()==StandMinute.Record)!["RestrictedTo"]=null
            })
            {
                var j=JsonNode.Parse(original)!.AsObject();
                Assert.Equal(120,j["FormatVersion"]!.GetValue<int>());
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
