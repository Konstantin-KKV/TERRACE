using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Play,HarbourLease File) NorthportStart(int seed=99,int party=2,bool cancel=false)
    {
        var world=CampaignFactory.CreateNewCampaign(seed);
        var visitor=world.SelectedOrganizationId!.Value;
        var sim=new CampaignSimulator(world);
        Assert.Null(sim.NorthportReview(visitor));
        if (party==3) sim.RecruitMember(visitor,Nikita);
        var visit=sim.ArrangeInternationalProgram(visitor,InternationalProgramKind.VisitAbroad);
        var proposal=sim.NorthportReview(visitor)!;
        Assert.NotNull(proposal);
        var file=sim.FollowNorthport(proposal);
        Assert.Throws<InvalidOperationException>(()=>sim.FollowNorthport(proposal));
        Assert.False(sim.CanFundLease(file));
        Assert.Null(sim.NorthportReview(visitor));
        if (party>0) sim.ConfirmMatchdayPlan(visitor,visit.FixtureId,MatchdayPlanCatalog.InternationalRail);
        if (cancel) sim.CancelAwayTravel(visitor,visit.FixtureId);
        return (world,sim,file);
    }

    [Theory]
    [InlineData(0,false,false)]
    [InlineData(0,false,true)]
    [InlineData(2,true,false)]
    [InlineData(2,false,false)]
    [InlineData(2,false,true)]
    [InlineData(3,false,false)]
    public void HarbourLease_matches_actual_paid_attendance_settles_once_and_keeps_both_groups(int party,bool withdrawn,bool rescue)
    {
        var (world,_,file)=NorthportStart(party:party,cancel:withdrawn);
        var active=CivicSave(world);
        var play=new CampaignSimulator(active);
        var visitor=file.Visitor;
        var club=file.Club;
        Assert.Equal(CampaignSimulator.LeasePending,play.PreviewInternationalProgram(visitor,InternationalProgramKind.HostExchange).UnavailableReason);
        Assert.Throws<InvalidOperationException>(()=>play.ArrangeInternationalProgram(visitor,InternationalProgramKind.HostExchange));
        play.AdvanceTo(file.Match);
        var bill=active.NorthportLease!;
        var actual=withdrawn ? 0 : party;
        Assert.Equal(actual,bill.Assessment!.Attended);
        Assert.Equal(60-20*actual,bill.Gap());
        Assert.False(play.CanFundLease(file));
        var after=CivicSave(active);
        var decision=new CampaignSimulator(after);
        var entries=after.Transactions.Count;
        var opening=after.Organizations[visitor].Cash;
        var assembly=after.Organizations[file.Host];
        var prior=after.Fixtures.Single(f=>f.Id==file.Fixture);
        var archive=after.History.Select(h=>h.Id).ToArray();
        Assert.Equal(party<3,decision.CanFundLease(bill));
        Assert.False(after.ClubDissolved(club,bill.Match));
        if (rescue)
        {
            var paid=decision.CoverNorthport(bill);
            Assert.Equal(opening-bill.Gap(),after.Organizations[visitor].Cash);
            Assert.Equal(assembly.Cash,after.Organizations[file.Host].Cash);
            Assert.Throws<InvalidOperationException>(()=>decision.CoverNorthport(bill));
            Assert.Equal(entries+1,after.Transactions.Count);
            var transaction=Assert.Single(after.Transactions,t=>t.Id==paid.Grant!.Payment);
            Assert.Equal(-bill.Gap(),transaction.Amount);
            Assert.Equal(club.Value.ToString(),transaction.Destination);
        }
        else if (party==3) Assert.Throws<InvalidOperationException>(()=>decision.CoverNorthport(bill));
        decision.AdvanceTo(file.Hearing().AddDays(-1));
        Assert.Null(after.NorthportLease!.Ruling);
        var before=CivicSave(after);
        var sim=new CampaignSimulator(before);
        sim.AdvanceTo(file.Hearing());
        var closed=!(rescue || actual==3);
        var restored=CivicSave(before);
        var replay=new CampaignSimulator(restored);
        var record=restored.NorthportLease!.Ruling!;
        Assert.Equal(!closed,record.Renewed);
        Assert.Equal(closed,restored.ClubDissolved(club,file.Hearing()));
        Assert.False(restored.ClubDissolved(club,file.Hearing().AddDays(-1)));
        Assert.Equal(closed,restored.ClubCompetitionSuspended(club,file.Hearing()));
        Assert.False(restored.ClubDissolved(restored.Organizations[visitor].ClubId,file.Hearing()));
        Assert.False(replay.CanFundLease(bill));
        Assert.Equal(prior,restored.Fixtures.Single(f=>f.Id==file.Fixture));
        Assert.Equal(archive,restored.History.Take(archive.Length).Select(h=>h.Id));
        Assert.Equal(club,restored.Organizations[assembly.Id].ClubId);
        Assert.Equal(assembly.Members,restored.Organizations[assembly.Id].Members);
        Assert.Equal(closed ? HarbourLease.Closed : HarbourLease.Extended,replay.PublishedNewsItem(visitor,record.Id)!.Type);
        var option=replay.PreviewInternationalProgram(visitor,InternationalProgramKind.HostExchange);
        Assert.Equal(closed ? CampaignSimulator.LeaseLost : null,option.UnavailableReason);
        if (closed) Assert.Throws<InvalidOperationException>(()=>replay.ArrangeInternationalProgram(visitor,InternationalProgramKind.HostExchange));
        else replay.ArrangeInternationalProgram(visitor,InternationalProgramKind.HostExchange);
        Assert.Null(replay.PreviewInternationalProgram(visitor,InternationalProgramKind.NationalMatch).UnavailableReason);
        replay.AdvanceTo(file.Hearing().AddDays(40));
        var late=CivicSave(restored);
        Assert.Equal(record,late.NorthportLease!.Ruling);
        Assert.Equal(rescue ? 1 : 0,late.Transactions.Count(t=>t.Category==HarbourLease.Purpose));
        Assert.Equal(closed ? 1 : 2,late.Fixtures.Count(f=>f.HomeClubId==club || f.AwayClubId==club));
        Console.WriteLine($"FIELD_MATCH party={party} actual={actual} cancel={withdrawn} aid={(rescue ? bill.Gap() : 0)} missing={bill.Gap()} closed={closed}");
    }

    [Fact]
    public void HarbourLease_is_opt_in_and_rejects_an_existing_second_fixture()
    {
        var world=CampaignFactory.CreateNewCampaign();
        var sim=new CampaignSimulator(world);
        var group=world.SelectedOrganizationId!.Value;
        var visit=sim.ArrangeInternationalProgram(group,InternationalProgramKind.VisitAbroad);
        var offer=sim.NorthportReview(group)!;
        Assert.NotNull(offer);
        sim.ArrangeInternationalProgram(group,InternationalProgramKind.HostExchange);
        Assert.Null(sim.NorthportReview(group));
        Assert.Throws<InvalidOperationException>(()=>sim.FollowNorthport(offer));
        sim.AdvanceTo(offer.Hearing());
        var restored=CivicSave(world);
        Assert.Null(restored.NorthportLease);
        Assert.Equal(2,restored.InternationalPrograms.Count(p=>p.Outcome!=null));
        Assert.Empty(restored.History.Where(h=>HarbourLease.IsRecord(h.Type)));
    }

    [Fact]
    public void HarbourLease_rejects_forged_grants_and_rulings_even_when_the_visitor_has_spent_money()
    {
        var (world,sim,file)=NorthportStart();
        sim.AdvanceTo(file.Match);
        sim.CoverNorthport(world.NorthportLease!);
        sim.AdvanceTo(file.Hearing());
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var original=File.ReadAllText(path);
            foreach (var field in new[]{"Format","Visit","Match","Amount","Ground","Loss","Party","Credit","Club","Opening","Removed"})
            {
                var j=JsonNode.Parse(original)!;
                Assert.Equal(111,j["FormatVersion"]!.GetValue<int>());
                var lease=j["NorthportLease"]!;
                switch (field)
                {
                    case "Format":j["FormatVersion"]=110;break;
                    case "Visit":lease["Visit"]!["Value"]=file.Fixture.Value;break;
                    case "Match":lease["Match"]=file.Hearing().ToString("yyyy-MM-dd");break;
                    case "Ground":lease["Ground"]!["Value"]=file.Visitor.Value;break;
                    case "Club":lease["Club"]!["Value"]=file.Visitor.Value;break;
                    case "Amount":j["Transactions"]!.AsArray().Single(t=>t!["Category"]!.GetValue<string>()==HarbourLease.Purpose)!["Amount"]=-1;break;
                    case "Credit":lease["Grant"]=null;break;
                    case "Loss":lease["Ruling"]!["Renewed"]=false;break;
                    case "Party":lease["Assessment"]!["Attended"]=3;break;
                    case "Opening":lease["Opening"]!["Value"]=file.Fixture.Value;break;
                    default:j["NorthportLease"]=null;break;
                }
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
