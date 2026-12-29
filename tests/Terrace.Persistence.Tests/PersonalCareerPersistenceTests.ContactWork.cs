using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ContactWork_distinguishes_teaching_from_a_declined_referral(bool teach)
    {
        var (world, sim, _) = ReferralStart();
        var invitation = sim.PendingTeachingInvitation()!;
        var peer = invitation.Letter.Learner;
        var me = world.Career!.CharacterId;
        sim.AnswerTeachingInvitation(invitation, teach);
        var saved = ReopenMotion(world);
        var journal = CampaignSimulator.ForLivePilot(saved);
        var book = journal.ReadContactBook(me, peer);
        Assert.Null(journal.ReadContactBook(peer, me));
        if (!teach)
        {
            Assert.Null(book);
            return;
        }
        var fact = Assert.Single(book!.Sources);
        Assert.Equal(ContactSource.Lesson, fact.Reason);
        Assert.Equal(saved.Career!.Commitments.Last().RecordId, fact.Source);
        Assert.Equal(1, book.Cooperation);
        Assert.Equal(1, book.Familiarity);
        Assert.Equal(0, book.RespectGiven);
        journal.SetPersonalMode(false);
        Assert.Null(journal.ReadContactBook(me, peer));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ContactWork_counts_a_paid_introduction_and_extra_shift_as_one_day(bool stay)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        var visit = sim.AttendCitySession(sim.PreviewCitySession(group, CityActivity.PrintTable, world.CurrentDate));
        Assert.Equal(0, sim.ReadContactBook(Nikita, visit.Host)!.Cooperation);
        sim.AnswerCityInvitation(sim.CurrentCityInvitation()!, stay);
        var after = CampaignSimulator.ForLivePilot(ReopenMotion(world));
        var book = after.ReadContactBook(Nikita, visit.Host)!;
        var fact = Assert.Single(book.Sources);
        Assert.Equal(visit.Meeting, fact.Source);
        Assert.Equal(stay, fact.Worked);
        Assert.Equal(1, book.Familiarity);
        Assert.Equal(stay ? 1 : 0, book.Cooperation);
        Assert.Equal(0, book.RespectGiven);
        Assert.Equal(0, book.Disagreements);
    }
}
