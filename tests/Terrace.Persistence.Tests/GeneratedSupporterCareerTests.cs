using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

/// <summary>
/// An ordinary player route for a supporter the live pilot generates itself: the 2027 Red Stars newcomer starts with no
/// membership, ties or background, and reaches the organizer role only through public career commands and simulated days.
///
/// Gates exercised, as implemented (see PersonalProgression.cs, PersonalCareer.cs, RecruitmentGovernance.cs):
/// <list type="bullet">
/// <item>Intake: the 2027 season opens on Saturday 10 July 2027; the newcomer is added before that day's fixtures.</item>
/// <item>Sponsor: North Stand is democratic, so any full member may vouch, but only with trust of at least 20.
/// "Spend time with" gives the member +12 trust toward the supporter, once per counterpart per day, so two days are needed.</item>
/// <item>Review: an application is reviewed from two days after it was filed, before that day's fixtures.</item>
/// <item>Active role: one workshop shift and one passport stamp since the career began.</item>
/// <item>Organizer role: two shifts, two stamps, 15 reputation (shift +5, home match +3) and three logistics study sessions.</item>
/// </list>
/// </summary>
public sealed class GeneratedSupporterCareerTests
{
    private static readonly ClubId RedStars = new(Guid.Parse("10000000-0000-0000-0000-000000000001"));
    private static readonly OrganizationId NorthStand = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly CharacterId Mikhail = new(Guid.Parse("30000000-0000-0000-0000-000000000001"));
    private static readonly DateOnly Opening2027 = new(2027, 7, 10);

