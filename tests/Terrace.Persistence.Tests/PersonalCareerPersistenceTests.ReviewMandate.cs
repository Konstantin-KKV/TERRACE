using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World, OrganizationId Owner, CharacterId Clerk) TournamentSide()
    {
        var world = CampaignFactory.CreateNewCampaign(2026);
        var game = new CampaignSimulator(world);
        var owner = world.SelectedOrganizationId!.Value;
        var clerk = world.Characters.Values.Single(c => c.Name == "Aida Karimova").Id;
        var vera = CampaignFactory.PilotVeraId;
        var fourth = world.Characters.Values.Single(c => c.Name == "Dmitri Fedorov").Id;
        foreach (var member in new[] { vera, fourth })
        {
            game.SetRelationship(new(clerk, member, 65, 10, true));
            game.Execute(new NominateCandidateCommand(owner, member));
            Assert.True(game.SeekRecommendation(owner, member, clerk));
            game.Execute(new AdmitCandidateCommand(owner, member));
        }
        return (world, owner, clerk);
    }

    private static (WorldState World, OrganizationId Owner, OrganizationId Branch, CharacterId Clerk) ReviewDesk()
    {
        var (world, owner, clerk) = TournamentSide();
        var game = new CampaignSimulator(world);
        var vera = CampaignFactory.PilotVeraId;
        foreach (var day in new[] {6, 15})
        {
            var date = new DateOnly(2026, 7, day);
            var match = game.ScheduleCommunityEvent(owner, CommunityEventKind.Tournament, CommunityEventScale.Local, date, null);
            game.AssignCrew(game.CrewOffers(match.Id).Single(o => o.Job.Worker == clerk && o.Job.Task == CrewTask.Accounts));
            game.AdvanceTo(date);
            Assert.Empty(game.AvailableReviewers(owner));
            game.AdvanceTo(date.AddDays(1));
            if (day == 6) Assert.Empty(game.AvailableReviewers(owner));
        }
        Assert.Equal(2, EventTeam.Credits(world, owner, world.CurrentDate).Count());
        Assert.True(game.FoundBranch(owner, BranchPolicy.Kalinovka, vera, BranchAutonomy.SelfGoverning));
        var branch = world.RegionalBranches.Single().BranchOrganizationId;
        game.Execute(new AllocateBranchBudgetCommand(owner, branch, 200m, BranchPolicy.AwayTravel));
        world.SelectOrganization(branch);
        var fund = world.RestrictedFunds.Single(f => f.HolderId == branch);
        Assert.True(game.PayBudgetExpense(branch, BranchPolicy.KalinovkaBanner, fund.Id).OffPurpose);
        world.SelectOrganization(owner);
        return (CivicSave(world), owner, branch, clerk);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Review_mandate_confirms_one_real_spend_only_by_choice(bool authorize)
    {
        var (world, owner, branch, clerk) = ReviewDesk();
        var game = CampaignSimulator.ForLivePilot(world);
        var offer = Assert.Single(game.AvailableReviewers(owner));
        Assert.Equal(clerk, offer.Clerk);
        if (authorize) SavePriorities(world, "audit");
        var cash = world.Organizations[owner].Cash;
        var confidence = world.Organizations[branch].LeadershipConfidence;
        var entry = authorize ? game.ReviewWithClerk(offer) : game.ConductFinancialReview(owner);
        var finding = Assert.Single(entry.Findings);
        Assert.Equal(80m, finding.Amount);
        Assert.Equal(authorize, finding.Established);
        Assert.Equal(authorize ? offer : null, entry.Mandate);
        Assert.Equal(confidence - (authorize ? BranchPolicy.MisuseConfidenceCost : 0), world.Organizations[branch].LeadershipConfidence);
        Assert.Equal(cash, world.Organizations[owner].Cash);
        Assert.Equal(Mikhail, world.Organizations[owner].LeaderId);
        Assert.DoesNotContain(CharacterSkill.Finance, world.Characters[clerk].Skills);
        Assert.Throws<InvalidOperationException>(() => game.ReviewWithClerk(offer));
        Assert.Null(game.HistoryTextFor(entry.HistoryId, branch));
        var saved = CivicSave(world);
        var later = new CampaignSimulator(saved);
        later.AdvanceTo(offer.On.AddDays(FinancialReview.CooldownDays));
        Assert.Equal(!authorize, later.AvailableReviewers(owner).Count == 1);
        var follow = later.ConductFinancialReview(owner);
        Assert.Null(follow.TreasurerId);
        Assert.Equal(authorize ? 0 : 1, follow.Findings.Count);
        Assert.Equal(entry.Mandate, CivicSave(saved).FinancialReviews.First().Mandate);
    }

    [Fact]
    public void Review_mandate_cannot_be_forged_or_used_after_a_break_with_the_chair()
    {
        var (world, owner, branch, clerk) = ReviewDesk();
        var game = new CampaignSimulator(world);
        var offer = Assert.Single(game.AvailableReviewers(owner));
        var serial = world.IdentifierSequence;
        foreach (var falseClaim in new[] {offer with { Owner = branch }, offer with { Clerk = Mikhail },
            offer with { First = offer.Second }, offer with { On = offer.On.AddDays(1) }})
            Assert.Throws<InvalidOperationException>(() => game.ReviewWithClerk(falseClaim));
        Assert.Equal(serial, world.IdentifierSequence);
        game.SetRelationship(new(clerk, Mikhail, -12, 0, true));
        Assert.Throws<InvalidOperationException>(() => game.ReviewWithClerk(offer));
        Assert.Empty(world.FinancialReviews);
        Assert.Empty(game.AvailableReviewers(owner));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Review_mandate_shares_hours_with_earlier_accounts_and_a_future_table_shift(bool first)
    {
        var (world, owner, _, clerk) = ReviewDesk();
        var game = new CampaignSimulator(world);
        var offer = Assert.Single(game.AvailableReviewers(owner));
        var day = world.CurrentDate.AddDays(4);
        var aid = game.ScheduleCommunityEvent(owner, CommunityEventKind.Charity, CommunityEventScale.Local, day, null);
        CrewOffer Table() => game.CrewOffers(aid.Id).Single(o => o.Job.Worker == clerk && o.Job.Task == CrewTask.Table);
        if (first)
        {
            game.ReviewWithClerk(offer);
            Assert.Equal(3, Table().Assigned);
            Assert.Equal(CrewBlock.FullWeek, Table().Block);
        }
        else
        {
            Assert.Equal(2, Table().Assigned);
            game.AssignCrew(Table());
            Assert.Throws<InvalidOperationException>(() => game.ReviewWithClerk(offer));
        }
        Assert.Empty(new CampaignSimulator(CivicSave(world)).AvailableReviewers(owner));
    }

    [Fact]
    public void Review_mandate_rejects_tampered_dates_offices_sources_and_findings()
    {
        var (world, owner, _, _) = ReviewDesk();
        var game = new CampaignSimulator(world);
        var offer = Assert.Single(game.AvailableReviewers(owner));
        game.ReviewWithClerk(offer);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path, compress:false);
            var original = File.ReadAllText(path);
            foreach (var field in new[] {"Format", "Chair", "First", "Clerk", "Started", "Amount", "Copy", "Missing"})
            {
                var file = JsonNode.Parse(original)!;
                Assert.Equal(269, file["FormatVersion"]!.GetValue<int>());
                var row = file["FinancialReviews"]![0]!;
                var m = row["Mandate"]!;
                switch (field)
                {
                    case "Format": file["FormatVersion"] = 268; break;
                    case "Chair": m["Chair"] = m["Clerk"]!.DeepClone(); break;
                    case "First": m["First"] = m["Second"]!.DeepClone(); break;
                    case "Clerk": m["Clerk"] = m["Chair"]!.DeepClone(); break;
                    case "Started": m["Started"] = "2026-07-07"; break;
                    case "Amount": row["Findings"]![0]!["Amount"] = 1; break;
                    case "Copy": row["Findings"]!.AsArray().Add(row["Findings"]![0]!.DeepClone()); break;
                    default: row["Mandate"] = null; break;
                }
                File.WriteAllText(path, file.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
        });
    }
}
