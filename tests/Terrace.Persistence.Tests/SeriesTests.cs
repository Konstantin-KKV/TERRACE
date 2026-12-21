using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class SeriesTests
{
    private static readonly CharacterId Editor = new(Guid.Parse("30000000-0000-0000-0000-000000000001"));
    private static readonly SeriesPlan Masthead = new("The North End",PressDesk.InTheEnd,0);

    private static WorldState Reload(WorldState world, Action<JsonObject>? alter = null)
    {
        var path = Path.GetTempFileName();
        try
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,compress:alter==null);
            if (alter != null)
            {
                var j = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
                alter(j);
                File.WriteAllText(path,j.ToJsonString());
            }
            return store.Load(path);
        }
        finally { File.Delete(path); }
    }

    private static (WorldState World, CampaignSimulator Sim, Fixture Game, Dispatch Copy, ReaderLetter Reply) Start()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        sim.BeginPersonalCareer(Editor);
        var game = sim.UpcomingPersonalFixtures().First();
        sim.SetPersonalMode(false);
        sim.ConfirmMatchdayPlan(world.SelectedOrganizationId!.Value,game.Id,MatchdayPlanCatalog.HomeBanner);
        sim.SetPersonalMode(true);
        sim.BookPersonalTrip(game.Id,PersonalTravel.HomeTicket);
        sim.AdvanceTo(game.Date);
        sim.DraftDispatch(game.Id,PressDesk.InTheEnd,"The stand sang after the whistle.");
        sim.PublishDispatch(game.Id);
        sim.ShareDispatch(game.Id);
        sim.AdvanceTo(game.Date.AddDays(1));
        var copy = Assert.Single(world.Career!.Press!.Reports);
        var reply = Assert.IsType<ReaderLetter>(copy.Post!.Reply);
        Assert.True(world.Characters[reply.Reader].Age(world.CurrentDate) >= 18);
        Assert.NotEqual(ReaderVoice.Correction,reply.Voice);
        return (world,sim,game,copy,reply);
    }

    [Fact]
    public void Paid_letter_waits_for_the_chosen_print_day_and_cannot_pay_again_on_sale_or_reload()
    {
        var (world,sim,game,copy,reply) = Start();
        var plan = Masthead with { Delay=2, Letter=reply.Id };
        var ordinary = sim.QuotePublication(game.Id,8,3);
        Assert.Null(ordinary.Series);
        var own = world.PersonalBalance(Editor);
        var reader = world.PersonalBalance(reply.Reader);
        var owner = world.SelectedOrganizationId!.Value;
        var cash = world.Organizations[owner].Cash;
        var sequence = world.IdentifierSequence;
        var quote = sim.QuotePublication(game.Id,8,3,series:plan);
        Assert.Null(quote.Block);
        Assert.Equal(ordinary.Cost+5m,quote.Cost);
        Assert.Equal(ordinary.Delivery!.Value.AddDays(2),quote.Delivery);
        Assert.Equal(reader,world.PersonalBalance(reply.Reader));
        Assert.Equal(own,world.PersonalBalance(Editor));
        var order = sim.OrderPublication(game.Id,8,3,series:plan);
        var issue = Assert.IsType<SerialIssue>(order.Series);
        Assert.Equal(quote.Series,issue);
        Assert.Equal(plan,issue.Plan);
        Assert.Equal(1,issue.Number);
        Assert.Equal(reply.Reader,issue.Contributor);
        Assert.Equal(reply.Byline,issue.Byline);
        Assert.Equal(2m,issue.Fee);
        Assert.Equal(quote.Cost,order.Expense);
        Assert.Equal(quote.Delivery,order.Due);
        Assert.Equal(own-quote.Required,world.PersonalBalance(Editor));
        Assert.Equal(reader+2m,world.PersonalBalance(reply.Reader));
        Assert.Equal(cash,world.Organizations[owner].Cash);
        Assert.Equal(sequence,world.IdentifierSequence);
        Assert.Throws<InvalidOperationException>(() => sim.OrderPublication(game.Id,8,3,series:plan));
        // Muting changes future choices, never the agreed credit or its payment.
        sim.MuteReader(reply.Reader,true);
        var resumed = Reload(world);
        var player = new CampaignSimulator(resumed);
        player.AdvanceTo(ordinary.Delivery.Value);
        var ledger = resumed.Career!.Press!.Publication!;
        Assert.Equal(order,Assert.Single(ledger));
        player.AdvanceTo(order.Due!.Value);
        Assert.Equal(PrintAction.OpeningSale,ledger[^1].Action);
        Assert.Equal(8,ledger[^1].Stock+ledger[^1].Sold);
        player.AdvanceTo(order.Due.Value.AddDays(7));
        var settled = Reload(resumed);
        Assert.Equal(order,settled.Career!.Press!.Publication![0]);
        Assert.Equal(reader+2m,settled.PersonalBalance(reply.Reader));
        Assert.Equal(copy.Post!.Id,Assert.Single(settled.Career.Press.Reports).Post!.Id);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_second_public_feature_and_new_schedule_keep_the_series_identity_until_close(bool close)
    {
        var (world,sim,game,copy,_) = Start();
        var first = sim.OrderPublication(game.Id,8,3,series:Masthead);
        var next = sim.UpcomingPersonalFixtures().First();
        sim.BookPersonalTrip(next.Id,sim.PersonalTripOffers(next.Id).First(o => o.UnavailableReason==null).Travel);
        sim.AdvanceTo(next.Date.AddDays(1));
        sim.DraftDispatch(next.Id,PressDesk.InTheEnd,"Behind the away goal.");
        sim.PublishDispatch(next.Id);
        var post = sim.ShareDispatch(next.Id).Post!;
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        var saved = Reload(world);
        var writer = new CampaignSimulator(saved);
        var change = Masthead with { Title="The Away End" };
        if (close) writer.ManagePublication(PrintAction.Close);
        else
        {
            Assert.Throws<InvalidOperationException>(() => writer.OrderPublication(next.Id,8,3,series:change));
            Assert.Throws<InvalidOperationException>(() => writer.OrderPublication(next.Id,8,3,
                series:Masthead with { Beat=PressDesk.FinalScore }));
        }
        var plan = (close ? change : Masthead) with { Delay=2 };
        Assert.Throws<InvalidOperationException>(() => writer.OrderPublication(next.Id,8,3,
            series:plan with { SecondPost=post.Id }));
        var solo = writer.QuotePublication(next.Id,8,3,series:plan);
        Assert.Null(solo.Block);
        var doubleIssue = plan with { SecondPost=copy.Post!.Id };
        var second = writer.OrderPublication(next.Id,8,3,series:doubleIssue);
        Assert.Equal(solo.Cost+1m,second.Expense);
        Assert.Equal(close ? 1 : 2,second.Series!.Number);
        Assert.Equal(doubleIssue,second.Series.Plan);
        Assert.Null(second.Series.Contributor);
        Assert.Equal(0m,second.Series.Fee);
        var orders = Reload(saved).Career!.Press!.Publication!.Where(e => e.Action==PrintAction.Order);
        Assert.Equal(new[]{first,second},orders.ToArray());
    }

    [Fact]
    public void Series_and_joint_cover_keep_separate_credits_and_the_original_royalty()
    {
        var (world,sim,terms) = JointCoverTests.FirstIssue();
        var co = terms.Contributor!.Value;
        var before = world.PersonalBalance(co);
        var basic = sim.QuotePublication(terms.Fixture,8,3,joint:true);
        var order = sim.OrderPublication(terms.Fixture,8,3,joint:true,series:Masthead);
        Assert.Equal(co,order.Cover!.Partner);
        Assert.Equal(basic.Cost+3m,order.Expense);
        Assert.Equal(before,world.PersonalBalance(co));
        sim.AdvanceTo(order.Due!.Value.AddDays(7));
        var saved = Reload(world);
        var rows = saved.Career!.Press!.Publication!;
        Assert.Equal(order,rows[0]);
        var revenue = rows.Sum(row => row.Revenue);
        Assert.True(revenue>0);
        Assert.Equal(revenue*.25m,rows.Sum(row => row.Royalty));
        Assert.Equal(before+revenue*.25m,saved.PersonalBalance(co));
    }

    [Fact]
    public void Recheck_reader_eligibility_at_checkout_and_reject_forged_records()
    {
        var (world,sim,game,copy,reply) = Start();
        var plan = Masthead with { Letter=reply.Id };
        Assert.Null(sim.QuotePublication(game.Id,8,3,series:plan).Block);
        var balance = world.PersonalBalance(reply.Reader);
        sim.MuteReader(reply.Reader,true);
        Assert.Throws<InvalidOperationException>(() => sim.OrderPublication(game.Id,8,3,series:plan));
        sim.MuteReader(reply.Reader,false);
        Assert.Throws<InvalidOperationException>(() => sim.OrderPublication(game.Id,8,3,
            series:plan with { Letter=copy.Post!.Id }));
        Assert.Equal(balance,world.PersonalBalance(reply.Reader));
        var order = sim.OrderPublication(game.Id,8,3,series:plan);
        var saved = Reload(world);
        JsonNode Row(JsonObject j) => j["PersonalCareer"]!["Press"]!["Publication"]![0]!;
        JsonNode Series(JsonObject j) => Row(j)["Series"]!;
        void Fail(Action<JsonObject> edit) => Assert.Throws<InvalidDataException>(() => Reload(saved,edit));
        Fail(j => j["FormatVersion"]=180);
        Fail(j => Row(j)["Series"]=null);
        Fail(j => Series(j)["Number"]=2);
        Fail(j => Series(j)["Plan"]!["Delay"]=2);
        Fail(j => Series(j)["Plan"]!["Letter"]!["Value"]=copy.Post!.Id.Value);
        Fail(j => Series(j)["Contributor"]!["Value"]=Editor.Value);
        Fail(j => Series(j)["Byline"]="Unsigned");
        Fail(j => Series(j)["Fee"]=0m);
        Fail(j => Series(j)["Reach"]=order.Series!.Reach+1);
        Fail(j => Row(j)["Expense"]=order.Expense-2m);
    }
}