    [Fact]
    public void A_generated_2027_newcomer_becomes_a_North_Stand_organizer_through_ordinary_play_and_a_reload()
    {
        // An unaltered pilot world under the live rules, advanced to the eve of the first generated intake.
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = CampaignSimulator.ForLivePilot(world);
        var authored = world.Characters.Keys.ToHashSet();
        simulator.AdvanceTo(Opening2027.AddDays(-1));
        Assert.Equal(authored, world.Characters.Keys.ToHashSet());
        Assert.Null(world.Career);

        // Opening day: the intake arrives. The Red Stars newcomer is the only new character backing the club.
        simulator.AdvanceTo(Opening2027);
        var season = world.Seasons.Single(item => item.Id == PilotLeagueCalendar.SeasonIdFor(2027));
        var slot = season.Participants.ToList().IndexOf(RedStars) + 1;
        var newcomer = Assert.Single(world.Characters.Values, item => !authored.Contains(item.Id) && item.ClubAffinity == RedStars).Id;
        Assert.Equal(SupporterIntake.CharacterIdFor(2027, slot), newcomer);
        Assert.Contains(world.History, item => item.Id == SupporterIntake.HistoryIdFor(2027, slot) && item.Type == SupporterIntake.HistoryType);
        Assert.Equal(18, world.Characters[newcomer].Age(Opening2027));
        Assert.Equal(DataProvenance.Simulated, world.Characters[newcomer].Provenance);
        Assert.Empty(world.Characters[newcomer].Skills);
        Assert.DoesNotContain(world.SupporterBackgrounds, item => item.CharacterId == newcomer);
        Assert.DoesNotContain(world.Relationships, edge => edge.From == newcomer || edge.To == newcomer);
        Assert.All(world.Organizations.Values, group => Assert.False(group.Members.ContainsKey(newcomer)));

        var homeMatches = season.FixtureIds.Select(id => world.Fixtures.Single(item => item.Id == id))
            .Where(item => item.HomeClubId == RedStars).OrderBy(item => item.Date).Take(2).ToArray();
        Assert.Equal(new[] { new DateOnly(2027, 7, 24), new DateOnly(2027, 8, 21) }, homeMatches.Select(item => item.Date));

        // Day 1, Saturday 10 July (10 free hours): start the career, meet a member, begin the course.
        Assert.Contains(simulator.CareerChoices(), item => item.Id == newcomer);
        simulator.BeginPersonalCareer(newcomer);
        var choices = simulator.PersonalProgressionChoices(NorthStand);
        Assert.Contains(choices, item => item.Kind == CareerCommitmentKind.Apply && item.UnavailableReason is null);
        Assert.DoesNotContain(choices, item => item.Kind is CareerCommitmentKind.Promote or CareerCommitmentKind.HelpGroup);
        Assert.Equal("A regular or active member can seek a role.",
            Assert.Throws<InvalidOperationException>(() => simulator.DoCareerChoice(CareerCommitmentKind.Promote, NorthStand)).Message);
        Assert.Equal("Group shifts require active membership.",
            Assert.Throws<InvalidOperationException>(() => simulator.DoCareerChoice(CareerCommitmentKind.HelpGroup, NorthStand)).Message);
        Assert.Contains(choices, item => item.Kind == CareerCommitmentKind.MeetSupporter && item.Counterpart == Mikhail && item.UnavailableReason is null);
        simulator.DoCareerChoice(CareerCommitmentKind.MeetSupporter, NorthStand, Mikhail);
        simulator.DoPersonalActivity(PersonalActionKind.Study);
        Assert.Equal(12, TrustOf(world, Mikhail, newcomer));
        Assert.Equal("This is already on today's record.",
            Assert.Throws<InvalidOperationException>(() => simulator.DoCareerChoice(CareerCommitmentKind.MeetSupporter, NorthStand, Mikhail)).Message);
        Assert.Equal(5, simulator.PersonalFreeHours(world.CurrentDate));

        // Day 2, Sunday 11 July (6 free hours): meet again, apply, and ask the member who now trusts the newcomer to vouch.
        simulator.AdvanceTo(Opening2027.AddDays(1));
        simulator.DoCareerChoice(CareerCommitmentKind.MeetSupporter, NorthStand, Mikhail);
        Assert.Equal(24, TrustOf(world, Mikhail, newcomer));
        Assert.StartsWith("Submitted an application to North Stand Collective. Review begins in 2 days",
            simulator.DoCareerChoice(CareerCommitmentKind.Apply, NorthStand));
        Assert.Equal(MembershipStatus.Candidate, world.Organizations[NorthStand].Members[newcomer]);
        var sponsorChoice = Assert.Single(simulator.PersonalProgressionChoices(NorthStand),
            item => item.Kind == CareerCommitmentKind.SeekSponsor && item.Counterpart == Mikhail);
        Assert.Null(sponsorChoice.UnavailableReason);
        Assert.Equal("Mikhail Orlov vouched for you.", simulator.DoCareerChoice(CareerCommitmentKind.SeekSponsor, NorthStand, Mikhail));
        Assert.Equal(2, simulator.PersonalFreeHours(world.CurrentDate));
        var bid = simulator.OpenCandidacy(NorthStand, newcomer)!;
        Assert.Equal(Mikhail, bid.Recommendation!.RecommenderId);
        Assert.False(bid.NominatedByNpc);

        WithSave(path =>
        {
            // A real v16 save between the application and any later responsibility; play continues only from the reload.
            var store = new JsonCampaignStore();
            store.Save(world, path);
            Assert.Equal(16, JsonNode.Parse(File.ReadAllText(path))!["FormatVersion"]!.GetValue<int>());
            world = store.Load(path);
            simulator = CampaignSimulator.ForLivePilot(world);
            var career = world.Career!;
            Assert.True(career.IsPersonalMode);
            Assert.Equal(newcomer, career.CharacterId);

            // Monday 12 July: one day after filing, the bid still awaits review.
            simulator.AdvanceTo(Opening2027.AddDays(2));
            Assert.Equal(MembershipStatus.Candidate, world.Organizations[NorthStand].Members[newcomer]);
            Assert.True(simulator.OpenCandidacy(NorthStand, newcomer)!.IsOpen);

            // Tuesday 13 July (7 free hours, part-time): admitted on Mikhail's word, then the first workshop shift and study.
            simulator.AdvanceTo(Opening2027.AddDays(3));
            Assert.Equal(MembershipStatus.RegularMember, world.Organizations[NorthStand].Members[newcomer]);
            var admitted = Assert.Single(world.MembershipCandidacies, item => item.CharacterId == newcomer);
            Assert.Equal(CandidacyStatus.Admitted, admitted.Status);
            Assert.Equal(AdmissionRoute.Recommendation, admitted.AdmittedBy);
            Assert.Equal(Opening2027.AddDays(3), admitted.ResolvedOn);
            Assert.Equal("Take one group shift and attend a match during this career first.",
                Assert.Single(simulator.PersonalProgressionChoices(NorthStand), item => item.Kind == CareerCommitmentKind.Promote).UnavailableReason);
            simulator.DoCareerChoice(CareerCommitmentKind.HelpGroup, NorthStand);
            simulator.DoPersonalActivity(PersonalActionKind.Study);
            foreach (var match in homeMatches)
                simulator.BookPersonalTrip(match.Id, PersonalTravel.HomeTicket);
            Assert.Equal(1, simulator.PersonalFreeHours(world.CurrentDate));
            Assert.Equal("Take one group shift and attend a match during this career first.",
                Assert.Throws<InvalidOperationException>(() => simulator.DoCareerChoice(CareerCommitmentKind.Promote, NorthStand)).Message);

            // Wednesday 14 July: the second shift and the third study session complete the course.
            simulator.AdvanceTo(Opening2027.AddDays(4));
            simulator.DoCareerChoice(CareerCommitmentKind.HelpGroup, NorthStand);
            simulator.DoPersonalActivity(PersonalActionKind.Study);
            Assert.Equal(PersonalCareer.EducationTarget, career.EducationSessions);
            Assert.Contains(CharacterSkill.Logistics, world.Characters[newcomer].Skills);
            Assert.Equal(10, career.Reputation);

            // Saturday 24 July: the first home match is attended, which opens the active role.
            simulator.AdvanceTo(homeMatches[0].Date);
            Assert.Contains(career.Trips.Single(item => item.FixtureId == homeMatches[0].Id).Result,
                new PersonalTripResult?[] { PersonalTripResult.Attended, PersonalTripResult.AttendedWithGroup });
            Assert.True(simulator.HasAttended(newcomer, homeMatches[0].Id));
            Assert.Equal(13, career.Reputation);
            Assert.Equal("You took an active member role in North Stand Collective.",
                simulator.DoCareerChoice(CareerCommitmentKind.Promote, NorthStand));
            Assert.Equal(MembershipStatus.ActiveMember, world.Organizations[NorthStand].Members[newcomer]);

            // Sunday 25 July: the organizer role is not yet earned (reputation 13 of 15, and at most one home match).
            simulator.AdvanceTo(homeMatches[0].Date.AddDays(1));
            Assert.Equal("Organizer requirements: two group shifts, two matches, 15 reputation and the completed logistics course.",
                Assert.Throws<InvalidOperationException>(() => simulator.DoCareerChoice(CareerCommitmentKind.Promote, NorthStand)).Message);

            // Saturday 21 August: the second home match brings reputation to 16, and the organizer role becomes available.
            simulator.AdvanceTo(homeMatches[1].Date);
            Assert.True(simulator.HasAttended(newcomer, homeMatches[1].Id));
            Assert.Equal(16, career.Reputation);
            Assert.Null(Assert.Single(simulator.PersonalProgressionChoices(NorthStand), item => item.Kind == CareerCommitmentKind.Promote).UnavailableReason);
            Assert.Equal("You became an organizer of North Stand Collective.", simulator.DoCareerChoice(CareerCommitmentKind.Promote, NorthStand));
            Assert.Equal(MembershipStatus.Organizer, world.Organizations[NorthStand].Members[newcomer]);

            var commitments = career.Commitments.Select(item => (item.Kind, item.On)).ToArray();
            var stamps = world.PassportStamps.Where(item => item.CharacterId == newcomer).Select(item => item.FixtureId).OrderBy(item => item.Value).ToArray();
            Assert.True(stamps.Length >= 2);
            Assert.Equal(new (CareerCommitmentKind, DateOnly)[]
            {
                (CareerCommitmentKind.MeetSupporter, Opening2027),
                (CareerCommitmentKind.MeetSupporter, Opening2027.AddDays(1)),
                (CareerCommitmentKind.Apply, Opening2027.AddDays(1)),
                (CareerCommitmentKind.SeekSponsor, Opening2027.AddDays(1)),
                (CareerCommitmentKind.HelpGroup, Opening2027.AddDays(3)),
                (CareerCommitmentKind.HelpGroup, Opening2027.AddDays(4)),
                (CareerCommitmentKind.Promote, homeMatches[0].Date),
                (CareerCommitmentKind.Promote, homeMatches[1].Date)
            }, commitments);

            // The role, the attendance record and every decision survive a second save and reload.
            store.Save(world, path);
            var restored = store.Load(path);
            Assert.Equal(MembershipStatus.Organizer, restored.Organizations[NorthStand].Members[newcomer]);
            Assert.Equal(stamps, restored.PassportStamps.Where(item => item.CharacterId == newcomer).Select(item => item.FixtureId).OrderBy(item => item.Value));
            Assert.Equal(commitments, restored.Career!.Commitments.Select(item => (item.Kind, item.On)));
            Assert.Equal(career.Trips.Select(item => (item.FixtureId, item.Result)), restored.Career.Trips.Select(item => (item.FixtureId, item.Result)));
            var restoredBid = Assert.Single(restored.MembershipCandidacies, item => item.CharacterId == newcomer);
            Assert.Equal((CandidacyStatus.Admitted, AdmissionRoute.Recommendation, Mikhail),
                (restoredBid.Status, restoredBid.AdmittedBy!.Value, restoredBid.Recommendation!.RecommenderId));
            Assert.Equal((16, PersonalCareer.EducationTarget), (restored.Career.Reputation, restored.Career.EducationSessions));
            Assert.Contains(restored.History, item => item.Id == SupporterIntake.HistoryIdFor(2027, slot));
            // Organizers may ask for a leadership decision: the next responsibility is now offered through the same gates.
            Assert.Contains(CampaignSimulator.ForLivePilot(restored).PersonalProgressionChoices(NorthStand),
                item => item.Kind == CareerCommitmentKind.StandForOffice);
        });
    }

    private static int TrustOf(WorldState world, CharacterId from, CharacterId to) =>
        world.Relationships.Single(edge => edge.From == from && edge.To == to).Trust;

    private static void WithSave(Action<string> run)
    {
        var directory = Directory.CreateTempSubdirectory("terrace-generated-career-");
        try
        {
            run(Path.Combine(directory.FullName, "campaign.json"));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
