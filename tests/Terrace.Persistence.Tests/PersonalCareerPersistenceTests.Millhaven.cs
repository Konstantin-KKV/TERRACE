using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState ReadingTable(int letters)
    {
        var world=CivicPilot.Create(15,coast:CoastStart.Interrupted);
        var sim=CampaignSimulator.ForLivePilot(world);
        var pause=sim.ShareYard(world.SelectedOrganizationId!.Value,world.Interruption!);
        sim.AdvanceTo(pause.On.AddDays(42));
        var erik=PrintResidency.Guest;
        var parent=HarbourLease.Assembly;
        Assert.Null(sim.MillhavenEvening());
        world.SelectOrganization(parent);
        Assert.Null(sim.MillhavenOffer());
        for (int i=0;i<letters;i++)
        {
            var forecast=sim.MillhavenEvening()!;
            var balance=world.Organizations[parent].Cash;
            var night=sim.ScheduleCommunityEvent(parent,CommunityEventKind.Culture,CommunityEventScale.Local,forecast.Date,null);
            Assert.Equal(35m,night.Cost);
            Assert.Equal(balance-35m,world.Organizations[parent].Cash);
            Assert.Null(sim.MillhavenOffer());
            sim.AdvanceTo(night.EventDate);
            var offer=sim.MillhavenOffer()!;
            Assert.Equal(night.Id,offer.Evening);
            Assert.Throws<InvalidOperationException>(()=>sim.CirculateInMillhaven(offer with {Reader=erik}));
            var link=sim.CirculateInMillhaven(offer);
            Assert.Throws<InvalidOperationException>(()=>sim.CirculateInMillhaven(offer));
            Assert.Null(sim.MillhavenOffer());
            Assert.False(sim.CanProposeMillhaven());
            world=CoastsLoad(world);
            Assert.Contains(world.Relationships,r=>r.From==erik && r.To==link.Reader && r.Trust==0 && r.IsKnown);
            Assert.Contains(world.Relationships,r=>r.To==erik && r.From==link.Reader && r.Trust==0 && r.IsKnown);
            sim=CampaignSimulator.ForLivePilot(world);
        }
        sim.AdvanceTo(HarbourReturn.Earliest(pause));
        sim.ReopenHarbour(sim.HarbourOffer()!);
        Assert.Null(sim.MillhavenEvening());
        return CoastsLoad(world);
    }

    [Theory]
    [InlineData(0,BranchAutonomy.Supervised)]
    [InlineData(1,BranchAutonomy.Supervised)]
    [InlineData(2,BranchAutonomy.Supervised)]
    [InlineData(2,BranchAutonomy.SelfGoverning)]
    public void Millhaven_the_actual_branch_requires_two_distinct_culture_nights_and_remits_according_to_its_vote(int count,BranchAutonomy autonomy)
    {
        var world=ReadingTable(count);
        var sim=CampaignSimulator.ForLivePilot(world);
        var parent=HarbourLease.Assembly;
        var erik=PrintResidency.Guest;
        Assert.Equal(count,world.MillhavenLetters.Count);
        Assert.Equal(count==2,sim.CanProposeMillhaven());
        Assert.Equal(count+1,ResidenceRegister.Read(world).Residents[InterruptedSeason.Town.Id]);
        if (count<2)
        {
            Assert.Throws<InvalidOperationException>(()=>sim.FoundBranch(parent,MillhavenLetter.Site,erik,autonomy));
            return;
        }
        Assert.True(sim.FoundBranch(parent,MillhavenLetter.Site,erik,autonomy));
        Assert.False(sim.CanProposeMillhaven());
        world=CoastsLoad(world);
        var link=world.RegionalBranches.Single(b=>b.SiteId==MillhavenLetter.Site);
        var group=world.Organizations[link.BranchOrganizationId];
        Assert.Equal(3,group.Members.Count);
        Assert.Equal(erik,group.LeaderId);
        Assert.Equal(MembershipStatus.FormerMember,world.Organizations[parent].Members[erik]);
        Assert.Equal(HarbourLease.Northport,group.ClubId);
        Assert.Equal(0m,group.Cash);
        Assert.Equal(autonomy,link.Autonomy);
        world.SelectOrganization(group.Id);
        sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(new DateOnly(2026,11,1));
        world=CoastsLoad(world);
        var transfer=world.Transactions.Single(t=>t.Category==BranchPolicy.RemittanceCategory && t.Source==group.Id.Value.ToString() && t.Amount<0);
        Console.WriteLine($"MILL_BRANCH autonomy={autonomy} remitted={-transfer.Amount} cash={world.Organizations[group.Id].Cash}");
        Assert.Equal(autonomy==BranchAutonomy.Supervised ? -15m : -6m,transfer.Amount);
    }

    [Fact]
    public void Millhaven_receipts_do_not_transfer_across_editors_or_programmes()
    {
        var world=ReadingTable(2);
        var sim=CampaignSimulator.ForLivePilot(world);
        Assert.True(sim.FoundBranch(HarbourLease.Assembly,MillhavenLetter.Site,PrintResidency.Guest,BranchAutonomy.Supervised));
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var contents=File.ReadAllText(path);
            Assert.Equal(2,store.Load(path).MillhavenLetters.Count);
            foreach (var field in new[]{"Format","NoLetters","One","Date","Reader","Link","Event","Tie","Title","Filed","Vote","Branch"})
            {
                var j=JsonNode.Parse(contents)!;
                Assert.Equal(117,j["FormatVersion"]!.GetValue<int>());
                var letters=j["MillhavenLetters"]!.AsArray();
                var branch=j["RegionalBranches"]![0]!;
                var first=world.MillhavenLetters[0];
                var letter=j["History"]!.AsArray().Single(h=>h!["Id"]!.GetValue<string>()==first.Record.Value.ToString())!;
                switch (field)
                {
                    case "Format": j["FormatVersion"]=116; break;
                    case "NoLetters": j["MillhavenLetters"]=null; break;
                    case "One": letters.RemoveAt(1); break;
                    case "Date": letters[1]!["On"]="2026-07-01"; break;
                    case "Reader": letters[1]!["Reader"]!["Value"]=first.Reader.Value; break;
                    case "Link": letter["RelatedEntityIds"]![2]=Guid.Empty; break;
                    case "Event": letters[1]!["Evening"]!["Value"]=first.Evening.Value; break;
                    case "Tie": j["Relationships"]=new JsonArray(); break;
                    case "Title": letter["Description"]="anything"; break;
                    case "Filed": branch["FoundedOn"]="2026-07-01"; break;
                    case "Vote": branch["FoundingHistoryId"]=first.Record.Value; break;
                    case "Branch": branch["SiteId"]="kalinovka"; break;
                }
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }

    [Fact]
    public void Millhaven_an_unread_programme_expires_and_cannot_be_substituted_after_return()
    {
        var world=CivicPilot.Create(15,coast:CoastStart.Interrupted);
        world.SelectOrganization(HarbourLease.Assembly);
        var sim=CampaignSimulator.ForLivePilot(world);
        var forecast=sim.MillhavenEvening()!;
        sim.ScheduleCommunityEvent(HarbourLease.Assembly,CommunityEventKind.Culture,CommunityEventScale.Local,forecast.Date,null);
        sim.AdvanceTo(forecast.Date);
        var offer=sim.MillhavenOffer()!;
        sim.AdvanceTo(forecast.Date.AddDays(22));
        Assert.Null(sim.MillhavenOffer());
        Assert.Throws<InvalidOperationException>(()=>sim.CirculateInMillhaven(offer));
        Assert.Empty(CoastsLoad(world).MillhavenLetters);
    }
}
