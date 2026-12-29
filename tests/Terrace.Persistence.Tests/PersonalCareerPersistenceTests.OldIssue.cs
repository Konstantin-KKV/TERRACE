using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(PressDesk.FinalScore)]
    [InlineData(PressDesk.InTheEnd)]
    public void OldIssue_same_day_update_stays_in_the_public_thread_after_the_paper_closes(PressDesk desk)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.StartWire();
        sim.OpenNewsrooms();
        sim.BeginPersonalCareer(Nikita);
        var fixture = sim.UpcomingPersonalFixtures().First(f=>f.Date==new DateOnly(2026,7,24));
        sim.AdvanceTo(fixture.Date.AddDays(-4));
        var booking = sim.PersonalTripOffers(fixture.Id).First(o=>o.UnavailableReason==null);
        sim.BookPersonalTrip(fixture.Id,booking.Travel);
        sim.AdvanceTo(fixture.Date.AddDays(1));
        sim.DraftDispatch(fixture.Id,desk,"A flag behind the exit");
        sim.PublishDispatch(fixture.Id);
        var posted = sim.ShareDispatch(fixture.Id);
        sim.AdvanceTo(new DateOnly(2026,8,1));
        var sheet = Assert.Single(world.Wire!.Issues,x=>x.Credits?.Letter?.Post==posted.Post!.Id);
        var home = world.SelectedOrganizationId!.Value;
        Assert.Null(sim.ReportBehindIssue(home,sheet)!.Correction);
        var correction = sim.ClarifyDispatch(fixture.Id,"It was a scarf.").Correction;
        Assert.NotNull(correction);
        Assert.Equal(sheet.Published,correction.Day);
        Assert.Equal(correction,sim.ReportBehindIssue(home,sheet)!.Correction);
        Assert.Null(sheet.Credits!.Letter!.Clarification);
        var read = ReopenMotion(world);
        Assert.Equal(sheet,Assert.Single(read.Wire!.Issues,x=>x.Scope==sheet.Scope));
        Assert.Equal(correction,CampaignSimulator.ForLivePilot(read).ReportBehindIssue(home,sheet)!.Correction);
        Assert.Single(read.Transactions,x=>x.Category=="Personal: Match report");
    }

    [Fact]
    public void OldIssue_keeps_its_public_letters_beyond_the_board_and_out_of_drafts()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.StartWire();
        sim.OpenNewsrooms();
        sim.BeginPersonalCareer(Nikita);
        var opener = sim.UpcomingPersonalFixtures().First();
        sim.SetPersonalMode(false);
        sim.ConfirmMatchdayPlan(world.SelectedOrganizationId!.Value,opener.Id,MatchdayPlanCatalog.HomeBanner);
        sim.SetPersonalMode(true);
        sim.ChangePersonalEmployment(PersonalEmployment.FullTime);
        sim.SetSignature("Rail Sparrow",true);
        var end = world.CurrentDate.AddYears(2);
        var count = 0;
        while (world.CurrentDate < end && count < 7)
        {
            if (world.Career!.Health < 78 && sim.PersonalActivityUnavailableReason(PersonalActionKind.Rest) == null)
                sim.DoPersonalActivity(PersonalActionKind.Rest);
            var next = sim.UpcomingPersonalFixtures().FirstOrDefault(f => f.Date < end);
            if (next == null || next.Date.DayNumber - world.CurrentDate.DayNumber > 7)
            {
                sim.AdvanceTo(world.CurrentDate.AddDays(7));
                continue;
            }
            var offer = sim.PersonalTripOffers(next.Id).FirstOrDefault(o => o.UnavailableReason == null);
            if (offer != null) sim.BookPersonalTrip(next.Id,offer.Travel);
            sim.AdvanceTo(next.Date.AddDays(1));
            // Give the opening dispatch its own issue before offering the desk a second report.
            if (count == 1 && world.CurrentDate < new DateOnly(2026,8,1)) continue;
            if (sim.PreviewDispatch(next.Id,PressDesk.InTheEnd).Block != null
                || sim.PersonalFreeHours(world.CurrentDate) < 4) continue;
            count++;
            sim.DraftDispatch(next.Id,PressDesk.InTheEnd,count == 7 ? "Unsent pencil copy" :
                count == 1 ? "One song from the back row" : $"Column {count}");
            if (count == 7) break;
            sim.PublishDispatch(next.Id);
            if (count == 6) continue;
            sim.ShareDispatch(next.Id);
            if (count == 1) sim.ClarifyDispatch(next.Id,"It started on the stairs.");
        }
        Assert.Equal(7,count);
        sim.SetPersonalMode(false);
        var home = world.SelectedOrganizationId!.Value;
        var original = Assert.Single(sim.SignedReports(true,4));
        Assert.NotNull(original.Post!.Reply);
        Assert.DoesNotContain(original,sim.SignedReports(true,limit:3));
        var sheet = Assert.Single(world.Wire!.Issues,x=>x.Credits?.Letter?.Post==original.Post.Id);
        Assert.Equal(original,sim.ReportBehindIssue(home,sheet));
        Assert.Null(sim.ReportBehindIssue(default,sheet));
        Assert.Null(sim.ReportBehindIssue(home,sheet with { Number = 300 }));
        Assert.All(world.Wire.Issues.Where(x=>x.Credits?.Letter==null),x=>Assert.Null(sim.ReportBehindIssue(home,x)));
        var read = ReopenMotion(world);
        MotionSlot(read,"letters");
        var again = CampaignSimulator.ForLivePilot(read);
        Assert.Equal(original,again.ReportBehindIssue(home,sheet));
        var reports = read.Career!.Press!.Reports;
        int index = reports.FindIndex(x=>x.Post?.Id==original.Post.Id);
        var signed = reports[index];
        foreach (var invalid in new[] {
            signed with { Post=null }, signed with { Published=null }, signed with { Reporter=Mikhail },
            signed with { Circle=new(signed.DraftId,signed.Filed,home,signed.Stamp) },
            signed with { Copy="Unsent pencil copy" }, signed with { Correction=null },
            signed with { Result=reports[1].Result }, signed with { Post=reports[1].Post } })
        {
            reports[index]=invalid;
            Assert.Null(again.ReportBehindIssue(home,sheet));
        }
    }
}
