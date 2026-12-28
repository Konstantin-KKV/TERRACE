using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World, Fixture International, Fixture Local, IntervalOffer Offer)
        NationalReturn(int side = 1, bool ticket = true, bool file = true)
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var group = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        var local = sim.UpcomingMatchdays(group).First();
        var program = sim.ArrangeInternationalProgram(group,InternationalProgramKind.NationalMatch);
        var game = world.Fixtures.Single(f => f.Id == program.FixtureId);
        sim.ConfirmMatchdayPlan(group,game.Id,MatchdayPlanCatalog.NationalStand);
        sim.ConfirmMatchdayPlan(group,local.Id,MatchdayPlanCatalog.HomeBanner);
        sim.BeginPersonalCareer(Mikhail);
        sim.FollowNational(sim.NationalOption(side == 1 ? game.AwayClubId : side == 0 ? game.HomeClubId : null)!);
        if (ticket) sim.BookPersonalTrip(game.Id,PersonalTravel.HomeTicket);
        sim.BookPersonalTrip(local.Id,PersonalTravel.HomeTicket);
        sim.AdvanceTo(game.Date.AddDays(1));
        if (file) sim.FilePassportKeepsake(game.Id, PassportKeepsakeKind.MatchMemory, "I sat near the visitors.");
        var loaded = CivicSave(world);
        var next = CampaignSimulator.ForLivePilot(loaded);
        return (loaded, game, local, next.IntervalOffers(local.Id).First());
    }

    [Theory]
    [InlineData(true,false)]
    [InlineData(false,false)]
    [InlineData(true,true)]
    public void NationalPage_a_listener_at_the_next_home_game(bool carry, bool separate)
    {
        var (world, game, club, offer) = NationalReturn();
        var sim = CampaignSimulator.ForLivePilot(world);
        var page = Assert.IsType<NationalPage>(sim.IntervalPage(offer));
        Assert.Equal(2,world.PassportStamps.Count(s => s.FixtureId == game.Id));
        Assert.NotEqual(page.Mine,page.Theirs);
        Assert.Throws<InvalidOperationException>(() => sim.ArrangeInterval(offer,page with { Theirs = page.Mine }));
        var old = world.Relationships.LastOrDefault(r => r.From == offer.Peer && r.To == Mikhail)?.Trust ?? 0;
        var balance = world.PersonalBalance(Mikhail);
        if (carry && !separate) SavePriorities(world,"home");
        sim.ArrangeInterval(offer, carry ? page : null);
        Assert.Throws<InvalidOperationException>(() => sim.ArrangeInterval(offer,page));
        var pending = CivicSave(world);
        var act = CampaignSimulator.ForLivePilot(pending);
        Assert.Equal(balance,pending.PersonalBalance(Mikhail));
        if (separate) act.ExchangeHome(Section(act,club,HomeSection.Gallery).Option!);
        act.AdvanceTo(club.Date);
        var after = CivicSave(pending);
        var invite = after.Career!.Trips.Single(t => t.FixtureId == club.Id).Interval!;
        Assert.Equal(carry ? page : null,invite.Programme);
        Assert.Equal(separate ? IntervalResult.Separated : IntervalResult.Met, invite.End!.Result);
        Assert.Equal(old + (carry && !separate ? 2 : 0),
            after.Relationships.LastOrDefault(r => r.From == offer.Peer && r.To == Mikhail)?.Trust ?? 0);
        Assert.All(after.History.Where(h => h.Type is IntervalMeeting.Invitation or IntervalMeeting.Settlement),
            h => Assert.Empty(h.RestrictedTo!));
        Assert.Equal(game.AwayClubId,after.Career.National!.Team);
        Assert.Equal(world.PrimaryClub(Mikhail),after.PrimaryClub(Mikhail));
        Assert.Equal(world.Organizations[offer.Group].Cash,after.Organizations[offer.Group].Cash);
        Assert.Equal(balance,after.PersonalBalance(Mikhail));
        var later = CampaignSimulator.ForLivePilot(after);
        later.AdvanceTo(after.CurrentDate.AddYears(5));
        Assert.Equal(invite,CivicSave(after).Career!.Trips.Single(t => t.FixtureId == club.Id).Interval);
    }

    [Fact]
    public void NationalPage_rejects_replaced_admissions_choice_and_page_and_late_filing()
    {
        var (world,game,_,offer) = NationalReturn();
        var sim = CampaignSimulator.ForLivePilot(world);
        Assert.Null(NationalPage.From(world,offer.Peer,offer.Group,offer.Today,game.Date.AddDays(91)));
        sim.ArrangeInterval(offer,sim.IntervalPage(offer)!);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,compress:false);
            var original = File.ReadAllText(path);
            foreach (var kind in new[] { "Choice", "Mine", "Theirs", "Page", "Remove", "Version", "Order" })
            {
                var j = JsonNode.Parse(original)!;
                Assert.Equal(273,j["FormatVersion"]!.GetValue<int>());
                var c = j["PersonalCareer"]!;
                var meeting = c["Trips"]!.AsArray().Single(t => t!["Interval"] != null)!["Interval"]!;
                var entry = meeting["Programme"]!;
                if (kind == "Version") j["FormatVersion"] = 272;
                else if (kind == "Remove") meeting.AsObject().Remove("Programme");
                else if (kind == "Order")
                {
                    var history = j["History"]!.AsArray();
                    var first = history.Single(h => h!["Type"]!.GetValue<string>() == "PassportKeepsakeFiled");
                    history.Remove(first);
                    history.Add(first);
                }
                else entry[kind] = entry[kind == "Mine" ? "Theirs" : "Mine"]!.DeepClone();
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
        });
    }

    [Theory]
    [InlineData(0, true, true)]
    [InlineData(2, true, true)]
    [InlineData(1, false, false)]
    [InlineData(1, true, false)]
    public void NationalPage_ordinary_meeting_needs_no_shared_page(int side, bool ticket, bool file)
    {
        var (world,_,_,offer) = NationalReturn(side,ticket,file);
        var sim = CampaignSimulator.ForLivePilot(world);
        Assert.Null(sim.IntervalPage(offer));
        sim.ArrangeInterval(offer);
        Assert.Null(CivicSave(world).Career!.Trips.Single(t => t.Id == offer.Ticket).Interval!.Programme);
    }
}
