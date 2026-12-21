using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Headquarters_case_requires_real_shelving_and_an_exclusive_checked_accession()
    {
        var (world,sim,ticket,group) = MemberTicket();
        var other = world.Organizations.Keys.First(id => id != group);
        Assert.Contains(sim.PrivateCollection(),c=>c.Kind==CollectionType.Ticket && c.Serial==ticket.Id);
        var gift = sim.DonateTicket(ticket.Id,group);
        Assert.DoesNotContain(sim.PrivateCollection(),c=>c.Serial==ticket.Id);
        Assert.Empty(sim.GroupCollection(group));
        Assert.Empty(sim.MuseumMovement(group,ticket.Id));
        Assert.Equal(CaseBlock.Authority,sim.HeadquartersCaseBlock(group,ticket.Id));
        sim.SetPersonalMode(false);
        Assert.Equal(CaseBlock.Informal,sim.HeadquartersCaseBlock(group,ticket.Id));
        var lease = sim.RentHeadquartersRoom(group).Decision;
        Assert.Equal(CaseBlock.Unfitted,sim.HeadquartersCaseBlock(group,ticket.Id));
        var work = sim.FitOutHeadquartersRoom(group).Project;
        Assert.Equal(CaseBlock.Work,sim.HeadquartersCaseBlock(group,ticket.Id));
        Assert.Throws<InvalidOperationException>(() => sim.PlaceInHeadquarters(group,ticket.Id,lease.Id));
        sim.AdvanceTo(work.ReadyOn);
        var payments = world.Transactions.ToArray();
        var sequence = world.IdentifierSequence;
        Assert.Equal(CaseBlock.Object,sim.HeadquartersCaseBlock(group,Guid.Empty));
        Assert.Throws<InvalidOperationException>(() => sim.PlaceInHeadquarters(group,ticket.Id,default));
        Assert.Throws<InvalidOperationException>(() => sim.PlaceInHeadquarters(other,ticket.Id,lease.Id));
        Assert.Equal(sequence,world.IdentifierSequence);
        sim.OpenMuseumExhibition(group,[ticket.Id]);
        Assert.Equal(CaseBlock.Displayed,sim.HeadquartersCaseBlock(group,ticket.Id));
        Assert.Throws<InvalidOperationException>(() => sim.PlaceInHeadquarters(group,ticket.Id,lease.Id));
        sim.CloseMuseumExhibition(group,Assert.Single(sim.MuseumExhibitionsOf(group)).Id);
        var placement = sim.PlaceInHeadquarters(group,ticket.Id,lease.Id);
        Assert.Equal(gift.Accession,placement.Acquisition);
        Assert.Equal(placement,sim.CurrentHeadquartersCase(group));
        var trail = sim.MuseumMovement(group,ticket.Id);
        Assert.Equal(new[]{CollectionMove.Received,CollectionMove.Exhibition,CollectionMove.ShowClosed,CollectionMove.Headquarters},
            trail.Select(t=>t.Action).ToArray());
        Assert.Equal(gift.Accession,trail[0].Source);
        Assert.Equal(placement.Record,trail[^1].Source);
        Assert.DoesNotContain(trail,t=>t.Source==gift.Receipt);
        Assert.Single(trail.Skip(1).Select(t=>t.Date).Distinct());
        Assert.Null(sim.HistoryTextFor(placement.Record,other));
        Assert.Equal(CaseBlock.Occupied,sim.HeadquartersCaseBlock(group,ticket.Id));
        Assert.Throws<InvalidOperationException>(() => sim.OpenMuseumExhibition(group,[ticket.Id]));
        Assert.Throws<InvalidOperationException>(() => sim.PlaceInHeadquarters(group,ticket.Id,lease.Id));
        Assert.Throws<InvalidOperationException>(() => sim.ReturnToMuseumStorage(group,default));
        sim.SetPersonalMode(true);
        Assert.Null(sim.CurrentHeadquartersCase(group));
        Assert.Throws<InvalidOperationException>(() => sim.ReturnToMuseumStorage(group,placement.Record));
        sim.SetPersonalMode(false);
        world.SelectOrganization(other);
        Assert.Empty(sim.MuseumMovement(group,ticket.Id));
        Assert.Empty(sim.MuseumMovement(other,ticket.Id));
        Assert.Null(sim.CurrentHeadquartersCase(group));
        Assert.Equal(CaseBlock.Object,sim.HeadquartersCaseBlock(other,ticket.Id));
        Assert.Throws<InvalidOperationException>(() => sim.ReturnToMuseumStorage(group,placement.Record));
        world.SelectOrganization(group);
        Assert.Equal(payments,world.Transactions);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,compress:true);
            var active = store.Load(path);
            var run = CampaignSimulator.ForLivePilot(active);
            Assert.Equal(placement,run.CurrentHeadquartersCase(group));
            run.ReturnToMuseumStorage(group,placement.Record);
            Assert.Null(run.CurrentHeadquartersCase(group));
            Assert.Throws<InvalidOperationException>(() => run.ReturnToMuseumStorage(group,placement.Record));
            run.OpenMuseumExhibition(group,[ticket.Id]);
            var filed=run.MuseumMovement(group,ticket.Id);
            Assert.Equal(6,filed.Count);
            var copy=Assert.Single(run.GroupCollection(group),m=>m.Serial==ticket.Id);
            Assert.Equal(CollectionType.Ticket,copy.Kind);
            Assert.Equal(ticket.Fixture,copy.Game);
            Assert.Equal(gift.On,copy.Acquired);
            Assert.Equal(trail.ToArray(),filed.Take(4).ToArray());
            Assert.Equal(CollectionMove.Removed,filed[4].Action);
            Assert.Equal(CollectionMove.Exhibition,filed[5].Action);
            Assert.Equal(payments,active.Transactions);
            store.Save(active,path);
            var restored = store.Load(path);
            Assert.Equal(ticket.Id,Assert.Single(CampaignSimulator.ForLivePilot(restored).MuseumTicketsOf(group)).Id);
            var json = File.ReadAllText(path);
            Assert.Equal(63,JsonNode.Parse(json)!["FormatVersion"]!.GetValue<int>());
            void Reject(Action<JsonNode,JsonNode,JsonNode> change)
            {
                var node = JsonNode.Parse(json)!;
                var records = node["History"]!.AsArray();
                var put = records.Single(h => h!["Type"]!.GetValue<string>() == HeadquartersCase.Placed)!;
                var take = records.Single(h => h!["Type"]!.GetValue<string>() == HeadquartersCase.Removed)!;
                change(node,put,take);
                File.WriteAllText(path,node.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject((node,_,_) => node["FormatVersion"] = 61);
            Reject((_,put,_) => put["RestrictedTo"] = null);
            Reject((_,put,_) => put["RelatedEntityIds"]![0] = other.Value);
            Reject((_,put,_) => put["RelatedEntityIds"]![3] = Guid.Empty);
            Reject((_,put,_) => put["RelatedEntityIds"]![4] = gift.Receipt.Value);
            Reject((_,put,_) => put["Date"] = work.StartedOn.ToString("yyyy-MM-dd"));
            Reject((_,_,take) => take["RelatedEntityIds"]![5] = Guid.Empty);
            Reject((node,_,take) => node["History"]!.AsArray().Remove(take));
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Headquarters_case_returns_earned_objects_on_room_loss_or_voluntary_return_without_copying(bool arrears)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        var date = Enumerable.Range(2,20).Select(i => world.CurrentDate.AddDays(i)).First(day =>
            sim.PreviewCommunityEvent(group,CommunityEventKind.Culture,CommunityEventScale.Local,day)
                .Funding.Single(o => o.FundId == null).UnavailableReason == null);
        sim.ScheduleCommunityEvent(group,CommunityEventKind.Culture,CommunityEventScale.Local,date,null);
        sim.AdvanceTo(date.AddDays(1));
        var original = Assert.Single(sim.CollectiblesOf(group));
        var lease = sim.RentHeadquartersRoom(group).Decision;
        var work = sim.FitOutHeadquartersRoom(group).Project;
        sim.AdvanceTo(work.ReadyOn);
        var item = original.Id.Value;
        var placement = sim.PlaceInHeadquarters(group,item,lease.Id);
        Assert.Equal(original.HistoryId,placement.Acquisition);
        if (arrears)
        {
            world.Organizations[group] = world.Organizations[group] with { Cash = 0m };
            sim.AdvanceTo(world.CurrentDate.AddDays(7));
            Assert.Equal(HeadquartersDecisionKind.RoomLostForArrears,world.HeadquartersDecisions[^1].Kind);
        }
        else
        {
            sim.AdvanceTo(lease.RecordedOn.AddDays(28));
            sim.ReturnToInformalPremises(group);
        }
        Assert.Null(sim.CurrentHeadquartersCase(group));
        Assert.Throws<InvalidOperationException>(() => sim.ReturnToMuseumStorage(group,placement.Record));
        sim.OpenMuseumExhibition(group,[item]);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var active = store.Load(path);
            var game = CampaignSimulator.ForLivePilot(active);
            Assert.Equal(CollectionType.Programme,Assert.Single(game.GroupCollection(group),m=>m.Serial==item).Kind);
            var pathOfItem=game.MuseumMovement(group,item);
            Assert.Equal(new[]{CollectionMove.Received,CollectionMove.Headquarters,
                arrears ? CollectionMove.RentLost : CollectionMove.LeaseReturned,CollectionMove.Exhibition},
                pathOfItem.Select(t=>t.Action).ToArray());
            Assert.Equal(original.HistoryId,pathOfItem[0].Source);
            Assert.Equal(placement.Record,pathOfItem[1].Source);
            Assert.Null(game.CurrentHeadquartersCase(group));
            Assert.Equal(original,Assert.Single(game.CollectiblesOf(group)));
            game.CloseMuseumExhibition(group,Assert.Single(game.MuseumExhibitionsOf(group)).Id);
            if (arrears) return;
            game.AdvanceTo(active.CurrentDate.AddDays(28));
            var next = game.RentHeadquartersRoom(group).Decision;
            Assert.NotEqual(lease.Id,next.Id);
            var newWork = game.FitOutHeadquartersRoom(group).Project;
            game.AdvanceTo(newWork.ReadyOn);
            Assert.Null(game.CurrentHeadquartersCase(group));
            Assert.Throws<InvalidOperationException>(() => game.PlaceInHeadquarters(group,item,lease.Id));
            var fresh = game.PlaceInHeadquarters(group,item,next.Id);
            store.Save(active,path);
            Assert.Equal(fresh,CampaignSimulator.ForLivePilot(store.Load(path)).CurrentHeadquartersCase(group));
        });
    }
}
