using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class PersonalProgressionPersistenceTests
{
    private static readonly OrganizationId North = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly OrganizationId Railway = new(Guid.Parse("20000000-0000-0000-0000-000000000002"));
    private static readonly CharacterId Nikita = new(Guid.Parse("30000000-0000-0000-0000-000000000005"));
    private static readonly CharacterId Aida = new(Guid.Parse("30000000-0000-0000-0000-000000000002"));
    private static readonly CharacterId Dmitri = new(Guid.Parse("30000000-0000-0000-0000-000000000007"));
    private static readonly CharacterId Pavel = new(Guid.Parse("30000000-0000-0000-0000-000000000003"));

    [Fact]
    public void Personal_views_use_the_same_owner_and_audience_checks_after_reload()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.BeginPersonalCareer(Nikita);
        simulator.DoCareerChoice(CareerCommitmentKind.MeetSupporter, North, Aida);
        var commitment = Assert.Single(world.Career!.Commitments);
        Assert.NotNull(simulator.PersonalCommitmentText(commitment.RecordId, Nikita));
        Assert.Null(simulator.PersonalCommitmentText(commitment.RecordId, Aida));
        Assert.Empty(simulator.PersonalHistory(Aida));

        var index = world.History.FindIndex(record => record.Id == commitment.RecordId);
        world.History[index] = world.History[index] with { RestrictedTo = new[] { Railway } };
        world.Organizations[Railway].Members[Nikita] = MembershipStatus.FormerMember;

        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            var resumed = new CampaignSimulator(loaded);

            Assert.Null(resumed.PersonalCommitmentText(commitment.RecordId, Nikita));
            Assert.Equal(loaded.Career!.StartedId, Assert.Single(resumed.PersonalHistory(Nikita)).Id);
            loaded.Organizations[Railway].Members[Nikita] = MembershipStatus.RegularMember;
            Assert.NotNull(resumed.PersonalCommitmentText(commitment.RecordId, Nikita));
            Assert.Contains(resumed.PersonalHistory(Nikita), record => record.Id == commitment.RecordId);
        });
    }

    [Fact]
    public void A_voluntary_retirement_can_end_after_a_week_without_restoring_office()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var supporter = world.Organizations[North].LeaderId!.Value;
        var simulator = CampaignSimulator.ForLivePilot(world);
        simulator.BeginPersonalCareer(supporter);
        var retiredOn = world.CurrentDate;
        simulator.DoCareerChoice(CareerCommitmentKind.Retire, North);
        Assert.Equal(retiredOn.AddDays(7), simulator.PersonalReturnAvailableOn());
        Assert.NotEqual(supporter, world.Organizations[North].LeaderId);
        Assert.Throws<InvalidOperationException>(() => simulator.DoCareerChoice(CareerCommitmentKind.ReturnToActivity, North));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            Assert.True(loaded.Career!.IsRetired);
            var resumed = CampaignSimulator.ForLivePilot(loaded);
            resumed.AdvanceTo(retiredOn.AddDays(6));
            Assert.Throws<InvalidOperationException>(() => resumed.DoCareerChoice(CareerCommitmentKind.ReturnToActivity, North));
            resumed.AdvanceTo(retiredOn.AddDays(7));
            resumed.DoCareerChoice(CareerCommitmentKind.ReturnToActivity, North);
            Assert.False(loaded.Career!.IsRetired);
            Assert.Equal(MembershipStatus.Veteran, loaded.Organizations[North].Members[supporter]);
            Assert.NotEqual(supporter, loaded.Organizations[North].LeaderId);
            Assert.Throws<InvalidOperationException>(() => resumed.DoCareerChoice(CareerCommitmentKind.ReturnToActivity, North));
            resumed.DoCareerChoice(CareerCommitmentKind.HelpGroup, North);
            store.Save(loaded, path);
            var snapshot = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(21, snapshot["FormatVersion"]!.GetValue<int>());
            var continued = store.Load(path);
            Assert.False(continued.Career!.IsRetired);
            Assert.Contains(continued.Career.Commitments, item => item.Kind == CareerCommitmentKind.ReturnToActivity);
            snapshot["FormatVersion"] = 20;
            File.WriteAllText(path, snapshot.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
        });
    }

    [Fact]
    public void A_career_earns_membership_and_authority_and_participates_in_the_existing_election()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.BeginPersonalCareer(Nikita);
        simulator.DoCareerChoice(CareerCommitmentKind.MeetSupporter, North, Aida);
        simulator.DoCareerChoice(CareerCommitmentKind.Apply, North);
        simulator.DoCareerChoice(CareerCommitmentKind.SeekSponsor, North, Aida);
        simulator.DoPersonalActivity(PersonalActionKind.Study);
        Assert.Equal(0, simulator.PersonalFreeHours(world.CurrentDate));
        Assert.False(simulator.IsPlayerControlled(North));
        var home = simulator.UpcomingPersonalFixtures().First();
        var away = simulator.UpcomingPersonalFixtures().First(fixture => fixture.AwayClubId == world.Characters[Nikita].ClubAffinity);
        simulator.BookPersonalTrip(home.Id, PersonalTravel.HomeTicket);
        simulator.BookPersonalTrip(away.Id, PersonalTravel.AwayRail);
        Assert.Throws<InvalidOperationException>(() => simulator.AdmitCandidate(North, Nikita));

        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            var resumed = new CampaignSimulator(loaded);
            resumed.AdvanceTo(new DateOnly(2026, 7, 2));
            resumed.DoPersonalActivity(PersonalActionKind.Study);
            Assert.Equal(MembershipStatus.Candidate, loaded.Organizations[North].Members[Nikita]);
            resumed.AdvanceTo(new DateOnly(2026, 7, 3));
            Assert.Equal(MembershipStatus.RegularMember, loaded.Organizations[North].Members[Nikita]);
            Assert.Equal(AdmissionRoute.Recommendation, Assert.Single(loaded.MembershipCandidacies).AdmittedBy);
            resumed.DoCareerChoice(CareerCommitmentKind.HelpGroup, North);
            resumed.AdvanceTo(new DateOnly(2026, 7, 6));
            resumed.DoPersonalActivity(PersonalActionKind.Study);
            resumed.AdvanceTo(home.Date);
            resumed.DoCareerChoice(CareerCommitmentKind.Promote, North);
            resumed.DoCareerChoice(CareerCommitmentKind.HelpGroup, North);
            resumed.AdvanceTo(away.Date.AddDays(1));
            resumed.DoCareerChoice(CareerCommitmentKind.Promote, North);
            Assert.Equal(MembershipStatus.Organizer, loaded.Organizations[North].Members[Nikita]);
            Assert.Contains(resumed.AuthorityOf(North).Single(item => item.CharacterId == Nikita).Components,
                component => component.Label == "Supporter duties" && component.Points == 6);

            resumed.DoCareerChoice(CareerCommitmentKind.StandForOffice, North);
            store.Save(loaded, path);
            var electionWorld = store.Load(path);
            var election = new CampaignSimulator(electionWorld);
            election.AdvanceTo(electionWorld.CurrentDate.AddDays(1));
            var decision = Assert.Single(electionWorld.LeadershipDecisions);
            Assert.Equal(Nikita, decision.ChallengerId);
            Assert.Equal(LeadershipApproach.Vote, decision.Outcome!.Approach);
            Assert.Equal(decision.Outcome.LeaderId, electionWorld.Organizations[North].LeaderId);
            election.DoCareerChoice(CareerCommitmentKind.Retire, North);
            election.DoCareerChoice(CareerCommitmentKind.Mentor, North, Aida);
            Assert.Equal(MembershipStatus.Veteran, electionWorld.Organizations[North].Members[Nikita]);
            Assert.True(electionWorld.Career!.IsRetired);
            Assert.False(election.IsEligibleLeader(North, Nikita));
            Assert.Equal(2, election.IndividualPassport(Nikita).Matches);
            store.Save(electionWorld, path);
            var retired = store.Load(path);
            Assert.True(retired.Career!.IsRetired);
            var veteran = new CampaignSimulator(retired);
            veteran.AdvanceTo(retired.CurrentDate.AddDays(1));
            var before = (retired.IdentifierSequence, retired.Career.Commitments.Count, retired.History.Count);
            Assert.Throws<InvalidOperationException>(() => veteran.DoCareerChoice(CareerCommitmentKind.Mentor, North, Aida));
            Assert.Equal(before, (retired.IdentifierSequence, retired.Career.Commitments.Count, retired.History.Count));
            var next = veteran.UpcomingMatchdays(North).First(f => f.HomeClubId == retired.Organizations[North].ClubId);
            veteran.SetPersonalMode(false);
            veteran.ConfirmMatchdayPlan(North, next.Id, MatchdayPlanCatalog.HomeBanner);
            veteran.AdvanceTo(next.Date);
            veteran.SetPersonalMode(true);
            veteran.DoCareerChoice(CareerCommitmentKind.Mentor, North, Aida);
            Assert.Equal(2, retired.Career.Commitments.Count(c => c.Kind == CareerCommitmentKind.Mentor));
        });
    }

    [Fact]
    public void A_failed_application_can_be_followed_by_a_same_club_move_and_personal_registration()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.FollowClubTransition(North);
        simulator.BeginPersonalCareer(Dmitri);
        simulator.DoCareerChoice(CareerCommitmentKind.Apply, North);
        simulator.AdvanceTo(new DateOnly(2026, 7, 8));
        Assert.Equal(CandidacyStatus.Declined, Assert.Single(world.MembershipCandidacies).Status);
        simulator.DoCareerChoice(CareerCommitmentKind.Apply, Railway);
        simulator.DoCareerChoice(CareerCommitmentKind.SeekSponsor, Railway, Pavel);
        var home = simulator.UpcomingPersonalFixtures().First();
        Assert.Equal(CampaignSimulator.CredentialRequired, Assert.Single(simulator.PersonalTripOffers(home.Id)).UnavailableReason);
        var before = (world.History.Count, world.Transactions.Count, simulator.PersonalFreeHours(world.CurrentDate));
        Assert.Throws<InvalidOperationException>(() => simulator.BookPersonalTrip(home.Id, PersonalTravel.HomeTicket));
        Assert.Equal(before, (world.History.Count, world.Transactions.Count, simulator.PersonalFreeHours(world.CurrentDate)));
        simulator.RegisterPersonalCredential();
        Assert.Throws<InvalidOperationException>(() => simulator.RegisterPersonalCredential());
        Assert.Equal(before.Item3 - 1, simulator.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(122m, world.PersonalBalance(Dmitri));
        Assert.Null(Assert.Single(world.ClubTransitions).Credentials.Single().SponsorId);
        Assert.Null(Assert.Single(simulator.PersonalTripOffers(home.Id)).UnavailableReason);
        simulator.BookPersonalTrip(home.Id, PersonalTravel.HomeTicket);
        simulator.AdvanceTo(home.Date);
        Assert.Equal(MembershipStatus.RegularMember, world.Organizations[Railway].Members[Dmitri]);
        Assert.Equal(MembershipStatus.FormerMember, world.Organizations[North].Members[Dmitri]);
        Assert.Equal(world.Organizations[North].ClubId, world.Characters[Dmitri].ClubAffinity);
        Assert.Single(simulator.IndividualPassport(Dmitri).Entries);

        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            Assert.Equal(2, loaded.MembershipCandidacies.Count);
            Assert.Single(Assert.Single(loaded.ClubTransitions).Credentials);
            Assert.Single(loaded.PassportStamps);
        });
    }

    [Fact]
    public void Resigning_and_joining_another_group_keeps_the_same_supporter_and_prior_attendance()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.BeginPersonalCareer(Nikita);
        simulator.DoCareerChoice(CareerCommitmentKind.Apply, North);
        simulator.DoCareerChoice(CareerCommitmentKind.SeekSponsor, North, Aida);
        var home = simulator.UpcomingPersonalFixtures().First();
        simulator.BookPersonalTrip(home.Id, PersonalTravel.HomeTicket);
        simulator.AdvanceTo(home.Date);
        Assert.Equal(MembershipStatus.RegularMember, world.Organizations[North].Members[Nikita]);
        Assert.Throws<InvalidOperationException>(() => simulator.DoCareerChoice(CareerCommitmentKind.Apply, Railway));
        simulator.DoCareerChoice(CareerCommitmentKind.Resign, North);
        simulator.DoCareerChoice(CareerCommitmentKind.MeetSupporter, Railway, Pavel);
        simulator.AdvanceTo(home.Date.AddDays(1));
        simulator.DoCareerChoice(CareerCommitmentKind.MeetSupporter, Railway, Pavel);
        simulator.DoCareerChoice(CareerCommitmentKind.Apply, Railway);
        simulator.DoCareerChoice(CareerCommitmentKind.SeekSponsor, Railway, Pavel);
        simulator.AdvanceTo(home.Date.AddDays(3));
        Assert.Equal(MembershipStatus.FormerMember, world.Organizations[North].Members[Nikita]);
        Assert.Equal(MembershipStatus.RegularMember, world.Organizations[Railway].Members[Nikita]);
        Assert.Equal(home.Id, Assert.Single(simulator.IndividualPassport(Nikita).Entries).FixtureId);
        Assert.Equal(world.Organizations[Railway].ClubId, world.Characters[Nikita].ClubAffinity);
        Assert.All(world.History.Where(item => item.Type.StartsWith("PersonalTrip", StringComparison.Ordinal)),
            item => Assert.False(simulator.IsHistoryVisibleTo(item, Railway)));
    }

    [Fact]
    public void Succession_and_the_loss_of_the_room_leave_the_project_and_fanzine_with_the_group()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var organizer = world.Organizations[North].LeaderId!.Value;
        var game = CampaignSimulator.ForLivePilot(world);
        var lease = game.RentHeadquartersRoom(North);
        var fanzine = game.PublishFanzine(North, "From the old room", "The terrace meets here every week.", 20);
        var openingDay = world.CurrentDate;
        var eventDay = openingDay.AddDays(3);
        var project = game.ScheduleCommunityEvent(North, CommunityEventKind.Culture, CommunityEventScale.Local, eventDay, null);
        game.Spend(North, world.Organizations[North].Cash, "Committed print and premises expenses");
        game.BeginPersonalCareer(organizer);
        game.DoCareerChoice(CareerCommitmentKind.Retire, North);
        game.SetPersonalMode(false);

        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var resumedWorld = store.Load(path);
            var resumed = CampaignSimulator.ForLivePilot(resumedWorld);
            Assert.Null(resumedWorld.Organizations[North].LeaderId);
            resumed.AdvanceTo(openingDay.AddDays(1));
            var vacancy = Assert.Single(resumed.PendingPlayerEvents(), item => item.DefinitionId.Value == "leadership-crisis");
            resumed.ResolveEvent(vacancy.Id, "elect-successor");
            Assert.Contains(resumedWorld.History, item => item.Type == "LeadershipVacated" && item.RelatedEntityIds.Contains(organizer.Value));
            resumed.AdvanceTo(eventDay);
            Assert.NotNull(resumedWorld.Organizations[North].LeaderId);
            Assert.NotEqual(organizer, resumedWorld.Organizations[North].LeaderId);
            Assert.Equal(lease.Decision.Id, resumedWorld.HeadquartersTenancyOn(North, eventDay)!.Id);
            Assert.NotNull(Assert.Single(resumedWorld.CommunityEvents, item => item.Id == project.Id).Outcome);

            var dueDate = openingDay.AddDays(7);
            resumed.AdvanceTo(dueDate);
            Assert.Equal(HeadquartersDecisionKind.RoomLostForArrears, resumedWorld.HeadquartersDecisions[^1].Kind);
            resumed.SetPersonalMode(true);
            resumed.DoCareerChoice(CareerCommitmentKind.ReturnToActivity, North);
            store.Save(resumedWorld, path);
            var continued = store.Load(path);
            Assert.Equal(HeadquartersPremisesKind.Informal, continued.HeadquartersPremisesOn(North, dueDate));
            Assert.Equal(MembershipStatus.Veteran, continued.Organizations[North].Members[organizer]);
            Assert.NotEqual(organizer, continued.Organizations[North].LeaderId);
            Assert.False(continued.Career!.IsRetired);
            Assert.Contains(continued.FanzineIssues, item => item.Id == fanzine.Id && item.OrganizationId == North);
            Assert.NotNull(Assert.Single(continued.CommunityEvents, item => item.Id == project.Id).Outcome);
        });
    }

    private static void WithSave(Action<string> run)
    {
        var directory = Directory.CreateTempSubdirectory("terrace-progression-");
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
