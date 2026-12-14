using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Trainee_sponsorship_survives_reload_and_depends_on_live_governance(bool sponsorLeaves, bool unbookedGame)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = new OrganizationId(Guid.Parse("20000000-0000-0000-0000-000000000002"));
        var host = new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000003"));
        world.SelectOrganization(group);
        var game = CampaignSimulator.ForLivePilot(world);
        var initial = world.Characters.Keys.ToHashSet();
        game.AdvanceTo(new DateOnly(2027, 7, 10));
        game.BeginPersonalCareer(host);
        var club = world.Organizations[group].ClubId;
        var guest = Assert.Single(world.Characters.Values, c => !initial.Contains(c.Id) && c.ClubAffinity == club).Id;
        var home = world.Fixtures.Where(f => f.HomeClubId == club && f.Date > world.CurrentDate).OrderBy(f => f.Date).Take(2).ToList();
        const CareerCommitmentKind sponsor = CareerCommitmentKind.VouchForTrainee;
        foreach (var f in home)
        {
            game.BookPersonalTrip(f.Id, PersonalTravel.HomeTicket);
            game.AdvanceTo(f.Date);
            game.DoCareerChoice(CareerCommitmentKind.MeetSupporter, group, guest);
            Assert.Throws<InvalidOperationException>(() => game.DoCareerChoice(sponsor, group, guest));
        }
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        game.DoCareerChoice(CareerCommitmentKind.Mentor, group, guest);
        Assert.Throws<InvalidOperationException>(() => game.DoCareerChoice(sponsor, group, guest));
        Assert.Null(game.OpenCandidacy(group, guest));
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        if (unbookedGame)
        {
            var next = game.UpcomingMatchdays(group).First();
            game.AdvanceTo(next.Date.AddDays(-3));
        }
        var free = game.PersonalFreeHours(world.CurrentDate);
        var cash = world.Organizations[group].Cash;
        var offer = Assert.Single(game.PersonalProgressionChoices(group), c => c.Kind == sponsor);
        Assert.Null(offer.UnavailableReason);
        game.DoCareerChoice(sponsor, group, guest);
        Assert.Equal(free - 1, game.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(cash, world.Organizations[group].Cash);
        Assert.Equal(MembershipStatus.Candidate, world.Organizations[group].Members[guest]);
        Assert.Throws<InvalidOperationException>(() => game.DoCareerChoice(sponsor, group, guest));
        var bid = game.OpenCandidacy(group, guest)!;
        Assert.Equal(host, bid.Recommendation!.RecommenderId);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            var resumed = CampaignSimulator.ForLivePilot(loaded);
            Assert.True(resumed.HasTaughtNewcomer(group, guest));
            var json = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(34, json["FormatVersion"]!.GetValue<int>());
            json["FormatVersion"] = 33;
            File.WriteAllText(path, json.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
            if (sponsorLeaves) resumed.DoCareerChoice(CareerCommitmentKind.Resign, group);
            if (unbookedGame) resumed.SetPersonalMode(false);
            resumed.AdvanceTo(bid.NominatedOn.AddDays(1));
            Assert.NotNull(resumed.OpenCandidacy(group, guest));
            resumed.AdvanceTo(bid.NominatedOn.AddDays(7));
            if (unbookedGame)
            {
                var fixture = Assert.Single(loaded.Fixtures, f => f.Date == bid.NominatedOn.AddDays(3)
                    && (f.HomeClubId == club || f.AwayClubId == club));
                Assert.NotNull(fixture.Result);
                Assert.Null(resumed.MatchdayPlanFor(group, fixture.Id));
            }
            store.Save(loaded, path);
            var closed = store.Load(path);
            var result = Assert.Single(closed.MembershipCandidacies, item => item.Id == bid.Id);
            Assert.Equal(sponsorLeaves ? CandidacyStatus.Declined : CandidacyStatus.Admitted, result.Status);
            if (!sponsorLeaves) Assert.Equal(MembershipStatus.RegularMember, closed.Organizations[group].Members[guest]);
            Assert.Contains(CharacterSkill.Logistics, closed.Characters[guest].Skills);
        });
    }
}
