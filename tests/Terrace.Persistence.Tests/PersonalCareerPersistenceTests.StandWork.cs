using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData("original",2,true)]
    [InlineData("joint",2,true)]
    [InlineData("joint",1,false)]
    [InlineData("ordinary",2,false)]
    [InlineData("short",2,false)]
    [InlineData("reserve",2,false)]
    public void Flag_notice_follows_actual_work_instead_of_head_count(string path,int lead,bool accepted)
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var host=world.SelectedOrganizationId!.Value;
        var guest=world.Organizations.Keys.Single(g=>g!=host);
        var sim=CampaignSimulator.ForLivePilot(world);
        var matches=sim.UpcomingMatchdays(host).Where(f=>f.HomeClubId==world.Organizations[host].ClubId).ToArray();
        var original=matches[0];
        var target=matches[path=="short"?2:1];
        const string flags=ChoreographyCatalog.CoordinatedFlags;
        if(path is "original" or "ordinary") sim.RecruitMember(host,Nikita);
        if(path=="original")
        {
            DesignElement[] layers=[
                new(DesignElementKind.FabricBanner,0,0,3,12,DesignColour.Red,DesignMaterial.HeavyFabric),
                new(DesignElementKind.Flags,3,0,1,4,DesignColour.White,DesignMaterial.Foil),
                new(DesignElementKind.Text,3,6,1,2,DesignColour.White,DesignMaterial.Cloth){Text="RS"}
            ];
            var draft=sim.SaveStandDesign(host,null,"Red cloth",StandDesignCatalog.LowerBlock,layers);
            sim.ConfirmChoreography(host,original.Id,StandDesignCatalog.LayoutIdFor(draft.Id,1));
            sim.ScheduleCommunityEvent(host,CommunityEventKind.Charity,CommunityEventScale.Local,
                original.Date.AddDays(-4),null);
        }
        else if(path=="ordinary")
        {
            sim.RecruitMember(host,new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000007")));
            sim.ConfirmChoreography(host,original.Id,flags);
        }
        else
            Assert.Equal(ProposalResponse.Accepted,sim.ProposeJointChoreography(host,original.Id,flags,guest).Response);
        sim.AdvanceTo(original.Date);
        if(path=="short")
        {
            sim.ConfirmChoreography(host,matches[1].Id,ChoreographyCatalog.CardStripes);
            sim.AdvanceTo(matches[1].Date);
        }
        sim.AdvanceTo(target.Date.AddDays(-lead));
        var work=StandWork.Before(world,host,guest,world.CurrentDate);
        Console.WriteLine($"FLAGS case={path} crew={work.LargestCrew} grade={work.BestQuality} partners={work.Partners} delivered={work.Completed}/{work.PaidDates} aid={work.Parcels} reserve={world.Organizations[guest].Cash}");
        if(path=="original")
        {
            Assert.True(work.BestQuality>=70);
            Assert.Equal(3,work.LargestCrew);
            Assert.True(work.Parcels>0);
            Assert.Equal(0,work.Partners);
        }
        if(path=="ordinary") Assert.True(work.LargestCrew>3);
        if(path=="short") Assert.True(work.RecentSetback);
        if(path=="reserve") world.Organizations[guest]=world.Organizations[guest] with {Cash=119};
        if(Environment.GetEnvironmentVariable("TERRACE_QA_FLAGS_OUT") is {Length:>0} folder && lead==2 && path!="reserve")
        {
            var file=Path.Combine(folder,path+".json");
            Assert.True(Path.IsPathFullyQualified(folder) && !File.Exists(file));
            new JsonCampaignStore().Save(world,file,compress:false);
        }
        var a=world.Organizations[host].Cash;
        var b=world.Organizations[guest].Cash;
        var count=world.Transactions.Count;
        var paper=sim.ProposeJointChoreography(host,target.Id,flags,guest);
        Assert.Equal(accepted ? ProposalResponse.Accepted : ProposalResponse.Declined,paper.Response);
        Assert.Equal(accepted ? 2 : 0,world.Transactions.Count-count);
        Assert.Equal(a-(accepted?40:0),world.Organizations[host].Cash);
        Assert.Equal(b-(accepted?20:0),world.Organizations[guest].Cash);
        if(!accepted)
        {
            Assert.Null(paper.Reference);
            if(path=="reserve") Assert.Contains("reserve",paper.DeclineReason);
            return;
        }
        Assert.NotNull(paper.Reference);
        Assert.Equal(work.Reference,paper.Reference);
        WithSave(file=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,file,compress:false);
            var baseline=File.ReadAllText(file);
            foreach(var field in new[]{"reference","remove","downgrade"})
            {
                var j=JsonNode.Parse(baseline)!;
                Assert.Equal(265,j["FormatVersion"]!.GetValue<int>());
                var record=j["ChoreographyProposals"]!.AsArray().Last()!;
                if(field=="reference") record["Reference"]!["Value"]=paper.HistoryId.Value;
                if(field=="remove") record["Reference"]=null;
                if(field=="downgrade") j["FormatVersion"]=264;
                File.WriteAllText(file,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(file));
            }
        });
        var later=CoastsLoad(world);
        var live=CampaignSimulator.ForLivePilot(later);
        live.AdvanceTo(target.Date);
        Assert.Equal(ChoreographyResult.Complete,live.ChoreographyFor(host,target.Id)!.Outcome!.Result);
        live.AdvanceTo(target.Date.AddYears(5));
        var end=CoastsLoad(later);
        Assert.Equal(work,StandWork.Before(end,host,guest,paper.ProposedOn));
        Assert.Null(StandWork.Before(end,host,guest,end.CurrentDate).Reference);
        Assert.Equal(paper.Reference,end.ChoreographyProposals.Single(p=>p.Id==paper.Id).Reference);
    }
}
