using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void CityConsent_an_alternate_can_host_but_cannot_answer_for_a_declining_regular()
    {
        var (world, sim, request) = AccountStart();
        var group = world.SelectedOrganizationId!.Value;
        var reader = request.Reader;
        sim.ReplyToAccountRequest(request, true);
        var other = new CharacterId(world.NextDeterministicGuid());
        world.Characters[other] = world.Characters[reader] with { Id = other, Name = "Print volunteer" };
        world.Organizations[group].Members[other] = MembershipStatus.RegularMember;
        CitySession Print() => sim.PreviewCitySession(group, CityActivity.PrintTable, world.CurrentDate);
        Assert.Equal(other, sim.AttendCitySession(Print()).Host);
        sim.AdvanceTo(new DateOnly(2026, 7, 22));
        Assert.Equal(reader, sim.AttendCitySession(Print()).Host);
        sim.AdvanceTo(new DateOnly(2026, 7, 23));
        sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter, group, other);
        sim.AdvanceTo(new DateOnly(2026, 7, 29));

        var session = Print();
        Assert.Null(session.Block);
        Assert.Equal(other, session.Host);
        Assert.Contains(reader, session.Crew);
        var regular = Assert.Single(sim.CityCircle(group, CityActivity.PrintTable, world.CurrentDate));
        Assert.Equal(other, regular.Person);
        var denied = sim.PreviewCitySession(group, CityActivity.PrintTable, world.CurrentDate, reader);
        Assert.Equal(CityBlock.Contact, denied.Block);
        Assert.Equal(reader, denied.Host);
        Assert.Throws<InvalidOperationException>(() => sim.AttendCitySession(denied));
        Assert.Equal(other, sim.AttendCitySession(session).Host);
        Assert.Equal(ContactStance.WaitingForReply, sim.ContactAfterBreach(reader)!.Stance);
    }

    [Fact]
    public void CityConsent_a_public_table_cannot_offer_a_host_who_declines_a_private_meeting()
    {
        var (world, sim, request) = AccountStart();
        var group = world.SelectedOrganizationId!.Value;
        sim.ReplyToAccountRequest(request, true);
        sim.AdvanceTo(new DateOnly(2026, 7, 29));
        var host = request.Reader;
        CitySession Print() => sim.PreviewCitySession(group, CityActivity.PrintTable, world.CurrentDate);
        void Unavailable()
        {
            var offer = Print();
            var payments = world.Transactions.Count;
            var hours = sim.PersonalFreeHours(world.CurrentDate);
            Assert.Equal(host, offer.Host);
            Assert.Throws<InvalidOperationException>(() => sim.AttendCitySession(offer));
            Assert.Equal(payments, world.Transactions.Count);
            Assert.Equal(hours, sim.PersonalFreeHours(world.CurrentDate));
            Assert.Equal(CityBlock.Contact, offer.Block);
            Assert.Equal(CityBlock.Contact, sim.PreviewCitySession(group, CityActivity.PrintTable,
                world.CurrentDate.AddDays(7)).Block);
            Assert.DoesNotContain(sim.PreviewPersonalWeek().Dates, d =>
                d.Local?.Host == host && d.Local.Day == world.CurrentDate);
        }
        Unavailable();
        SavePriorities(world, "city-wait");
        sim.SendPrivateAccount(world.Career!.LettersHome!.Single(), "The missing report.");
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        sim.DiscussBrokenPromise(sim.ContactAfterBreach(host)!.Conversation);
        sim.AdvanceTo(new DateOnly(2026, 8, 5));
        Assert.Equal(ContactStance.Rebuilding, sim.ContactAfterBreach(host)!.Stance);
        Unavailable();
        SavePriorities(world, "city-rebuild");
        var home = sim.UpcomingPersonalFixtures().First();
        sim.BookPersonalTrip(home.Id, PersonalTravel.HomeTicket);
        sim.AdvanceTo(new DateOnly(2026, 8, 12));
        Assert.Equal(ContactStance.Reconnected, sim.ContactAfterBreach(host)!.Stance);
        Assert.Null(Print().Block);
        SavePriorities(world, "city-return");
        var visit = sim.AttendCitySession(Print());
        Assert.Equal(host, visit.Host);
        Assert.Equal(visit.Receipt, Assert.Single(ReopenMotion(world).Career!.CityVisits!).Receipt);
    }
}
