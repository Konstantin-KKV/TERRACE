using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class PersonalDutyPersistenceTests
{
    private static readonly CharacterId Elena = new(Guid.Parse("30000000-0000-0000-0000-000000000004"));
    private static readonly CharacterId Pavel = new(Guid.Parse("30000000-0000-0000-0000-000000000003"));
    private static readonly OrganizationId Railway = new(Guid.Parse("20000000-0000-0000-0000-000000000002"));
    private static readonly OrganizationId North = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));

    private static (WorldState World, CampaignSimulator Game) Start()
    {
        var world = CampaignFactory.CreateTwoDivisionCampaign(2026);
        world.SelectOrganization(Railway);
        var game = CampaignSimulator.ForLivePilot(world);
        game.BeginPersonalCareer(Elena);
        return (world, game);
    }

    [Theory]
    [InlineData(64, 129, true)]
    [InlineData(65, 129, false)]
    [InlineData(65, 130, true)]
    public void Print_authority_respects_the_actual_cost_of_training_a_replacement(int age, int cash, bool authorized)
    {
        var (world, game) = Start();
        world.Characters[Pavel] = world.Characters[Pavel] with { BirthDate = world.CurrentDate.AddYears(-age) };
        world.Organizations[Railway] = world.Organizations[Railway] with { Cash = cash };
        var quote = game.PersonalPrintQuote(Railway, "Record", "Member notes.", 20);
        Assert.Equal(age >= 65 ? 100m : 0m, quote.ProtectedHomeBudget);
        Assert.Equal(authorized, quote.UnavailableReason == null);
        var before = world.Transactions.Count;
        if (!authorized)
        {
            Assert.Throws<InvalidOperationException>(() => game.EditPersonalIssue(Railway, "Record", "Member notes.", 20));
            Assert.Equal(before, world.Transactions.Count);
            Assert.Empty(world.FanzineIssues);
            game.SetPersonalMode(false);
            Assert.Null(game.QuoteFanzine(Railway, "Record", "Member notes.", 20).UnavailableReason);
        }
        else
        {
            game.EditPersonalIssue(Railway, "Record", "Member notes.", 20);
            Assert.Equal(cash - 30, world.Organizations[Railway].Cash);
        }
    }

    [Fact]
    public void Member_prints_from_one_authorized_account_spends_time_and_cannot_repeat_or_read_another_group()
    {
        var (world, game) = Start();
        var group = world.Organizations[Railway];
        var openingCash = group.Cash;
        var savings = world.PersonalBalance(Elena);
        var hours = game.PersonalFreeHours(world.CurrentDate);
        Assert.False(game.IsPlayerControlled(Railway));
        Assert.NotNull(game.PersonalDutyBlock(Railway, CareerDutyKind.ArrangeTravel));
        Assert.Throws<InvalidOperationException>(() => game.PublishFanzine(Railway, "Record", "Member notes.", 20));
        Assert.Throws<InvalidOperationException>(() => game.EditPersonalIssue(North, "Record", "Member notes.", 20));
        Assert.Empty(game.PersonalCouncilPayments(North));
        var issue = game.EditPersonalIssue(Railway, "Record", "Member notes.", 20);
        Assert.Throws<InvalidOperationException>(() => game.EditPersonalIssue(Railway, "New", "Second notes.", 20));
        Assert.Equal(Elena, issue.EditorId);
        Assert.Equal(openingCash - FanzineCatalog.CostOf(20), world.Organizations[Railway].Cash);
        Assert.Equal(savings, world.PersonalBalance(Elena));
        Assert.Equal(hours - 3, game.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(3, world.Career!.Reputation);
        var receipt = Assert.Single(world.Career.Duties!);
        Assert.Contains(game.PersonalHistory(Elena), item => item.Id == receipt.Record);
        Assert.Empty(game.PersonalHistory(Pavel));
        var file = Path.GetTempFileName();
        try
        {
            var store = new JsonCampaignStore();
            store.Save(world, file);
            var loaded = store.Load(file);
            Assert.Equal(receipt, Assert.Single(loaded.Career!.Duties!));
            var json = JsonNode.Parse(File.ReadAllText(file))!;
            json["PersonalCareer"]!["Duties"]![0]!["Hours"] = 1;
            File.WriteAllText(file, json.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(file));
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void A_full_council_keeps_its_seats_and_an_ordinary_member_can_only_table_the_question()
    {
        var (world, game) = Start();
        var group = world.Organizations[Railway];
        var third = world.Characters.Values.First(person => person.Id != Elena && person.Id != Pavel && person.ClubAffinity == group.ClubId);
        group.Members[third.Id] = MembershipStatus.Organizer;
        group.Members[Elena] = MembershipStatus.RegularMember;
        game.TablePersonalQuestion(Railway, GovernancePolicy.ClubFundedMaterials);
        game.AdvanceTo(world.CurrentDate.AddDays(7));
        Assert.NotNull(game.PersonalBallotBlock(Railway));
        Assert.Throws<InvalidOperationException>(() => game.VoteInPersonalCouncil(Railway, PolicyPosition.For));
        Assert.Single(world.Career!.Duties!);
    }

    [Theory]
    [InlineData(GovernanceKind.Democratic, 3, 5, true)]
    [InlineData(GovernanceKind.CollectiveCouncil, 3, 5, false)]
    [InlineData(GovernanceKind.CollectiveCouncil, 4, 5, true)]
    public void Abstentions_count_in_the_denominator_and_councils_need_two_thirds(
        GovernanceKind governance, int support, int eligible, bool settled)
    {
        var ballot = new CareerBallot(PolicyPosition.For, support, 0, eligible - support, governance);
        Assert.Equal(settled ? PolicyPosition.For : (PolicyPosition?)null, ballot.Decision);
    }

    [Fact]
    public void Tied_ballot_waits_a_week_and_keeps_both_the_later_decision_and_next_years_review()
    {
        var (world, game) = Start();
        var group = world.Organizations[Railway];
        var incumbent = group.LeaderId;
        var policy = GovernancePolicy.ClubFundedMaterials;
        // A declared independence position provides a repeatable, visible dissenting council seat.
        world.CharacterBeliefs.RemoveAll(b => b.CharacterId == Pavel && b.Dimension == BeliefDimension.SupporterIndependence);
        world.CharacterBeliefs.Add(new(Pavel, BeliefDimension.SupporterIndependence, 75, true));
        var question = game.TablePersonalQuestion(Railway, policy);
        Assert.Throws<InvalidOperationException>(() => game.VoteInPersonalCouncil(Railway, PolicyPosition.For));
        game.AdvanceTo(world.CurrentDate.AddDays(7));
        var tie = game.VoteInPersonalCouncil(Railway, PolicyPosition.For);
        Assert.Null(tie.Decision);
        Assert.Equal(2, tie.Required);
        Assert.Equal(question.Id, game.OpenDispute(Railway)!.Id);
        Assert.Throws<InvalidOperationException>(() => game.VoteInPersonalCouncil(Railway, PolicyPosition.Against));
        game.AdvanceTo(world.CurrentDate.AddDays(7));
        var settlement = game.VoteInPersonalCouncil(Railway, PolicyPosition.Against);
        Assert.Equal(PolicyPosition.Against, settlement.Decision);
        Assert.Contains(question.AgainstPrinciple, group.Principles);
        Assert.Null(game.OpenDispute(Railway));
        Assert.NotNull(game.PersonalAgendaBlock(Railway, policy));
        game.AdvanceTo(world.CurrentDate.AddDays(365));
        var followup = game.TablePersonalQuestion(Railway, policy);
        Assert.NotEqual(question.Id, followup.Id);
        game.AdvanceTo(world.CurrentDate.AddDays(7));
        game.VoteInPersonalCouncil(Railway, PolicyPosition.Against);
        Assert.Equal(incumbent, world.Organizations[Railway].LeaderId);
        var file = Path.GetTempFileName();
        try
        {
            var store = new JsonCampaignStore();
            store.Save(world, file);
            var loaded = store.Load(file);
            Assert.Equal(2, loaded.PolicyDisputes.Count(q => q.PolicyId == policy && q.OrganizationId == Railway && q.SettledOn.HasValue));
            Assert.Equal(3, loaded.Career!.Duties!.Count(d => d.Kind == CareerDutyKind.CouncilBallot));
            var json = JsonNode.Parse(File.ReadAllText(file))!;
            json["PersonalCareer"]!["Duties"]![1]!["Ballot"]!["For"] = 3;
            File.WriteAllText(file, json.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(file));
        }
        finally { File.Delete(file); }
    }
}
