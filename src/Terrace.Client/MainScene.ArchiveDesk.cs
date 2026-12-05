using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private sealed record ArchivePlace(OrganizationId Owner, int Year, string Query, EventId? Record);
    private sealed record ReceiptPaper(string Kind, string Title, string Facts);
    private sealed record ArchiveSource(OrganizationId Owner, EventId Record, Guid? MuseumObject, Guid? Payment);
    private ArchivePlace _archiveReturnPlace;
    private ArchiveSource _archiveSource;
    private Button _archiveSourceReturn;
    private Label _receiptTitle, _receiptFacts, _archiveReceiptTitle, _archiveReceiptFacts;
    private Button _archiveIndexReturn;
    private Control _cashMovementsBinding;
    private HBoxContainer _archiveDesk;

    private Control _archiveSourceCover;
    private VBoxContainer _archivePaymentLinks;

    private VBoxContainer BuildArchiveSourceTray(HBoxContainer desk, VBoxContainer reader)
    {
        var sources = DocumentSurface(reader, "archive_folder", new Color("dcd2b9"), .93f, 13, 10);
        var cover = _archiveSourceCover = sources.GetParent<Control>();
        var document = reader.GetParent<Control>();
        cover.Name = "archive-cross-references";
        BoldLabel(sources, _russian ? "СВЯЗАННЫЕ МАТЕРИАЛЫ" : "RELATED PAPERS", 16, Burgundy);
        _archivePaymentLinks = new VBoxContainer { Name = "archive-payment-links" };
        sources.AddChild(_archivePaymentLinks);
        void Arrange()
        {
            if (!IsInstanceValid(desk) || !desk.IsInsideTree() || !IsInstanceValid(cover)) return;
            var wide = GetWindow().Size.X >= 1550 * GetWindow().ContentScaleFactor;
            var parent = wide ? (Container)desk : reader;
            if (cover.GetParent() != parent) cover.Reparent(parent, false);
            document.SizeFlagsStretchRatio = wide ? 2.05f : 1.6f;
        }
        desk.Resized += Arrange;
        Callable.From(Arrange).CallDeferred();
        return sources;
    }

    private void ListArchivePaymentSources(VisibleHistoryEntry entry)
    {
        ClearChildren(_archivePaymentLinks);
        if (entry is null) { _archiveSourceCover.Hide(); return; }
        var owner = GetSelectedOrganization().Id;
        IEnumerable<Guid> payments = entry.Type switch
        {
            HeadquartersCatalog.RoomRentedHistoryType or HeadquartersCatalog.RentPaidHistoryType
                or HeadquartersCatalog.ReturnedHistoryType or HeadquartersCatalog.FitOutStartedHistoryType
                => _world.HeadquartersCharges.Where(move => move.OrganizationId == owner && move.HistoryId == entry.Id).Select(move => move.TransactionId),
            FanzineCatalog.HistoryType when ArchivedFanzine(entry) is { } issue => new[] { issue.TransactionId },
            "MatchdayPlanConfirmed" when _world.MatchdayPlans.FirstOrDefault(move => move.OrganizationId == owner && move.ConfirmationHistoryId == entry.Id) is { } booking
                => new[] { booking.TransactionId },
            _ => Array.Empty<Guid>()
        };
        foreach (var id in payments.Distinct())
        {
            var row = _ledgerEntries.FindIndex(item => item.Id == id);
            if (row < 0 || PaymentPaper(owner, id) is not { } paper) continue;
            var transaction = _ledgerEntries[row];
            var link = RoomLink(_archivePaymentLinks, $"{paper.Title}  ·  {Money(Math.Abs(transaction.Amount))}", () => FocusPayment(id));
            link.Name = $"archive-payment-{id:N}";
            link.SetMeta("transaction_id", id.ToString("N"));
        }
        _archiveSourceCover.Visible = _archivePaymentLinks.GetChildCount() != 0 || _archiveMatchday.Visible
            || _archiveFanzine.Visible || _archiveNews.Visible || _archiveIndexReturn.Visible || _archiveSourceReturn.Visible;
    }

    private void FocusPayment(Guid id)
    {
        var row = _ledgerEntries.FindIndex(item => item.Id == id);
        if (row < 0) return;
        _transactionList.Select(row);
        _transactionList.EnsureCurrentIsVisible();
        ShowLedgerEntry(row);
        _transactionList.GrabFocus();
        _campaignScroll.EnsureControlVisible(_transactionList);
    }

    private void FocusArchiveIndex()
    {
        var target = _archiveMatches.Count > 0 ? (Control)_historyList : _archiveSearch;
        target.GrabFocus();
        _campaignScroll.ScrollVertical += Mathf.RoundToInt(_archiveDesk.GlobalPosition.Y - _campaignScroll.GlobalPosition.Y);
    }

    private void RestoreArchivePlace()
    {
        if (_archiveReturnPlace is not { } place || place.Owner != GetSelectedOrganization().Id) return;
        _archiveReturnPlace = null;
        _archivePreferredYear = place.Year;
        _archiveYear.Select(Math.Max(0, _archiveYear.GetItemIndex(place.Year)));
        _archiveEntryId = place.Record;
        _archiveSearch.Text = place.Query;
        ApplyArchiveFilter();
        FocusArchiveIndex();
    }

    private void ReturnToArchiveSource()
    {
        if (_archiveSource is not { } source || source.Owner != GetSelectedOrganization().Id) return;
        if (source.MuseumObject is { } item && MuseumEntries(source.Owner).Any(entry => entry.Id == item))
        {
            _museumSelection = item;
            ShowWorkspace(Workspace.Museum);
            FocusIntakeTarget(_museumTitle);
        }
        else if (source.Payment is { } transaction) FocusPayment(transaction);
    }

    private string FiledPlace(string text)
    {
        const string rented = "a rented supporters' room in ";
        return _russian && text.StartsWith(rented, StringComparison.OrdinalIgnoreCase)
            ? $"Арендованная комната · {AtlasCityLabel(text[rented.Length..])}" : MeetingPlaceText(text);
    }

    private ReceiptPaper PaymentPaper(OrganizationId owner, Guid transaction)
    {
        if (_world.MatchdayPlans.FirstOrDefault(plan => plan.OrganizationId == owner && plan.TransactionId == transaction) is { } plan
            && _world.Fixtures.FirstOrDefault(item => item.Id == plan.FixtureId) is { } fixture)
            return new ReceiptPaper("ticket", _russian ? "Билет на матч" : "Match ticket",
                $"{FixtureLabel(fixture)}\n{MatchDate(fixture.Date)} · {OptionLabel(plan.OptionId)}");
        if (_world.HeadquartersCharges.FirstOrDefault(charge => charge.OrganizationId == owner && charge.TransactionId == transaction) is { } charge)
        {
            var title = charge.Kind switch
            {
                HeadquartersChargeKind.Deposit => _russian ? "Залог за помещение" : "Room deposit",
                HeadquartersChargeKind.DepositRefund => _russian ? "Возврат залога" : "Deposit returned",
                HeadquartersChargeKind.FitOut => _russian ? "Акт работ" : "Fit-out receipt",
                _ => _russian ? "Квитанция об аренде" : "Rent receipt"
            };
            var tenancy = _world.HeadquartersDecisions.FirstOrDefault(item => item.Id == charge.TenancyId && item.OrganizationId == owner);
            var period = charge.Kind == HeadquartersChargeKind.WeeklyRent
                ? $"{MatchDate(charge.DueOn)} — {MatchDate(charge.DueOn.AddDays(HeadquartersCatalog.RentPeriodDays - 1))}"
                : MatchDate(charge.PaidOn);
            var where = string.IsNullOrWhiteSpace(tenancy?.Place) ? OrganizationName(owner) : FiledPlace(tenancy.Place);
            return new ReceiptPaper("premises", title, $"{where}\n{period}");
        }
        if (_world.FanzineIssues.FirstOrDefault(issue => issue.OrganizationId == owner && issue.TransactionId == transaction) is { } edition)
            return new ReceiptPaper("print", _russian ? "Заказ в типографию" : "Printer’s invoice",
                $"{edition.Title}\n{(edition.EditorId is { } author ? CharacterName(author) : OrganizationName(owner))} · {edition.Copies} {(_russian ? "экз." : "copies")}");
        return null;
    }

    private static void SetReceiptStock(Control surface, string kind)
    {
        if (surface.HasMeta("paper_stock") && surface.GetMeta("paper_stock").AsString() == kind) return;
        var key = kind switch { "ticket" => "ticket", "print" => "document", _ => "receipt" };
        var warm = kind == "ticket" ? new Color("dfd0ad") : kind == "print" ? new Color("eee5d3") : Sheet;
        StyleBox stock = TerraceKitArt.Skin(key, 12);
        stock ??= PaperStyle(warm, RuleInk, 20, 15);
        stock.ContentMarginLeft = stock.ContentMarginRight = 20;
        stock.ContentMarginTop = stock.ContentMarginBottom = 15;
        TerracePresentation.UseStyle(surface, "panel", stock);
        surface.SetMeta("paper_stock", kind);
    }

    private void ShowArchivePaper(VisibleHistoryEntry entry)
    {
        var owner = GetSelectedOrganization().Id;
        if (_archiveReturnPlace?.Owner != owner) _archiveReturnPlace = null;
        _archiveIndexReturn.Visible = _archiveReturnPlace is not null;
        _archiveSourceReturn.Visible = _archiveSource is { } source && source.Owner == owner && source.Record == entry?.Id;
        if (_archiveSourceReturn.Visible)
            _archiveSourceReturn.Text = _archiveSource.MuseumObject is not null ? (_russian ? "Вернуться к экспонату" : "Return to the object")
                : (_russian ? "Вернуться к проводке" : "Return to the payment");
        if (entry is null) return;
        var paper = entry.Type switch
        {
            "MatchdayPlanConfirmed" when _world.MatchdayPlans.FirstOrDefault(p => p.OrganizationId == owner && p.ConfirmationHistoryId == entry.Id) is { } plan
                => PaymentPaper(owner, plan.TransactionId),
            FanzineCatalog.HistoryType when ArchivedFanzine(entry) is { } issue => PaymentPaper(owner, issue.TransactionId),
            HeadquartersCatalog.RentPaidHistoryType when _world.HeadquartersCharges.FirstOrDefault(c => c.OrganizationId == owner && c.HistoryId == entry.Id) is { } rent
                => PaymentPaper(owner, rent.TransactionId),
            HeadquartersCatalog.RoomRentedHistoryType when _world.HeadquartersDecisions.FirstOrDefault(d => d.OrganizationId == owner && d.HistoryId == entry.Id) is { } lease
                => new ReceiptPaper("lease", ArchiveKind(entry.Type),
                    (string.IsNullOrWhiteSpace(lease.Place) ? OrganizationName(owner) : FiledPlace(lease.Place)) + "\n"
                    + (_russian ? $"Залог {Money(lease.Deposit)} · неделя {Money(lease.WeeklyRent)}" : $"Deposit {Money(lease.Deposit)} · weekly rent {Money(lease.WeeklyRent)}")),
            _ => null
        };
        _archiveFile.SetMeta("paper_kind", paper?.Kind ?? "record");
        _archiveReceiptTitle.Text = paper?.Title ?? ArchiveKind(entry.Type);
        _archiveReceiptFacts.Text = paper?.Facts ?? string.Empty;
        _archiveReceiptFacts.Visible = paper is not null;
        _archiveKind.Text = OrganizationName(owner);
    }
}
