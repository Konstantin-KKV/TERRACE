using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class GuestAdmissionTests
{
    private static DesignElement Cut(int row,int width=10) =>
        new(DesignElementKind.Cards,row,0,1,width,(DesignColour)row,DesignMaterial.Card)
        { LayerId = Guid.NewGuid() };

    [Fact]
    public void Rehearsal_distinguishes_vehicle_quota_and_waitlist_and_respects_release_after_load()
    {
        var (world, sim, a, b, match, _) = Start();
        Pay(world,sim,a,match);
        sim.SetPersonalMode(false);
        world.SelectOrganization(b);
        var sector = StandDesignCatalog.FindSector(StandDesignCatalog.LowerBlock)!;
        var layers = new[] { Cut(0),Cut(1),Cut(2) };
        var before = (world.History.Count,world.Transactions.Count,world.IdentifierSequence);
        var group = world.Organizations[b];
        var preview = Assert.Single(AwayRun.Options(sim,group,match),r=>r.Option==MatchdayPlanCatalog.AwayCharter);
        Assert.Equal(AwayRunStatus.Quote,preview.Status);
        Assert.Equal(8,preview.Seats);
        Assert.Equal(2,preview.Admission);
        Assert.Equal(2,preview.Hands);
        Assert.Equal(group.Cash-preview.Travel,preview.PrintBudget);
        var options = preview.Rehearse(sim,group,sector,layers,new HashSet<Guid>(),5);
        Assert.Equal((3,20,10),(options[0].Minimum,options[0].Full,options[0].Missing));
        var smaller = Assert.Single(options,r=>r.Option==RunOption.Reduced);
        Assert.Equal((2,20,40m),(smaller.Minimum,smaller.Full,smaller.Cost));
        Assert.Single(smaller.Layers,l=>l.Hidden);
        Assert.Equal(before,(world.History.Count,world.Transactions.Count,world.IdentifierSequence));

        var order = Pay(world,sim,b,match);
        var paid = Assert.Single(AwayRun.Options(sim,world.Organizations[b],match));
        Assert.Equal(AwayRunStatus.Booked,paid.Status);
        Assert.Equal(order.Id,paid.Booking);
        Assert.Equal(preview.PrintBudget,paid.PrintBudget);
        Assert.Equal(6,paid.Gate!.Waiting);
        Assert.Equal(2,paid.Hands);
        var loaded = Reload(world);
        var game = CampaignSimulator.ForLivePilot(loaded);
        Assert.Equal(paid,Assert.Single(AwayRun.Options(game,loaded.Organizations[b],match)));
        game.AdvanceTo(paid.Gate.Release);
        var extra = Assert.Single(AwayRun.Options(game,loaded.Organizations[b],match));
        Assert.Equal(3,extra.Hands);
        Assert.Equal(order.Id,extra.Booking);
        Assert.Equal(5,extra.Gate!.Waiting);
        var full = extra.Rehearse(game,loaded.Organizations[b],sector,layers,new HashSet<Guid>(),match.Date.DayNumber-loaded.CurrentDate.DayNumber);
        Assert.Equal(3,full[0].Hands);
        game.AdvanceTo(match.Date);
        Assert.Equal(extra.Hands,game.MatchdayPlanFor(b,match.Id)!.Outcome!.Attendees.Count);
    }

    [Fact]
    public void Rehearsal_blocks_sold_out_and_cancelled_trips_and_does_not_restore_returned_tickets()
    {
        var (world,sim,a,b,match,_) = Start(first:8);
        Pay(world,sim,a,match);
        sim.SetPersonalMode(false);
        world.SelectOrganization(b);
        var blocked = Assert.Single(AwayRun.Options(sim,world.Organizations[b],match));
        Assert.Equal(AwayRunStatus.Unavailable,blocked.Status);
        Assert.Equal(0,blocked.Admission);
        Assert.Equal(0,blocked.Hands);
        world.SelectOrganization(a);
        sim.CancelAwayTravel(a,match.Id);
        var cancelled = Assert.Single(AwayRun.Options(sim,world.Organizations[a],match));
        Assert.Equal(AwayRunStatus.Cancelled,cancelled.Status);
        Assert.Equal(0,cancelled.Hands);
        var study = Assert.Single(cancelled.Rehearse(sim,world.Organizations[a],StandDesignCatalog.PilotSectors[0],
            [Cut(0)],new HashSet<Guid>(),4));
        Assert.Equal((0,10,0),(study.Full,study.Missing,study.ProjectedQuality));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Rehearsal_recentres_the_complete_print_without_recutting_or_rewriting_editions(int sectorIndex)
    {
        var (world,sim,a,_,match,_) = Start();
        Pay(world,sim,a,match);
        var group = world.Organizations[a];
        var trip = Assert.Single(AwayRun.Options(sim,group,match));
        var sector = StandDesignCatalog.PilotSectors[sectorIndex];
        var draft = new[] { Cut(0,4),Cut(1,5),Cut(2) with { Hidden=true } };
        var fixedId = draft[0].LayerId!.Value;
        Assert.DoesNotContain(trip.Rehearse(sim,group,sector,draft,new HashSet<Guid>{fixedId},5),r=>r.Option==RunOption.Centred);
        var run = Assert.Single(trip.Rehearse(sim,group,sector,draft,new HashSet<Guid>(),5),r=>r.Option==RunOption.Centred);
        Assert.Equal(draft[2],run.Layers[2]);
        Assert.True(run.Layers[0].Column>0 && run.Layers[0].Row>0);
        Assert.Equal(run.Layers[0].Column,run.Layers[1].Column);
        Assert.Equal(1,run.Layers[1].Row-run.Layers[0].Row);
        for (int i=0;i<draft.Length;i++)
        {
            Assert.Equal(draft[i].LayerId,run.Layers[i].LayerId);
            var stock = StandPrintFormat.Workshop;
            Assert.Equal(stock.SizeOf(draft[i],sector.Columns,sector.Rows),stock.SizeOf(run.Layers[i],sector.Columns,sector.Rows));
        }
        Assert.Equal(18m,run.Cost);
        Assert.Empty(world.StandDesigns);
    }
}
