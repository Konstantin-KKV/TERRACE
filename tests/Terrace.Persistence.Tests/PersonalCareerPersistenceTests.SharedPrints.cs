using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    // Same four people, same plate. The second programme can be offered
    // directly or after an unsuccessful attempt to repeat the first appeal.
    private static (WorldState World, StandDesign Design, Fixture Target) Carriers(bool appeal, bool contested,
        bool second = true)
    {
        var (world, sim, design, next) = Hearing();
        var homes = world.Fixtures.Where(f => f.HomeClubId == next.HomeClubId &&
            f.Kind == FootballFixtureKind.Club).OrderBy(f => f.Date).Take(3).ToArray();
        Assert.Equal(homes[1].Id, next.Id);
        sim.BeginPersonalCareer(HesitantCarrier(world));
        sim.TablePersonalQuestion(PrintGroup, TerraceMandate.Id);
        sim.AdvanceTo(world.CurrentDate.AddDays(7));
        Assert.Equal(PolicyPosition.Against, sim.VoteInPersonalCouncil(PrintGroup, PolicyPosition.Against).Decision);
        sim.SetPersonalMode(false);
        void Vote(Fixture match, MotifMotion motion) =>
            sim.HoldMotifVote(sim.ProposeMotif(design.Id, 1, match.Id, motion)!);
        void Show(Fixture match, bool request, bool follow)
        {
            Vote(match, MotifMotion.Submit);
            if (request) Vote(match, MotifMotion.Civic);
            if (follow) Vote(match, MotifMotion.Programme);
            sim.ConfirmChoreography(PrintGroup, match.Id, StandDesignCatalog.LayoutIdFor(design.Id, 1));
            sim.AdvanceTo(match.Date);
            Assert.Equal(ChoreographyResult.Complete, world.Choreographies.Last().Outcome!.Result);
        }
        Show(homes[0], appeal, !appeal);
        if (second) Show(homes[1], contested, true);
        var target = homes[2];
        sim.AdvanceTo(target.Date.AddDays(-sim.EstimateStandDesign(design.Id, 1).PreparationDays));
        return (CivicSave(world), design, target);
    }

    [Theory]
    [InlineData(true, true, true, "compromise")]
    [InlineData(true, false, true, "quiet")]
    [InlineData(false, false, false, "once")]
    [InlineData(false, false, true, "twice")]
    public void Carriers_vote_on_the_same_local_plate(bool appeal, bool contested, bool twice, string name)
    {
        var (world, design, target) = Carriers(appeal, contested, twice);
        var game = CampaignSimulator.ForLivePilot(world);
        SavePriorities(world, name);
        MotifReview Propose(MotifMotion motion) => game.ProposeMotif(design.Id, 1, target.Id, motion)!;
        game.HoldMotifVote(Propose(MotifMotion.Submit));
        var vote = Propose(MotifMotion.AsDrawn);
        var views = game.StandOpinionOf(PrintGroup);
        var treasury = world.Organizations[PrintGroup].Cash;
        var count = world.Transactions.Count;
        var layout = StandDesignCatalog.LayoutIdFor(design.Id, 1);
        Assert.Equal(3, vote.Required);
        Assert.Equal(twice ? 3 : 2, vote.Support);
        Assert.Null(Propose(MotifMotion.Civic).Reprint);
        Assert.Null(Propose(MotifMotion.Programme).Reprint);
        Assert.Null(Propose(MotifMotion.Charter).Reprint);
        game.HoldMotifVote(vote);
        Assert.Equal(count, world.Transactions.Count);
        Assert.Equal(treasury, world.Organizations[PrintGroup].Cash);
        Assert.Throws<InvalidOperationException>(() => game.HoldMotifVote(vote));
        Assert.Equal(views, game.StandOpinionOf(PrintGroup));
        if (!twice)
        {
            Assert.Null(vote.Reprint);
            Assert.Equal(MotifVerdict.Amend, vote.Verdict);
            game.HoldMotifVote(Propose(MotifMotion.Programme));
            Assert.Equal(CampaignSimulator.LocalDeadline, game.ChoreographyUnavailableReason(PrintGroup, target.Id, layout));
            Assert.Throws<InvalidOperationException>(() => game.ConfirmChoreography(PrintGroup, target.Id, layout));
            Assert.Equal(count, world.Transactions.Count);
            return;
        }
        Assert.Equal(MotifVerdict.Accepted, vote.Verdict);
        var worker = Assert.Single(vote.Reprint!.Returning);
        Assert.Equal("Tomás", world.Characters[worker].Name.Split(' ')[0]);
        Assert.Equal(MotifPosition.Explain, vote.Voices.Single(v => v.Voter == world.Career!.CharacterId).Position);
        Assert.Equal(world.Choreographies[0].Outcome!.HistoryId, vote.Reprint.Earlier);
        Assert.Equal(world.Choreographies[1].Outcome!.HistoryId, vote.Reprint.Explained);
        Assert.Equal(2, views.Undisclosed);
        Assert.Null(game.ChoreographyUnavailableReason(PrintGroup, target.Id, layout));
        var order = game.ConfirmChoreography(PrintGroup, target.Id, layout);
        Assert.Equal(1, order.Design!.PreparationDays);
        Assert.Equal(count + 1, world.Transactions.Count);
        Assert.Equal(treasury - order.Cost, world.Organizations[PrintGroup].Cash);
        Assert.Throws<InvalidOperationException>(() => game.ConfirmChoreography(PrintGroup, target.Id, layout));
        game.AdvanceTo(target.Date);
        var saved = CivicSave(world);
        Assert.Equal(vote.Entry().Id, saved.MotifReviews.Last().Entry().Id);
        Assert.Equal(ChoreographyResult.Complete, saved.Choreographies.Last().Outcome!.Result);
        Assert.Equal(views, CampaignSimulator.ForLivePilot(saved).StandOpinionOf(PrintGroup));
        if (!contested) return;
        Assert.Throws<InvalidDataException>(() => ReopenMotion(saved, j => j["FormatVersion"] = 317, 318));
        var last = saved.MotifReviews.Count - 1;
        Assert.Throws<InvalidDataException>(() => ReopenMotion(saved, j =>
            j["MotifReviews"]![last]!["Reprint"]!["Returning"]![0]!["Value"] = world.Career!.CharacterId.Value, 318));
        Assert.Throws<InvalidDataException>(() => ReopenMotion(saved, j =>
            j["MotifReviews"]![last]!["Reprint"]!["Explained"]!["Value"] = vote.Reprint.Earlier.Value, 318));
    }

    [Fact]
    public void Carriers_need_both_completed_shows_and_an_actual_colleague_at_the_table()
    {
        var (world, design, target) = Carriers(true, true);
        var game = CampaignSimulator.ForLivePilot(world);
        MotifReview Propose(MotifMotion motion = MotifMotion.AsDrawn) =>
            game.ProposeMotif(design.Id, 1, target.Id, motion)!;
        game.HoldMotifVote(Propose(MotifMotion.Submit));
        var offer = Propose();
        var worker = Assert.Single(offer.Reprint!.Returning);
        var first = world.Choreographies[0];
        var crew = first.Outcome!.OrganizerParticipants;
        var marks = MotifReview.Visible(design.Revisions[0]);
        Assert.Null(ReprintExperience.From(world, offer with { Voices = offer.Voices.Where(v => v.Voter == worker).ToArray() },
            marks, new HashSet<CharacterId> { worker }));
        Assert.Null(ReprintExperience.From(world, offer with { Revision = 2 }, marks, new HashSet<CharacterId> { worker }));
        world.Choreographies[0] = first with { Outcome = first.Outcome with { OrganizerParticipants = crew.Where(p => p != worker).ToArray() } };
        Assert.Null(Propose().Reprint);
        Assert.Throws<InvalidOperationException>(() => game.HoldMotifVote(offer));
        world.Choreographies[0] = first with { Outcome = null };
        Assert.Null(Propose().Reprint);
    }
}
