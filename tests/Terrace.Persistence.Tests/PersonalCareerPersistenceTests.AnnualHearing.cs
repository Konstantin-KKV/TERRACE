using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(StandOpinion.Wait, StandMotion.Volunteers, StandPosition.Boycotting, "tie")]
    [InlineData(StandOpinion.Reopen, StandMotion.Volunteers, StandPosition.Recovering, "trial")]
    [InlineData(StandOpinion.Reopen, StandMotion.Archive, StandPosition.Boycotting, "recorded")]
    public void AnnualHearing_records_one_decision_with_the_actual_tally_but_no_automatic_award(
        StandOpinion answer, StandMotion motion, StandPosition outcome, string slot)
    {
        var world = StandEveningWithPlayer(1);
        var sim = CampaignSimulator.ForLivePilot(world);
        var question = Assert.Single(sim.StandQuestions());
        var owner = question.Group;
        var signature = sim.FileStandBallot(question, answer).Evidence().Id;
        Assert.Null(sim.ReviewOfMyAnswer(signature));
        sim.SetPersonalMode(false);
        sim.AdvanceTo(question.Closes.AddDays(1));
        var earlier = SupporterYearbook.ForGroup(world, owner);
        Assert.DoesNotContain(earlier.GroupChanges(2026), row => row.Hearing != null);
        var costs = SeasonStatement.Read(world, sim, owner, 2026);
        var hearing = sim.ReviewStand(owner, motion);
        var proof = hearing.Evidence().Id;
        Assert.Equal(outcome, hearing.Result);
        Assert.Null(sim.ReviewOfMyAnswer(signature));
        var later = CoastsLoad(world);
        var reader = CampaignSimulator.ForLivePilot(later);
        SavePriorities(later, slot + "-council");
        var book = SupporterYearbook.ForGroup(later, owner);
        Assert.Equal(earlier.Review(2026), book.Review(2026));
        var expected = earlier.Edition(2026, HonoursScope.Local);
        var actual = book.Edition(2026, HonoursScope.Local);
        Assert.Equal(expected.Count, actual.Count);
        foreach (var (old, current) in expected.Zip(actual))
        {
            Assert.Equal(old.Evidence.ToArray(), current.Evidence.ToArray());
            Assert.Equal(old with { Evidence = current.Evidence }, current);
        }
        var change = Assert.Single(book.GroupChanges(2026), r => r.Hearing != null);
        Assert.Equal((hearing.On, AnnualChangeKind.Control, proof, hearing),
            (change.Day, change.Kind, change.Record, change.Hearing));
        Assert.DoesNotContain(book.GroupChanges(2026), r => r.Record == signature);
        var season = SeasonStatement.Read(later, reader, owner, 2026);
        Assert.Equal(costs.Spending, season.Spending);
        Assert.Equal(costs.Visits, season.Visits);
        Assert.Equal(costs.Count(SeasonLineKind.Control) + 1, season.Count(SeasonLineKind.Control));
        Assert.Single(season.Lines, line => line.Source == proof.Value && line.Kind == SeasonLineKind.Control);
        reader.SetPersonalMode(true);
        Assert.Equal(hearing, reader.ReviewOfMyAnswer(signature));
        Assert.Null(reader.ReviewOfMyAnswer(proof));
        Assert.Empty(SupporterYearbook.ForCareer(later, question.Member).GroupChanges(2026));
        SavePriorities(later, slot + "-person");
        reader.SetPersonalMode(false);
        var other = Charter(302).Group;
        later.SelectOrganization(other);
        Assert.DoesNotContain(SupporterYearbook.ForGroup(later, other).GroupChanges(2026), item => item.Record == proof);
        Assert.Null(reader.HistoryTextFor(proof, other));
        Assert.Null(reader.HistoryTextFor(signature, other));
    }

    [Fact]
    public void AnnualHearing_requires_the_same_group_and_an_intact_source()
    {
        var world = StandEveningWithPlayer(1);
        var sim = CampaignSimulator.ForLivePilot(world);
        var question = Assert.Single(sim.StandQuestions());
        var signature = sim.FileStandBallot(question, StandOpinion.Wait).Evidence().Id;
        sim.SetPersonalMode(false);
        sim.AdvanceTo(question.Closes.AddDays(1));
        var hearing = sim.ReviewStand(question.Group, StandMotion.Volunteers);
        var proof = hearing.Evidence().Id;
        var index = world.History.FindIndex(e => e.Id == proof);
        var found = world.History[index];
        foreach (var invalid in new[]{found with {RestrictedTo = null}, found with {Description = "Other decision"},
                     found with {RelatedEntityIds = [question.Group.Value]}})
        {
            world.History[index] = invalid;
            Assert.DoesNotContain(SupporterYearbook.ForGroup(world, question.Group).GroupChanges(2026),
                item => item.Record == proof);
            sim.SetPersonalMode(true);
            Assert.Null(sim.ReviewOfMyAnswer(signature));
            sim.SetPersonalMode(false);
        }
        world.History[index] = found;
        sim.SetPersonalMode(true);
        Assert.Equal(hearing, sim.ReviewOfMyAnswer(signature));
        world.Organizations[question.Group].Members[question.Member] = MembershipStatus.FormerMember;
        Assert.Null(sim.ReviewOfMyAnswer(signature));
        Assert.DoesNotContain(sim.PersonalHistory(question.Member), e => e.Id == signature);
    }
}
