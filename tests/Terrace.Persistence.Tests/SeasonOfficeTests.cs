using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class SeasonOfficeTests
{
    private static WorldState Reload(WorldState world)
    {
        var path = Path.Join(Path.GetTempPath(), $"terrace-office-{Guid.NewGuid():N}.json");
        var store = new JsonCampaignStore();
        try { store.Save(world, path); return store.Load(path); }
        finally { File.Delete(path); }
    }

    private static void Agenda(WorldState world, CampaignSimulator sim)
    {
        foreach (var ev in sim.PendingPlayerEvents())
        {
            var choice = world.EventDefinitions[ev.DefinitionId].Choices
                .FirstOrDefault(c => sim.ChoiceUnavailableReason(ev.Id, c.Id) == null);
            if (choice != null) sim.ResolveEvent(ev.Id, choice.Id);
        }
    }

    private static void Visit(WorldState world, CampaignSimulator sim, Fixture fixture)
    {
        var id = world.SelectedOrganizationId!.Value;
        sim.AdvanceTo(fixture.Date.AddDays(-1));
        Agenda(world, sim);
        var best = sim.PreviewMatchdayOptions(id, fixture.Id).Where(q => q.UnavailableReason == null)
            .OrderByDescending(q => q.ProjectedAttendance).ThenBy(q => q.Option.Cost).First();
        sim.ConfirmMatchdayPlan(id, fixture.Id, best.Option.Id);
        sim.AdvanceTo(fixture.Date);
        Assert.Equal(best.ProjectedAttendance, sim.MatchdayPlanFor(id, fixture.Id)!.Outcome!.Attendance);
    }

    private static WorldState FirstSeason()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var id = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        Assert.Empty(sim.AvailableDelegates(id));
        foreach (var p in sim.RecruitmentProspects(id))
            if (sim.NominationUnavailableReason(id, p.Id) == null) sim.Execute(new NominateCandidateCommand(id, p.Id));
        foreach (var fixture in sim.UpcomingMatchdays(id).ToArray())
        {
            Visit(world, sim, fixture);
            foreach (var candidate in sim.PendingCandidates(id))
                if (sim.AdmissionUnavailableReason(id, candidate.Id) == null)
                    sim.Execute(new AdmitCandidateCommand(id, candidate.Id));
        }
        sim.AdvanceTo(new DateOnly(2027, 7, 1));
        return Reload(world);
    }

    [Fact]
    public void Volunteer_needs_real_work_and_a_seat_and_cannot_sign_twice()
    {
        var world = FirstSeason();
        var id = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        foreach (var fixture in sim.UpcomingMatchdays(id).ToArray()) Visit(world, sim, fixture);
        sim.AdvanceTo(new DateOnly(2028, 7, 1));
        var group = world.Organizations[id];
        Assert.Throws<InvalidOperationException>(() => sim.SetTravelDelegate(id, group.LeaderId));
        var lead = sim.AvailableDelegates(id).First();
        var cash = group.Cash;
        sim.SetTravelDelegate(id, lead);
        world = Reload(world);
        sim = CampaignSimulator.ForLivePilot(world);
        Assert.Equal(lead, sim.TravelDelegate(id));
        Assert.Throws<InvalidOperationException>(() => sim.SetTravelDelegate(id, lead));
        Assert.Equal(cash, world.Organizations[id].Cash);
        foreach (var away in sim.UpcomingMatchdays(id).Where(f => f.AwayClubId == group.ClubId).Take(2).ToArray())
        {
            Visit(world, sim, away);
            Assert.Contains(lead, sim.MatchdayPlanFor(id, away.Id)!.Outcome!.Attendees);
        }
        world = Reload(world);
        Assert.Equal(2, world.History.Count(h => h.Type == SeasonOffice.Delivered));
        Assert.Equal(MembershipStatus.Organizer, world.Organizations[id].Members[lead]);
        Assert.Contains(CharacterSkill.Logistics, world.Characters[lead].Skills);
        sim = CampaignSimulator.ForLivePilot(world);
        sim.SetTravelDelegate(id, null);
        Assert.Throws<InvalidOperationException>(() => sim.SetTravelDelegate(id, null));
        Assert.Null(CampaignSimulator.ForLivePilot(Reload(world)).TravelDelegate(id));

        var index = world.History.FindIndex(h => h.Type == SeasonOffice.Delivered);
        var note = world.History[index];
        world.History[index] = note with { Type = SeasonOffice.FollowUp };
        Assert.Throws<InvalidDataException>(() => Reload(world));
        world.History[index] = note with { RestrictedTo = null };
        Assert.Throws<InvalidDataException>(() => Reload(world));
        world.History[index] = note with { RelatedEntityIds = note.RelatedEntityIds.Take(3).ToArray() };
        Assert.Throws<InvalidDataException>(() => Reload(world));
    }

    [Fact]
    public void A_paid_rail_place_rotates_without_displacing_the_chair_or_the_working_contact()
    {
        var world = FirstSeason();
        var id = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        var club = world.Organizations[id].ClubId;
        var chair = world.Organizations[id].LeaderId!.Value;
        var away = sim.UpcomingMatchdays(id).Where(f => f.AwayClubId == club).Take(2).ToArray();
        var previous = new HashSet<CharacterId>();
        foreach (var game in away)
        {
            sim.AdvanceTo(game.Date.AddDays(-2));
            Agenda(world,sim);
            var paid = sim.ConfirmMatchdayPlan(id, game.Id, MatchdayPlanCatalog.AwayRail);
            var projected = sim.ProjectedMatchdayMembers(id, game.Id).Take(paid.Capacity!.Value).ToArray();
            Assert.Contains(chair, projected);
            Assert.DoesNotContain(projected, previous.Contains);
            var cash = world.Organizations[id].Cash;
            world = Reload(world);
            sim = CampaignSimulator.ForLivePilot(world);
            sim.AdvanceTo(game.Date);
            var trip = sim.MatchdayPlanFor(id,game.Id)!.Outcome!;
            Assert.Equal(projected, trip.Attendees);
            Assert.Equal(cash, world.Organizations[id].Cash);
            previous = trip.Attendees.Where(k => k != chair).ToHashSet();
            Assert.NotEmpty(previous);
        }
    }

    [Fact]
    public void Coordination_is_limited_by_actual_shared_trips_and_officer_skill()
    {
        var world = FirstSeason();
        var id = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        foreach (var game in sim.UpcomingMatchdays(id).ToArray()) Visit(world, sim, game);
        sim.AdvanceTo(new DateOnly(2028, 7, 1));
        var lead = sim.AvailableDelegates(id).First();
        var next = sim.UpcomingMatchdays(id).First(f => f.AwayClubId == world.Organizations[id].ClubId);
        sim.SetTravelDelegate(id, lead);
        var work = sim.TravelWorkload(id,next.Id);
        Assert.Equal(SeasonOffice.Delivered,work.Result);
        Assert.Equal(world.Characters[lead].Skills.Contains(CharacterSkill.Logistics) ? 4 : 2,work.LeadExtra);
        Assert.InRange(work.Sections,0,work.LeadExtra == 4 ? 3 : 1);
        Assert.Equal(work, CampaignSimulator.ForLivePilot(Reload(world)).TravelWorkload(id,next.Id));
        sim.SetTravelDelegate(id,null);
        Assert.Equal(0, sim.TravelWorkload(id,next.Id).LeadExtra);
        Assert.Equal(0, sim.TravelWorkload(id,next.Id).Sections);
    }

    [Fact]
    public void Only_the_named_officers_recent_distinct_missed_paid_names_reserve_contacts()
    {
        // Controlled evidence projection. The paired campaign runner separately
        // checks the production writer, archive and byte-identical reloads.
        var world = FirstSeason();
        var id = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        foreach (var game in sim.UpcomingMatchdays(id).ToArray()) Visit(world, sim, game);
        sim.AdvanceTo(new DateOnly(2028, 7, 1));
        var lead = sim.AvailableDelegates(id).First();
        var next = sim.UpcomingMatchdays(id).First(f => f.AwayClubId == world.Organizations[id].ClubId);
        sim.SetTravelDelegate(id, lead);
        var original = sim.TravelWorkload(id, next.Id);
        var budget = SeasonOffice.ContactLimit(world.Characters[lead]);
        Assert.Equal(budget, original.LeadExtra);
        var names = world.Organizations[id].Members.Keys.Where(k => k != lead).Select(k => k.Value).Take(budget).ToArray();
        void Minutes(int days, Guid? person, params Guid[] missing)
        {
            var day = next.Date.AddDays(-days);
            var visit = Guid.NewGuid();
            if (person != null) world.History.Add(new HistoricalEvent(new EventId(Guid.NewGuid()), day,
                SeasonOffice.Delivered, "Test duty", [id.Value, person.Value, visit, Guid.NewGuid()]));
            world.History.Add(new HistoricalEvent(new EventId(Guid.NewGuid()), day,
                SeasonOffice.Short, "Test missed places", [id.Value, visit, ..missing]));
        }
        Minutes(36, lead.Value, names);
        Minutes(0, lead.Value, names);
        Minutes(28, null, names);
        Minutes(28, names[0], names[1..]);
        Assert.Equal(original.LeadExtra, sim.TravelWorkload(id, next.Id).LeadExtra);
        Minutes(35, lead.Value, names[0]);
        Minutes(28, lead.Value, names[0]);
        Assert.Equal(budget - 1, sim.TravelWorkload(id, next.Id).LeadExtra);
        Minutes(14, lead.Value, names[1..]);
        sim.SetTravelDelegate(id, null);
        sim.SetTravelDelegate(id, lead);
        var waiting = sim.TravelWorkload(id, next.Id);
        Assert.Equal(SeasonOffice.FollowUp, waiting.Result);
        Assert.Equal(0, waiting.Sections);
        Assert.Equal(0, waiting.LeadExtra);
        Assert.Equal(original.Council, waiting.Council);
        Assert.Equal(budget, SeasonOffice.PendingContacts(world.History, id, next.Date)[lead.Value]);
        Assert.Empty(SeasonOffice.PendingContacts(world.History, id, next.Date.AddDays(36)));
    }

    [Theory]
    [InlineData(true, SeasonOffice.Failed)]
    [InlineData(false, SeasonOffice.Refused)]
    public void Lost_availability_or_trust_defeats_an_order_without_a_refund(bool absent, string outcome)
    {
        var world = FirstSeason();
        var id = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        foreach (var fixture in sim.UpcomingMatchdays(id).ToArray()) Visit(world, sim, fixture);
        sim.AdvanceTo(new DateOnly(2028, 7, 1));
        var group = world.Organizations[id];
        var away = sim.UpcomingMatchdays(id).First(f => f.AwayClubId == group.ClubId);
        sim.AdvanceTo(away.Date.AddDays(-1));
        Agenda(world, sim);
        var lead = sim.AvailableDelegates(id).First();
        sim.SetTravelDelegate(id, lead);
        sim.ConfirmMatchdayPlan(id, away.Id, MatchdayPlanCatalog.AwayRail);
        var cash = world.Organizations[id].Cash;
        if (absent) sim.ChangeMembershipStatus(id, lead, MembershipStatus.InactiveMember);
        else
        {
            // A controlled trust shock, isolated from the booking and price.
            var chair = group.LeaderId!.Value;
            var at = world.Relationships.FindIndex(r => r.From == lead && r.To == chair);
            if (at >= 0) world.Relationships[at] = world.Relationships[at] with { Trust = -10 };
            else world.Relationships.Add(new Relationship(lead, chair, -10, 0, true));
        }
        world = Reload(world);
        sim = CampaignSimulator.ForLivePilot(world);
        Assert.DoesNotContain(lead, sim.AvailableDelegates(id));
        sim.AdvanceTo(away.Date);
        world = Reload(world);
        var note = Assert.Single(world.History, h => h.Type == outcome);
        Assert.Equal(lead.Value, note.RelatedEntityIds.ElementAt(1));
        Assert.DoesNotContain(world.History, h => h.Type == SeasonOffice.Delivered);
        Assert.Equal(cash, world.Organizations[id].Cash);
        Assert.Null(world.MatchdayPlans.Single(p => p.OrganizationId == id && p.FixtureId == away.Id).Cancellation);
    }

    [Fact]
    public void Advance_payment_is_not_a_second_bill_and_real_work_informs_the_budget()
    {
        var world = FirstSeason();
        var id = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        var date = world.CurrentDate.AddDays(1);
        var before = sim.DuesPlan(id, date);
        Assert.True(before.AnnualWork > 0);
        var home = sim.UpcomingMatchdays(id).First(f => f.HomeClubId == world.Organizations[id].ClubId);
        var paid = sim.ConfirmMatchdayPlan(id, home.Id, MatchdayPlanCatalog.HomeBanner);
        Assert.Equal(before, sim.DuesPlan(id, date));
        sim.PublishFanzine(id, "Club", "The group's next issue after the opening season", 20);
        var after = CampaignSimulator.ForLivePilot(Reload(world)).DuesPlan(id, date);
        Assert.Equal(before.AnnualWork + 30m, after.AnnualWork);
        Assert.Equal(before.Bills, after.Bills);
        Assert.True(paid.Cost > 0);
        Assert.Equal(6 * world.MonthlyDues(world.Organizations[id], date), after.PauseAt - after.Floor);
    }

    [Fact]
    public void Repeated_appeals_need_a_real_gap_in_the_same_fund()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var id = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        for (var i = 0; i < 4; i++)
        {
            sim.HoldFundraiser(id, CommunityEventCatalog.FundingPurpose);
            sim.AdvanceTo(world.CurrentDate.AddDays(BranchPolicy.FundraiserCooldownDays));
        }
        world = Reload(world);
        sim = CampaignSimulator.ForLivePilot(world);
        var count = world.Transactions.Count;
        Assert.Equal(CampaignSimulator.FundCovered, sim.FundraiserUnavailableReason(id, CommunityEventCatalog.FundingPurpose));
        Assert.Throws<InvalidOperationException>(() => sim.HoldFundraiser(id, CommunityEventCatalog.FundingPurpose));
        Assert.Equal(count, world.Transactions.Count);
        Assert.Null(sim.FundraiserUnavailableReason(id, BranchPolicy.LocalBanner));
        var gift = world.RestrictedFunds.Single(f => f.HolderId == id);
        sim.ScheduleCommunityEvent(id, CommunityEventKind.Culture, CommunityEventScale.Local,
            world.CurrentDate.AddDays(3), gift.Id);
        Assert.Null(sim.FundraiserUnavailableReason(id, CommunityEventCatalog.FundingPurpose));
    }
}
