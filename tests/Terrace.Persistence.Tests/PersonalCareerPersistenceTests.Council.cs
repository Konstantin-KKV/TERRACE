using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World, CampaignSimulator Game, OrganizationId Group, CharacterId Actor) SplitCouncil()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var id = new OrganizationId(Guid.Parse("20000000-0000-0000-0000-000000000002"));
        var actor = new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000004"));
        var group = world.Organizations[id];
        world.SelectOrganization(id);
        group.Members[actor] = group.Members[Nikita] = MembershipStatus.Organizer;
        group.Members[new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000006"))] = MembershipStatus.Organizer;
        world.CharacterBeliefs.RemoveAll(b => group.Members.ContainsKey(b.CharacterId)
            && b.Dimension == BeliefDimension.SupporterIndependence);
        world.CharacterBeliefs.Add(new(group.LeaderId!.Value, BeliefDimension.SupporterIndependence, 75, true));
        var game = CampaignSimulator.ForLivePilot(world);
        game.BeginPersonalCareer(actor);
        game.TablePersonalQuestion(id, GovernancePolicy.ClubFundedMaterials);
        game.AdvanceTo(world.CurrentDate.AddDays(7));
        var first = game.VoteInPersonalCouncil(id, PolicyPosition.Against);
        Assert.Equal((0, 2, 2), (first.For, first.Against, first.Abstentions));
        Assert.Null(first.Decision);
        return (world, game, id, actor);
    }

    [Fact]
    public void A_public_statement_can_bring_a_trusting_undecided_voter_over_without_disclosing_their_vote()
    {
        var (world, game, id, actor) = SplitCouncil();
        world.Relationships.Add(new Relationship(Nikita, actor, 70, 50, true));
        game.AdvanceTo(world.CurrentDate.AddDays(7));
        Assert.Equal(CampaignSimulator.CouncilDiscussionNeeded, game.PersonalBallotBlock(id));
        Assert.Throws<InvalidOperationException>(() => game.VoteInPersonalCouncil(id, PolicyPosition.Against));
        game.DoCareerChoice(CareerCommitmentKind.SpeakAtAssembly, id, position: PolicyPosition.Against);
        var next = game.VoteInPersonalCouncil(id, PolicyPosition.Against);
        Assert.Equal(PolicyPosition.Against, next.Decision);
        Assert.Equal(3, next.Against);
        var motion = Assert.Single(world.PolicyDisputes, q => q.OrganizationId == id);
        Assert.DoesNotContain(motion.DeclaredStances, s => s.CharacterId == Nikita);
        Assert.Contains(motion.AgainstPrinciple, world.Organizations[id].Principles);
    }

    [Fact]
    public void Private_inconclusive_rounds_close_without_a_principle_and_the_agenda_survives_reload()
    {
        var (world, game, id, actor) = SplitCouncil();
        var original = world.Organizations[id].Principles.ToArray();
        var store = new JsonCampaignStore();
        WithSave(path =>
        {
            for (int round = 2; round <= 3; round++)
            {
                game.AdvanceTo(world.CurrentDate.AddDays(20));
                Assert.Equal(CampaignSimulator.CouncilDiscussionNeeded, game.PersonalBallotBlock(id));
                game.AdvanceTo(world.CurrentDate.AddDays(1));
                var result = game.VoteInPersonalCouncil(id, PolicyPosition.Against);
                Assert.Null(result.Decision);
                store.Save(world, path);
                var version = JsonNode.Parse(File.ReadAllText(path))!["FormatVersion"]!.GetValue<int>();
                if (round == 2) Assert.True(version < 36); else Assert.Equal(36, version);
                world = store.Load(path);
                game = CampaignSimulator.ForLivePilot(world);
            }
            Assert.Null(game.OpenDispute(id));
            Assert.Equal(original, world.Organizations[id].Principles);
            var motion = Assert.Single(world.PolicyDisputes, q => q.OrganizationId == id);
            Assert.Equal(PolicyDisputeStatus.Lapsed, motion.Status);
            Assert.Null(motion.SettledPosition);
            Assert.DoesNotContain(motion.DeclaredStances, s => s.CharacterId == actor);
            var receipt = Assert.Single(world.History, h => h.Type == "PolicyLapsed");
            Assert.Equal(id, Assert.Single(receipt.RestrictedTo!));
            Assert.Null(game.PersonalAgendaBlock(id, GovernancePolicy.OpenTerraceAdmission));
            Assert.NotNull(game.PersonalAgendaBlock(id, motion.PolicyId));
            Assert.Throws<InvalidOperationException>(() => game.VoteInPersonalCouncil(id, PolicyPosition.For));
            var committed = File.ReadAllText(path);
            void Reject(Action<JsonNode> edit)
            {
                var data = JsonNode.Parse(committed)!;
                edit(data);
                File.WriteAllText(path, data.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject(data => data["FormatVersion"] = 35);
            Reject(data => data["PolicyDisputes"]![0]!["SettledPosition"] = (int)PolicyPosition.For);
            Reject(data => data["PersonalCareer"]!["Duties"]!.AsArray().RemoveAt(1));
            Reject(data => data["History"]!.AsArray().Single(r => r!["Type"]!.GetValue<string>() == "PolicyLapsed")!["Type"] = "PolicySettled");
            game.AdvanceTo(world.CurrentDate.AddDays(365));
            Assert.NotEqual(motion.Id, game.TablePersonalQuestion(id, motion.PolicyId).Id);
            store.Save(world, path);
            Assert.NotNull(CampaignSimulator.ForLivePilot(store.Load(path)).OpenDispute(id));
        });
    }
}
