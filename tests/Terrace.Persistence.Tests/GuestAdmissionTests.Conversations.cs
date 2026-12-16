using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class GuestAdmissionTests
{
    private static CareerChoice Meeting(CampaignSimulator sim, OrganizationId group, CharacterId guest) =>
        sim.PersonalProgressionChoices(group).Single(c => c.Kind == CareerCommitmentKind.MeetSupporter && c.Counterpart == guest);

    [Theory]
    [InlineData(true,false)]
    [InlineData(false,false)]
    [InlineData(true,true)]
    public void APrintTableWithAnAwayWitnessIsAnIndependentAppointment(bool organizer, bool met)
    {
        var (world, sim, a, _, match, _) = Start();
        var actor = world.Career!.CharacterId;
        var owner = world.Organizations[a];
        var host = organizer ? owner.LeaderId!.Value : owner.Members.Keys.First(id => id != owner.LeaderId);
        world.Characters[host].Skills.Add(CharacterSkill.CulturalWork);
        Pay(world,sim,a,match);
        sim.BookPersonalTrip(match.Id,PersonalTravel.AwayRail);
        sim.AdvanceTo(match.Date.AddDays(1));
        if (met) sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,a,host);
        sim.AdvanceTo(match.Date.AddDays(4));
        var today = world.CurrentDate;
        var invitation = Meeting(sim,a,host).GuestInvitation!;
        Assert.Equal(met ? GuestInvitation.Previous : organizer ? null : GuestInvitation.Familiar, invitation.Block);
        var offer = sim.PreviewCitySession(a,CityActivity.PrintTable,today);
        Assert.Null(offer.Block);
        Assert.Equal(host,offer.Host);
        var hours = sim.PersonalFreeHours(today);
        var cash = world.PersonalBalance(actor);
        var local = sim.AttendCitySession(offer);
        Assert.Equal(hours - CityVisit.Hours,sim.PersonalFreeHours(today));
        Assert.Equal(cash - offer.Cost,world.PersonalBalance(actor));
        Assert.Throws<InvalidOperationException>(() => sim.AttendCitySession(offer));
        var reopened = Reload(world);
        var meeting = Assert.Single(reopened.Career!.Commitments,c => c.RecordId == local.Meeting);
        Assert.Null(meeting.Subject);
        Assert.Equal("CareerCommitment",reopened.History.Single(e => e.Id == meeting.RecordId).Type);
        Assert.Equal(met ? 1 : 0,reopened.History.Count(e => e.Type == GuestConversation.Evidence));
        Assert.Single(reopened.Career.CityVisits!);
    }

    [Fact]
    public void Actual_shared_admission_opens_a_private_introduction_without_creating_trust()
    {
        var (world, sim, a, b, match, _) = Start();
        var actor = world.Career!.CharacterId;
        var leader = world.Organizations[a].LeaderId!.Value;
        var member = world.Organizations[a].Members.Keys.First(c => c != leader);
        Pay(world, sim, a, match);
        Pay(world, sim, b, match);
        sim.BookPersonalTrip(match.Id, PersonalTravel.AwayRail);
        Assert.Null(Meeting(sim, a, leader).GuestInvitation);
        sim.AdvanceTo(match.Date);
        Assert.Equal(GuestInvitation.Later, Meeting(sim, a, leader).GuestInvitation!.Block);
        sim.AdvanceTo(match.Date.AddDays(1));
        var absent = world.Organizations[b].Members.Keys.First(c => !world.PassportStamps.Any(s => s.CharacterId == c));
        Assert.Null(Meeting(sim, b, absent).GuestInvitation);
        Assert.Equal(GuestInvitation.Familiar, Meeting(sim, a, member).GuestInvitation!.Block);
        Assert.Throws<InvalidOperationException>(() => sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter, a, member));
        var now = world.CurrentDate;
        var before = sim.PersonalFreeHours(now);
        var cash = world.PersonalBalance(actor);
        Assert.Null(Meeting(sim, a, leader).UnavailableReason);
        Assert.Empty(world.Relationships.Where(r => r.From == actor || r.To == actor));
        var text = sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter, a, leader);
        Assert.Equal(before - 2, sim.PersonalFreeHours(now));
        Assert.Equal(cash, world.PersonalBalance(actor));
        Assert.False(world.Organizations[a].Members.ContainsKey(actor));
        var reopened = Reload(world);
        var live = CampaignSimulator.ForLivePilot(reopened);
        var receipt = Assert.Single(reopened.Career!.Commitments);
        Assert.Equal(match.Id.Value, receipt.Subject);
        Assert.Equal(text, live.PersonalCommitmentText(receipt.RecordId, actor));
        Assert.Null(live.PersonalCommitmentText(receipt.RecordId, leader));
        var ownStamp = live.PersonalMeetingStamp(receipt.RecordId, actor);
        Assert.NotNull(ownStamp);
        Assert.Equal(match.Id, ownStamp.FixtureId);
        Assert.Equal(actor, ownStamp.CharacterId);
        Assert.NotNull(ownStamp.PersonalTripId);
        Assert.Null(live.PersonalMeetingStamp(receipt.RecordId, leader));
        Assert.Null(live.PersonalMeetingStamp(ownStamp.HistoryId, actor));
        Assert.Empty(reopened.History.Single(h => h.Id == receipt.RecordId).RestrictedTo!);
        Assert.Contains(new Relationship(actor,leader,0,0,true),reopened.Relationships);
        Assert.Contains(new Relationship(leader,actor,0,0,true),reopened.Relationships);
        live.AdvanceTo(now.AddDays(1));
        Assert.Equal(GuestInvitation.Previous, Meeting(live, a, leader).GuestInvitation!.Block);
        Assert.Throws<InvalidOperationException>(() => live.DoCareerChoice(CareerCommitmentKind.MeetSupporter,a,leader));
        Assert.Throws<InvalidDataException>(() => Reload(world,j => j["PersonalCareer"]!["Commitments"]![0]!["Subject"] = null));
        Assert.Throws<InvalidDataException>(() => Reload(world,j => j["PersonalCareer"]!["Commitments"]![0]!["Hours"] = 1));
        Assert.Throws<InvalidDataException>(() => Reload(world,j => j["History"]!.AsArray()
            .Single(h => h!["Type"]!.GetValue<string>() == GuestConversation.Evidence)!["RelatedEntityIds"]![5] = actor.Value));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Repeated_trip_and_suitable_personal_evidence_can_change_one_participants_affinity(bool interested, int gain)
    {
        var (world, sim, a, _, match, next) = Start();
        var actor = world.Career!.CharacterId;
        var leader = world.Organizations[a].LeaderId!.Value;
        var member = world.Organizations[a].Members.Keys.First(c => c != leader);
        world.Characters[leader].Skills.Add(interested ? CharacterSkill.Logistics : CharacterSkill.CulturalWork);
        Pay(world,sim,a,match);
        sim.BookPersonalTrip(match.Id,PersonalTravel.AwayRail);
        sim.AdvanceTo(match.Date.AddDays(1));
        sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,a,leader);
        Pay(world,sim,a,next);
        sim.BookPersonalTrip(next.Id,PersonalTravel.AwayExpress);
        sim.AdvanceTo(next.Date.AddDays(1));
        Assert.Equal(GuestTopic.Introduction,Meeting(sim,a,member).GuestInvitation!.Topic);
        Assert.Null(Meeting(sim,a,member).UnavailableReason);
        Assert.Equal(GuestInvitation.Notes,Meeting(sim,a,leader).GuestInvitation!.Block);
        sim.FilePassportKeepsake(match.Id, PassportKeepsakeKind.TravelNotes, "Earlier visit");
        Assert.Equal(GuestInvitation.Notes,Meeting(sim,a,leader).GuestInvitation!.Block);
        sim.FilePassportKeepsake(next.Id, PassportKeepsakeKind.TravelNotes, "Second visit");
        Assert.Equal(GuestTopic.Album,Meeting(sim,a,leader).GuestInvitation!.Topic);
        sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,a,leader);
        var resumed = Reload(world);
        Assert.Contains(new Relationship(leader,actor,0,gain,true),resumed.Relationships);
        Assert.Contains(new Relationship(actor,leader,0,0,true),resumed.Relationships);
        Assert.Equal(2,resumed.Career!.Commitments.Count);
        var live = CampaignSimulator.ForLivePilot(resumed);
        Assert.Equal(match.Id, live.PersonalMeetingStamp(resumed.Career.Commitments[0].RecordId, actor)!.FixtureId);
        Assert.Equal(next.Id, live.PersonalMeetingStamp(resumed.Career.Commitments[1].RecordId, actor)!.FixtureId);
        Assert.Throws<InvalidDataException>(() => Reload(world,j => j["History"]!.AsArray()
            .Last(h => h!["Type"]!.GetValue<string>() == GuestConversation.Evidence)!["RelatedEntityIds"]![6] =
            world.Career.Keepsakes![0].HistoryId.Value));
    }

    [Fact]
    public void Consent_remaining_time_and_locality_are_rechecked_and_the_invitation_expires()
    {
        var (world, sim, a, _, match, _) = Start();
        var actor = world.Career!.CharacterId;
        var leader = world.Organizations[a].LeaderId!.Value;
        Pay(world,sim,a,match);
        sim.BookPersonalTrip(match.Id,PersonalTravel.AwayRail);
        sim.AdvanceTo(match.Date.AddDays(1));
        Assert.Null(Meeting(sim,a,leader).UnavailableReason);
        world.Relationships.Add(new Relationship(leader,actor,-1,0,false));
        Assert.Equal(GuestInvitation.Declined,Meeting(sim,a,leader).UnavailableReason);
        Assert.Throws<InvalidOperationException>(() => sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,a,leader));
        world.Relationships.RemoveAt(world.Relationships.Count-1);
        var original = world.Characters[leader];
        world.Characters[leader] = original with { Locality = "Another town" };
        Assert.Equal(GuestInvitation.Local,Meeting(sim,a,leader).UnavailableReason);
        Assert.Throws<InvalidOperationException>(() => sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,a,leader));
        world.Characters[leader] = original;
        sim.DoPersonalActivity(PersonalActionKind.Study);
        Assert.True(sim.PersonalFreeHours(world.CurrentDate) < 2);
        Assert.Throws<InvalidOperationException>(() => sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,a,leader));
        sim.AdvanceTo(match.Date.AddDays(15));
        Assert.Equal(GuestInvitation.Expired,Meeting(sim,a,leader).GuestInvitation!.Block);
        Assert.Throws<InvalidOperationException>(() => sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,a,leader));
        Assert.Empty(Reload(world).Career!.Commitments);
    }

    [Theory]
    [InlineData(3, 3)]
    [InlineData(9, 0)]
    public void A_witness_of_delegated_transport_can_respond_to_the_actual_outcome(int size, int trust)
    {
        var (world, sim, a, _, match, next) = Start(first: size);
        var actor = world.Career!.CharacterId;
        var leader = world.Organizations[a].LeaderId!.Value;
        world.Characters[actor].Skills.Add(CharacterSkill.Logistics);
        world.Organizations[a].Members.Add(actor, MembershipStatus.RegularMember);
        sim.BookPersonalTrip(match.Id, PersonalTravel.AwayRail);
        Pay(world, sim, a, match);
        sim.AdvanceTo(match.Date.AddDays(1));
        sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter, a, leader);
        sim.AdvanceTo(match.Date.AddDays(2));
        sim.BookPersonalTrip(next.Id, PersonalTravel.AwayExpress);
        var offer = sim.PersonalGroupTravelOffers(a, next.Id).Single(q => q.Option.Id == MatchdayPlanCatalog.AwayCharter);
        Assert.Equal(sim.GuestTickets(next.Id, a)!.ForGroups, offer.GuestLimit);
        Assert.Null(offer.UnavailableReason);
        var booking = sim.ArrangePersonalGroupTravel(a, next.Id, offer.Option.Id);
        sim.AdvanceTo(next.Date.AddDays(1));
        var review = Meeting(sim, a, leader);
        Assert.Equal(GuestTopic.TravelDuty, review.GuestInvitation!.Topic);
        Assert.Equal(booking.Id, review.GuestInvitation.Visit.Theirs.PlanId);
        var before = world.Relationships.Single(t => t.From == leader && t.To == actor);
        sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter, a, leader);
        var resumed = Reload(world);
        Assert.Contains(before.WithDelta(trust, 0), resumed.Relationships);
        Assert.Single(resumed.Career!.Duties!);
    }
}
