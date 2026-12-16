using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState ReturnCandidate(int seed,bool plan=true)
    {
        var world=CivicPilot.Create(seed,coast:CoastStart.Interrupted);
        var sim=CampaignSimulator.ForLivePilot(world);
        var pause=sim.ShareYard(world.SelectedOrganizationId!.Value,world.Interruption!);
        world.SelectOrganization(HarbourLease.Assembly);
        sim.AdvanceTo(pause.Release());
        if (plan) sim.ConfirmMatchdayPlan(HarbourLease.Assembly,InterruptedSeason.First,MatchdayPlanCatalog.HomeBanner);
        sim.AdvanceTo(HarbourReturn.Earliest(pause).AddDays(-1));
        Assert.Null(sim.HarbourOffer());
        sim.AdvanceTo(HarbourReturn.Earliest(pause));
        return CoastsLoad(world);
    }

    [Fact]
    public void ReturnCup_reopening_needs_a_current_mandate_a_paid_stand_and_a_separate_budget()
    {
        var empty=ReturnCandidate(15,false);
        Assert.Equal(ReturnBarrier.NoTurnout,new CampaignSimulator(empty).HarbourBarrier());
        var returned=0;
        var waiting=0;
        foreach (var seed in new[]{15,0,1,7,23,56,99,2026})
        {
            var world=ReturnCandidate(seed);
            var house=HarbourLease.Assembly;
            var prior=world.Fixtures.Where(f=>f.Id==InterruptedSeason.First || f.Id==InterruptedSeason.Second).ToArray();
            var sim=CampaignSimulator.ForLivePilot(world);
            var decision=sim.HarbourBarrier();
            var mandate=world.CivicOn(HarbourLease.Norhaven,world.CurrentDate)!;
            var before=world.Organizations[house].Cash;
            Console.WriteLine($"CUP_RETURN seed={seed} stability={mandate.Stability} cash={before} decision={decision}");
            if (!HarbourReturn.Cleared(mandate))
            {
                Assert.Equal(ReturnBarrier.UnderReview,decision);
                Assert.Null(sim.HarbourOffer());
                waiting++;
                continue;
            }
            Assert.Equal(ReturnBarrier.Ready,decision);
            var offer=sim.HarbourOffer()!;
            Assert.Throws<InvalidOperationException>(()=>sim.ReopenHarbour(offer with {Mandate=default}));
            var signed=sim.ReopenHarbour(offer);
            Assert.Equal(before-HarbourReturn.Cost,world.Organizations[house].Cash);
            Assert.Throws<InvalidOperationException>(()=>sim.ReopenHarbour(offer));
            Assert.Equal(InterruptedSeason.Unavailable,world.CoastProgramBlock(world.CurrentDate,world.CurrentDate.AddDays(20)));
            world=CoastsLoad(world);
            Assert.Equal(signed,world.Homecoming);
            Assert.Null(world.Organizations[house].Locality);
            Assert.Equal("Millhaven",world.Characters[PrintResidency.Guest].Locality);
            Assert.Equal(HarbourLease.Northport,world.Characters[PrintResidency.Guest].ClubAffinity);
            Assert.Equal(InterruptedSeason.Harbour,world.GroundIdOf(world.Fixtures.Single(f=>f.Id==HarbourReturn.Home)));
            sim=CampaignSimulator.ForLivePilot(world);
            sim.AdvanceTo(signed.FirstMatch());
            Assert.NotEqual(InterruptedSeason.Unavailable,world.CoastProgramBlock(world.CurrentDate,world.CurrentDate.AddDays(20)));
            Assert.NotNull(world.Fixtures.Single(f=>f.Id==HarbourReturn.Home).Result);
            Assert.Null(world.Fixtures.Single(f=>f.Id==HarbourReturn.Away).Result);
            sim.AdvanceTo(signed.Filed.AddDays(28));
            world=CoastsLoad(world);
            Assert.Equal(2,world.Seasons.Count(s=>s.CompetitionId==InterruptedSeason.Cup && s.IsComplete));
            Assert.All(prior,game=>Assert.Contains(game,world.Fixtures));
            returned++;
        }
        Assert.True(waiting>0 && returned>0);
    }

    [Fact]
    public void ReturnCup_unselected_council_uses_the_same_approval_and_never_awards_a_free_ground()
    {
        var restored=0;
        foreach (var seed in new[]{15,7,23,56,99,2026})
        {
            var world=CivicPilot.Create(seed,coast:CoastStart.Interrupted);
            var sim=CampaignSimulator.ForLivePilot(world);
            var pause=sim.ShareYard(world.SelectedOrganizationId!.Value,world.Interruption!);
            sim.AdvanceTo(pause.On.AddDays(105));
            var approval=HarbourReturn.Cleared(world.CivicOn(HarbourLease.Norhaven,world.CurrentDate)!);
            var turnout=HarbourReturn.EvidenceOfTurnout(world,world.CurrentDate)?.Outcome?.Attendees.Count??0;
            var balance=world.Organizations[HarbourLease.Assembly].Cash;
            Console.WriteLine($"CUP_COUNCIL seed={seed} approval={approval} turnout={turnout} cash={balance}");
            Assert.Null(sim.HarbourOffer());
            sim.AdvanceTo(pause.On.AddDays(106));
            var signed=world.Homecoming;
            world=CoastsLoad(world);
            if (signed==null)
            {
                Assert.DoesNotContain(world.Transactions,t=>t.Category==HarbourReturn.Account);
                continue;
            }
            Assert.True(approval && signed.ByCouncil && turnout>=2);
            Assert.Equal(balance-HarbourReturn.Cost,world.Organizations[HarbourLease.Assembly].Cash);
            Assert.Equal(signed,world.Homecoming);
            restored++;
        }
        Assert.True(restored>0);
    }

    [Fact]
    public void ReturnCup_rejects_rewritten_authority_money_and_ground()
    {
        var world=ReturnCandidate(15);
        var sim=CampaignSimulator.ForLivePilot(world);
        var entry=sim.ReopenHarbour(sim.HarbourOffer()!);
        sim.AdvanceTo(entry.Filed.AddDays(28));
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var contents=File.ReadAllText(path);
            Assert.Equal(entry,store.Load(path).Homecoming);
            foreach (var field in new[]{"Format","Lost","Civic","Turnout","Council","Receipt","Date","Duplicate","Charge","Ground","Score","Room"})
            {
                var j=JsonNode.Parse(contents)!;
                Assert.Equal(116,j["FormatVersion"]!.GetValue<int>());
                var item=j["Homecoming"]!;
                var payment=j["Transactions"]!.AsArray().Single(t=>t!["Category"]!.GetValue<string>()==HarbourReturn.Account)!;
                var fixture=j["Fixtures"]!.AsArray().Single(t=>t!["Id"]!.GetValue<string>()==HarbourReturn.Home.Value.ToString())!;
                switch (field)
                {
                    case "Format": j["FormatVersion"]=115; break;
                    case "Lost": j["Homecoming"]=null; break;
                    case "Civic": item["Mandate"]!["Value"]=Guid.Empty; break;
                    case "Turnout": item["Turnout"]!["Value"]=entry.Mandate.Value; break;
                    case "Council": item["ByCouncil"]=true; break;
                    case "Receipt": item["Transfer"]=Guid.Empty; break;
                    case "Date": item["Filed"]="2026-07-01"; break;
                    case "Duplicate": j["Transactions"]!.AsArray().Add(payment.DeepClone()); break;
                    case "Charge": payment["Amount"]=45; break;
                    case "Ground": fixture["VenueId"]=InterruptedSeason.Yard.Id.Value; break;
                    case "Score": fixture["Result"]!["HomeGoals"]=90; break;
                    case "Room": j["Organizations"]!.AsArray().Single(o=>o!["Id"]!.GetValue<string>()==
                        HarbourLease.Assembly.Value.ToString())!["Locality"]=InterruptedSeason.Town.Name; break;
                }
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReturnCup_two_generations_keep_both_original_scores_and_the_decision(bool apply)
    {
        var world=ReturnCandidate(15);
        var sim=CampaignSimulator.ForLivePilot(world);
        var prior=world.Fixtures.Where(f=>f.Id==InterruptedSeason.First || f.Id==InterruptedSeason.Second).ToArray();
        var original=world.Interruption!;
        var signed=apply ? sim.ReopenHarbour(sim.HarbourOffer()!) : null;
        foreach (var y in new[]{1,5,10,25,50})
        {
            sim.AdvanceTo(original.On.AddYears(y));
            world=CoastsLoad(world);
            Assert.Equal(signed,world.Homecoming);
            Assert.Equal(original,world.Interruption);
            Assert.Equal(apply?2:1,world.Seasons.Count(s=>s.CompetitionId==InterruptedSeason.Cup && s.IsComplete));
            Assert.All(prior,game=>Assert.Contains(game,world.Fixtures));
            var resident=world.Characters[PrintResidency.Guest];
            Assert.Equal(InterruptedSeason.Town.Name,resident.Locality);
            Assert.Equal(HarbourLease.Northport,resident.ClubAffinity);
            Assert.Equal((1,0),ResidenceRegister.Read(world).Changes(InterruptedSeason.Town.Id,original.On.Year));
            Assert.Equal(apply?1:0,world.Transactions.Count(t=>t.Category==HarbourReturn.Account));
            Assert.Contains(world.History,h=>h.Id==original.Notice);
            if (signed!=null) Assert.Contains(world.History,h=>h.Id==signed.Record);
            Console.WriteLine($"CUP_MEMORY filed={apply} years={y} age={resident.Age(world.CurrentDate)} home={world.Organizations[HarbourLease.Assembly].Locality??"Northport"} records={world.History.Count}");
            sim=CampaignSimulator.ForLivePilot(world);
        }
    }
}
