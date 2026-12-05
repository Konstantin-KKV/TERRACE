using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

/// <summary>
/// The paid matchday booking as a source document. Under the booking's own payment line on the ticket stub it prints where the
/// money came from and which dated record states the purchase, and offers that exact record in the archive. Everything is read
/// from the campaign at the moment the ticket is drawn: the plan's own ledger entry, the group's own restricted funds, and the
/// confirmation record filed with the plan. Nothing is printed for a fixture without a booking, for another group's plan, or
/// when the group may not read the record. A cancelled booking keeps its confirmation record, so the link stays beside the
/// separate cancellation record.
/// </summary>
public partial class MainScene
{
    private void BuildTicketArchiveLink(VBoxContainer stub, Organization organization, Fixture fixture, MatchdayPlan plan)
    {
        if (plan is null || plan.OrganizationId != organization.Id || plan.FixtureId != fixture.Id) return;
        var record = plan.ConfirmationHistoryId;
        // The same test the cashbook receipt applies before it offers a filed record.
        var wording = _simulator.HistoryTextFor(record, organization.Id);
        var filed = wording is null ? null : _world.History.FirstOrDefault(item => item.Id == record);
        if (filed is null) return;

        var facts = new List<string>();
        if (plan.Venue == MatchdayVenue.Away && _simulator.RegionalJourneyFor(organization.Id, fixture.Id) is { } journey)
            facts.Add($"{AtlasCityLabel(journey.Origin)} → {AtlasCityLabel(journey.Destination)}");
        if (TicketPaymentSource(organization, plan) is { } paidFrom) facts.Add(paidFrom);
        facts.Add(TicketArchiveUi("filed", MatchDate(filed.Date), ArchiveKind(filed.Type)));

        Rule(stub, MutedInk, 1);
        var source = new VBoxContainer { Name = "matchday-ticket-archive" };
        source.AddThemeConstantOverride("separation", 4);
        stub.AddChild(source);
        OverviewLabel(source, string.Join(" · ", facts), 17, MutedInk).Name = "matchday-ticket-provenance";
        var open = RoomLink(source, TicketArchiveUi("open"), () => OpenArchiveRecord(record));
        open.Name = "matchday-booking-record";
        // The record's own text as the archive prints it, so the link says what it opens before it is pressed.
        open.TooltipText = ArchiveText(new VisibleHistoryEntry(filed.Id, filed.Date, filed.Type, wording));
        // Same format as the archive reader's own "history_id", so the opened record can be compared with this link.
        open.SetMeta("history_id", record.Value.ToString("N"));
    }

    /// <summary>
    /// Where the booking's payment came from, in the cashbook receipt's own words; null when the ledger entry is not on file.
    /// Only funds this group holds are read.
    /// </summary>
    private string TicketPaymentSource(Organization organization, MatchdayPlan plan)
    {
        if (!_world.Transactions.Any(item => item.Id == plan.TransactionId)) return null;
        var movement = _world.RestrictedFunds.Where(fund => fund.HolderId == organization.Id)
            .SelectMany(fund => fund.Movements).FirstOrDefault(item => item.TransactionId == plan.TransactionId);
        return LedgerUi(movement?.Kind switch
        {
            FundMovementKind.PurposeSpend => "from-fund",
            FundMovementKind.OffPurposeSpend => "from-fund-off-purpose",
            _ => "from-cash"
        });
    }

    private string TicketArchiveUi(string key, params object[] args) => LocalText(TicketArchiveText, key, args);

    private static readonly IReadOnlyDictionary<string, (string English, string Russian)> TicketArchiveText =
        new Dictionary<string, (string English, string Russian)>(StringComparer.Ordinal)
        {
            ["open"] = ("Open booking record", "Открыть запись о брони"),
            ["filed"] = ("Record of {0}: {1}", "Запись от {0}: {1}")
        };
}
