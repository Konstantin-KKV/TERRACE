using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(0,WishStatus.Acquired)]
    [InlineData(1,WishStatus.Missed)]
    public void Museum_wish_honours_the_exact_fixture_and_receipt_deadline(int daysLate,WishStatus outcome)
    {
        var (world,sim,ticket,group) = MemberTicket();
        var other = world.Organizations.Keys.First(id => id != group);
        Assert.Empty(sim.MuseumTargetsFor(group));
        Assert.Throws<InvalidOperationException>(() => sim.SeekMuseumTicket(group,ticket.Fixture));
        sim.SetPersonalMode(false);
        var wrong = sim.MuseumTargetsFor(group).First(f => f.Id != ticket.Fixture);
        var second = sim.SeekMuseumTicket(group,wrong.Id);
        var first = sim.SeekMuseumTicket(group,ticket.Fixture);
        Assert.Null(sim.HistoryTextFor(first.Request,other));
        Assert.Empty(sim.MuseumWishesOf(other));
        Assert.DoesNotContain(ticket.Id,world.History.Single(h => h.Id == first.Request).RelatedEntityIds);
        var sequence = world.IdentifierSequence;
        Assert.Throws<InvalidOperationException>(() => sim.SeekMuseumTicket(group,ticket.Fixture));
        Assert.Throws<InvalidOperationException>(() => sim.WithdrawMuseumWish(other,first.Request));
        Assert.Equal(sequence,world.IdentifierSequence);
        sim.AdvanceTo(first.Due.AddDays(daysLate));
        sim.SetPersonalMode(true);
        var payments = world.Transactions.ToArray();
        Assert.Empty(sim.MuseumWishesOf(group));
        var gift = sim.DonateTicket(ticket.Id,group);
        sim.SetPersonalMode(false);
        var closed = sim.MuseumWishesOf(group).Single(w => w.Request == first.Request);
        Assert.Equal(outcome,closed.Status);
        Assert.Equal(daysLate == 0 ? gift.Exhibit() : null,closed.Object);
        Assert.Equal(gift.Exhibit(),Assert.Single(sim.MuseumTicketsOf(group)));
        Assert.Equal(WishStatus.Waiting,sim.MuseumWishesOf(group).Single(w => w.Request == second.Request).Status);
        Assert.Throws<InvalidOperationException>(() => sim.WithdrawMuseumWish(group,first.Request));
        Assert.Equal(payments,world.Transactions);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,compress:true);
            var active = store.Load(path);
            var run = CampaignSimulator.ForLivePilot(active);
            Assert.Equal(closed,run.MuseumWishesOf(group).Single(w => w.Request == first.Request));
            Assert.Equal(gift.Exhibit(),Assert.Single(run.MuseumTicketsOf(group)));
        });
    }

    [Fact]
    public void Museum_wish_has_a_real_limit_and_withdrawals_survive_replay()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var owner = world.SelectedOrganizationId!.Value;
        var available = sim.MuseumTargetsFor(owner);
        Assert.True(available.Count >= MuseumWish.Limit);
        var first = available[0];
        var away = world.Fixtures.First(f => f.HomeClubId != world.Organizations[owner].ClubId &&
            f.AwayClubId != world.Organizations[owner].ClubId);
        Assert.Throws<InvalidOperationException>(() => sim.SeekMuseumTicket(owner,away.Id));
        Assert.Throws<InvalidOperationException>(() => sim.SeekMuseumTicket(owner,default));
        var listed = available.Take(MuseumWish.Limit).Select(f => sim.SeekMuseumTicket(owner,f.Id)).ToList();
        Assert.Empty(sim.MuseumTargetsFor(owner));
        var cancelled = listed[0];
        sim.WithdrawMuseumWish(owner,cancelled.Request);
        Assert.Equal(WishStatus.Withdrawn,sim.MuseumWishesOf(owner).First().Status);
        Assert.Throws<InvalidOperationException>(() => sim.SeekMuseumTicket(owner,first.Id));
        Assert.Throws<InvalidOperationException>(() => sim.WithdrawMuseumWish(owner,cancelled.Request));
        sim.AdvanceTo(first.Date.AddDays(1));
        Assert.NotEmpty(sim.MuseumTargetsFor(owner));
        Assert.Empty(sim.MuseumTicketsOf(owner));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var active = store.Load(path);
            var game = CampaignSimulator.ForLivePilot(active);
            Assert.Equal(sim.MuseumWishesOf(owner),game.MuseumWishesOf(owner));
            var json = File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var node = JsonNode.Parse(json)!;
                var records = node["History"]!.AsArray();
                var put = records.First(h => h!["Type"]!.GetValue<string>() == MuseumWish.Requested)!;
                var take = records.Single(h => h!["Type"]!.GetValue<string>() == MuseumWish.Withdrawn)!;
                change(put,take);
                File.WriteAllText(path,node.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject((put,_) => put["RestrictedTo"] = null);
            Reject((put,_) => put["RelatedEntityIds"]![1] = away.Id.Value);
            Reject((put,_) => put["Date"] = first.Date.AddDays(-43).ToString("yyyy-MM-dd"));
            Reject((_,take) => take["RelatedEntityIds"]![2] = listed[1].Request.Value);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Museum_wish_is_not_a_retroactive_claim(bool cancelled)
    {
        var (world,sim,ticket,group) = MemberTicket();
        if (cancelled)
        {
            sim.SetPersonalMode(false);
            sim.WithdrawMuseumWish(group,sim.SeekMuseumTicket(group,ticket.Fixture).Request);
            sim.SetPersonalMode(true);
        }
        sim.DonateTicket(ticket.Id,group);
        sim.SetPersonalMode(false);
        Assert.Throws<InvalidOperationException>(() => sim.SeekMuseumTicket(group,ticket.Fixture));
        if (cancelled) Assert.Equal(WishStatus.Withdrawn,Assert.Single(sim.MuseumWishesOf(group)).Status);
        else Assert.Empty(sim.MuseumWishesOf(group));
    }
}
