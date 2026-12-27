using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class TravelMandateTests
{
    [Theory]
    [InlineData(false,CommunityEventKind.Culture,false)]
    [InlineData(false,CommunityEventKind.Charity,false)]
    [InlineData(true,CommunityEventKind.Tournament,false)]
    [InlineData(false,CommunityEventKind.Charity,true)]
    public void Programme_return_gives_the_floor_to_the_host_who_earned_it(bool cup,CommunityEventKind kind,bool absent)
    {
        var world=Start(endorse:cup);
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(new DateOnly(2036,1,7));
        var source=Assert.Single(world.History.Where(h=>h.Type==CommunityHosting.Learned));
        sim.SetPersonalMode(false);
        world.SelectOrganization(North);
        var on=world.CurrentDate.AddDays(4);
        var quote=sim.PreviewCommunityEvent(North,kind,CommunityEventScale.Local,on);
        var pair=quote.Voices!;
        Assert.NotNull(pair);
        Assert.Equal(source.Id,pair.Lesson);
        Assert.Equal(cup?CommunityEventKind.Tournament:CommunityEventKind.Charity,pair.Learned);
        Assert.Equal(kind==CommunityEventKind.Culture?pair.Regular:pair.NewHost,pair.Lead(kind));
        // Equal birthdays do not merge two different histories.
        var original=world.Characters[pair.NewHost];
        world.Characters[pair.NewHost]=original with {BirthDate=world.Characters[pair.Regular].BirthDate};
        Assert.Equal(pair,sim.PreviewCommunityEvent(North,kind,CommunityEventScale.Local,on).Voices);
        world.Characters[pair.NewHost]=original;
        Console.WriteLine($"VOICES {kind} {world.Characters[pair.NewHost].Name} + {world.Characters[pair.Regular].Name} cash={world.Organizations[North].Cash} required={quote.Required} present={quote.ExpectedParticipants}");
        if(!absent && Environment.GetEnvironmentVariable("TERRACE_QA_VOICES_OUT") is {Length:>0} folder)
        {
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder));
            var path=Path.Combine(folder,kind+".json.gz");
            Assert.False(File.Exists(path));
            new JsonCampaignStore().Save(world,path,compress:true);
        }
        var scheduled=sim.ScheduleCommunityEvent(North,kind,CommunityEventScale.Local,on,null);
        Assert.Single(world.History.Where(h=>h.Id==pair.Entry(scheduled,false).Id));
        Assert.Null(sim.PreviewCommunityEvent(North,kind,CommunityEventScale.Local,on.AddDays(2)).Voices);
        world=Reload(world);
        if(absent) world.Organizations[North].Members[pair.NewHost]=MembershipStatus.InactiveMember;
        int Trust()=>world.Relationships.FirstOrDefault(e=>e.From==pair.Partner(kind) && e.To==pair.Lead(kind))?.Trust??0;
        var before=Trust();
        CampaignSimulator.ForLivePilot(world).AdvanceTo(on);
        var finished=world.CommunityEvents.Single(e=>e.Id==scheduled.Id);
        Assert.Equal(!absent,pair.Completed(finished));
        var receipt=Assert.Single(world.History.Where(h=>h.Id==pair.Entry(finished,true).Id));
        Assert.Equal(absent?ProgrammeReturn.Missed:ProgrammeReturn.Met,receipt.Type);
        Assert.Equal(absent?before:Math.Min(100,before+2),Trust());
        Assert.Single(world.Transactions.Where(t=>t.Id==scheduled.TransactionId && t.Amount==-quote.Cost));
        Assert.Throws<InvalidDataException>(()=>Reload(world,data=>
            data["History"]!.AsArray().Single(h=>h!["Id"]!.GetValue<Guid>()==receipt.Id.Value)!["RelatedEntityIds"]![3]=Guid.NewGuid()));
        Assert.Contains(Reload(world).History,e=>e.Id==receipt.Id);
    }

    [Theory]
    [InlineData(true,false)]
    [InlineData(true,true)]
    [InlineData(false,false)]
    [InlineData(false,true)]
    public void Programme_return_autonomous_choice_respects_the_shared_journey_and_cash_reserves(bool cup,bool funded)
    {
        var world=Start(endorse:cup);
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(new DateOnly(2036,9,17));
        // Matched test control only. At the original balance the drive and
        // cup would both invade the protected travel and dues reserve.
        if(funded)
        {
            var group=world.Organizations[North];
            world.Organizations[North]=group with {Cash=group.Cash+65m};
        }
        sim.AdvanceTo(new DateOnly(2036,10,1));
        var record=Assert.Single(world.History.Where(h=>h.Type==ProgrammeReturn.Chosen));
        var item=world.CommunityEvents.Single(e=>e.Id.Value==record.RelatedEntityIds.ElementAt(1));
        var duo=ProgrammeReturn.For(world,North,item.ScheduledOn,item.Id)!;
        Assert.NotNull(duo);
        Console.WriteLine($"RETURN {item.Kind} learned={duo.Learned} journey={duo.ReturnTrip!=null} present={duo.Completed(item)}");
        Assert.NotNull(duo.ReturnTrip);
        Assert.Equal(funded?duo.Learned:CommunityEventKind.Culture,item.Kind);
        Assert.Single(world.Transactions.Where(t=>t.Id==item.TransactionId && t.Amount==-item.Cost));
        Assert.Contains(Reload(world).History,h=>h.Id==duo.Entry(item,true).Id);
    }
}
