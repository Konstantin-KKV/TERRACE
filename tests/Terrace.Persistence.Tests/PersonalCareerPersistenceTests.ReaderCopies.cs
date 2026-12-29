using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static readonly OrganizationId CopyGroup = new(Guid.Parse("20000000-0000-0000-0000-000000000002"));
    private static readonly CharacterId CopyEditor = new(Guid.Parse("30000000-0000-0000-0000-000000000004"));

    private static WorldState ReaderCopyStart(bool reserve = false)
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        world.SelectOrganization(CopyGroup);
        var game = CampaignSimulator.ForLivePilot(world);
        game.BeginPersonalCareer(CopyEditor);
        var issue = game.EditPersonalIssue(CopyGroup, "Platform 7", "Rain on the last train.", 20);
        var fixture = world.CirculationOf(issue)!.Fixture;
        // A human council can leave the visit unbooked. A pilot NPC
        // normally pays for this match and hands Pavel his copy at the gate.
        game.SetPersonalMode(false);
        if (reserve) game.ConfirmMatchdayPlan(CopyGroup, fixture.Id, MatchdayPlanCatalog.HomeBanner);
        game.AdvanceTo(fixture.Date.AddDays(-1));
        game.SetPersonalMode(true);
        Assert.Empty(game.ReaderCopyOffers(CopyGroup));
        game.SetPersonalMode(false);
        game.AdvanceTo(fixture.Date);
        game.SetPersonalMode(true);
        Assert.Empty(game.ReaderCopyOffers(CopyGroup));
        game.AdvanceTo(fixture.Date.AddDays(1));
        return ReopenMotion(world);
    }

    [Fact]
    public void ReaderCopy_is_one_private_meeting_from_signed_stock_with_no_second_payment_or_match_credit()
    {
        var world = ReaderCopyStart();
        var game = CampaignSimulator.ForLivePilot(world);
        var offer = Assert.Single(game.ReaderCopyOffers(CopyGroup));
        var issue = Assert.Single(world.FanzineIssues);
        Assert.Empty(world.CirculationOf(issue)!.Readers);
        Assert.Equal(issue.Copies, offer.Remaining);
        Assert.Equal(CareerAim.Collecting, offer.Copy.Interest);
        SavePriorities(world, "copy");
        var hours = game.PersonalFreeHours(world.CurrentDate);
        var money = world.PersonalBalance(CopyEditor);
        var balance = world.Organizations[CopyGroup].Cash;
        var ledger = world.Transactions.Count;
        var stamps = world.PassportStamps.Count;
        var before = world.History.Count;
        Assert.Throws<InvalidOperationException>(() => game.DiscussReaderCopy(offer with { Remaining = 2 }));
        Assert.Equal(before, world.History.Count);
        var visit = game.DiscussReaderCopy(offer);
        Assert.Equal(before + 1, world.History.Count);
        Assert.Throws<InvalidOperationException>(() => game.DiscussReaderCopy(offer));
        world = ReopenMotion(world);
        game = CampaignSimulator.ForLivePilot(world);
        Assert.Equal(visit, Assert.Single(world.Career!.Commitments, c => c.Copy != null));
        Assert.Equal(hours - 2, game.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(money, world.PersonalBalance(CopyEditor));
        Assert.Equal(balance, world.Organizations[CopyGroup].Cash);
        Assert.Equal(ledger, world.Transactions.Count);
        Assert.Equal(stamps, world.PassportStamps.Count);
        Assert.Equal(issue, Assert.Single(world.FanzineIssues));
        Assert.Empty(world.CirculationOf(issue)!.Readers);
        Assert.Contains(game.PersonalHistory(CopyEditor), e => e.Id == visit.RecordId && e.RestrictedTo is {Count:0});
        Assert.Empty(game.PersonalHistory(offer.Reader));
        Assert.Contains(world.Relationships, r => r.From == CopyEditor && r.To == offer.Reader && r.IsKnown);
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.Empty(game.ReaderCopyOffers(CopyGroup));
        game.EditPersonalIssue(CopyGroup, "South end", "Notes from the carriage.", 20);
        game.AdvanceTo(world.CurrentDate.AddDays(32));
        Assert.Empty(game.ReaderCopyOffers(CopyGroup));
        ReopenMotion(world);
    }

    [Fact]
    public void ReaderCopy_cannot_go_to_a_match_reader_or_draw_from_future_or_expired_stock()
    {
        var world = ReaderCopyStart(true);
        var issue = Assert.Single(world.FanzineIssues);
        var handout = world.CirculationOf(issue)!;
        var reader = Assert.Single(handout.Readers);
        Assert.Empty(CampaignSimulator.ForLivePilot(world).ReaderCopyOffers(CopyGroup));
        Assert.Null(ReaderCopy.Stock(world, issue, world.CurrentDate, reader));
        var other = world.Characters.Keys.First(id => id != reader && id != CopyEditor);
        var last = handout.Fixture.Date.AddDays(ReaderCopy.Interval);
        Assert.Equal(19, ReaderCopy.Stock(world, issue, last, other)!.Value.Remaining);
        Assert.Null(ReaderCopy.Stock(world, issue, last.AddDays(1), other));
        Assert.Null(ReaderCopy.Stock(world, issue with { Copies = 1 }, last, other));
        var desk = issue with { Handout = null };
        Assert.Null(ReaderCopy.Stock(world, desk, issue.PublishedOn, reader));
        Assert.Equal(20, ReaderCopy.Stock(world, desk, issue.PublishedOn.AddDays(1), reader)!.Value.Remaining);
    }

    [Fact]
    public void ReaderCopy_rechecks_day_role_contact_and_available_hours()
    {
        var world = ReaderCopyStart();
        var game = CampaignSimulator.ForLivePilot(world);
        var seen = Assert.Single(game.ReaderCopyOffers(CopyGroup));
        game.SetPersonalMode(false);
        Assert.Throws<InvalidOperationException>(() => game.DiscussReaderCopy(seen));
        game.SetPersonalMode(true);
        game.SetRelationship(new(seen.Reader, CopyEditor, -40, 0, true));
        Assert.Empty(game.ReaderCopyOffers(CopyGroup));
        Assert.Throws<InvalidOperationException>(() => game.DiscussReaderCopy(seen));
        game.SetRelationship(new(seen.Reader, CopyEditor, 20, 0, true));
        game.DoCareerChoice(CareerCommitmentKind.MeetSupporter, CopyGroup, seen.Reader);
        Assert.Empty(game.ReaderCopyOffers(CopyGroup));
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.Throws<InvalidOperationException>(() => game.DiscussReaderCopy(seen));
        Assert.DoesNotContain(world.Career!.Commitments, c => c.Copy != null);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void ReaderCopy_another_conversation_requires_a_new_match_and_text(bool attend, bool fresh)
    {
        var world = ReaderCopyStart();
        var game = CampaignSimulator.ForLivePilot(world);
        var first = game.DiscussReaderCopy(Assert.Single(game.ReaderCopyOffers(CopyGroup)));
        var home = game.UpcomingPersonalFixtures().Single(f => f.Date == new DateOnly(2026, 9, 4));
        if (attend) game.BookPersonalTrip(home.Id, PersonalTravel.HomeTicket);
        // Keep the crew at home in the absence arm. An unpaid passenger
        // could otherwise still attend on the NPC council's group plan.
        else game.SetPersonalMode(false);
        game.AdvanceTo(new DateOnly(2026, 9, 19));
        if (!attend) game.SetPersonalMode(true);
        Assert.Equal(attend, world.PassportStamps.Any(s => s.FixtureId == home.Id && s.CharacterId == CopyEditor));
        var issue = game.EditPersonalIssue(CopyGroup, "Platform 9", fresh ? "Another season at the North Bank." :
            "  RAIN  on the last train.  ", 20);
        Assert.Null(issue.Handout);
        game.AdvanceTo(first.On.AddDays(ReaderCopy.Interval - 1));
        Assert.Empty(game.ReaderCopyOffers(CopyGroup));
        game.AdvanceTo(first.On.AddDays(ReaderCopy.Interval));
        world = ReopenMotion(world);
        game = CampaignSimulator.ForLivePilot(world);
        if (!attend || !fresh)
        {
            Assert.Empty(game.ReaderCopyOffers(CopyGroup));
            return;
        }
        var offer = Assert.Single(game.ReaderCopyOffers(CopyGroup));
        var stamp = world.PassportStamps.Single(s => s.FixtureId == home.Id && s.CharacterId == CopyEditor);
        Assert.Equal(stamp.HistoryId, offer.Copy.Visit);
        Assert.Equal(issue.Id, offer.Copy.Issue);
        SavePriorities(world, "return-copy");
        game.DiscussReaderCopy(offer);
        var saved = ReopenMotion(world);
        Assert.Equal(2, saved.Career!.Commitments.Count(c => c.Copy != null));
        Assert.Throws<InvalidDataException>(() => ReopenMotion(saved, j =>
            j["PersonalCareer"]!["Commitments"]!.AsArray().Last()!["Copy"]!.AsObject().Remove("Visit"), 306));
    }

    [Theory]
    [InlineData("version")]
    [InlineData("remove")]
    [InlineData("duty")]
    [InlineData("edition")]
    [InlineData("topic")]
    [InlineData("receipt")]
    [InlineData("public")]
    public void ReaderCopy_rejects_broken_or_relabelled_evidence(string edit)
    {
        var world = ReaderCopyStart();
        var game = CampaignSimulator.ForLivePilot(world);
        var visit = game.DiscussReaderCopy(Assert.Single(game.ReaderCopyOffers(CopyGroup)));
        Assert.Throws<InvalidDataException>(() => ReopenMotion(world, j =>
        {
            var c = j["PersonalCareer"]!["Commitments"]!.AsArray().Single(v => v!["Copy"] != null)!;
            var h = j["History"]!.AsArray().Single(v => v!["Description"]!.ToString().StartsWith(ReaderCopy.Prefix, StringComparison.Ordinal))!;
            switch (edit)
            {
                case "version": j["FormatVersion"] = 305; break;
                case "remove": c.AsObject().Remove("Copy"); break;
                case "duty": c["Copy"]!["Duty"]!["Value"] = visit.RecordId.Value; break;
                case "edition": c["Copy"]!["Issue"]!["Value"] = visit.RecordId.Value; break;
                case "topic": c["Copy"]!["Interest"] = (int)CareerAim.Press; break;
                case "receipt": h["Description"] = ReaderCopy.Prefix + "Press"; break;
                case "public": h.AsObject().Remove("RestrictedTo"); break;
            }
        }, 306));
    }
}
