using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

/// <summary>Draw the group's ticket, refund, premises and printing papers from the filed payment and its issuing record.</summary>
public partial class MainScene
{
    private enum PaymentPaperForm { RailTicket, CreditNote, Tenancy, PrintOrder, Display }

    private sealed record PaymentPaperLine(string Label, string Value, string Name);

    private sealed record PaymentPaperSheet(PaymentPaperForm Form, Guid Transaction, string Band, string Number)
    {
        public string Subject { get; init; }
        public string Fixture { get; init; }
        public string Route { get; init; }
        public string Departure { get; init; }
        public int? Places { get; init; }
        public string Mark { get; init; }
        public IReadOnlyList<PaymentPaperLine> Lines { get; init; } = Array.Empty<PaymentPaperLine>();
        public Guid? OriginalTransaction { get; init; }
        public string OriginalNumber { get; init; }
        public string OriginalTerms { get; init; }
        public string Terms { get; init; }
        public decimal BookedFare { get; init; }
        public decimal Returned { get; init; }
        public decimal Kept => BookedFare - Returned;
    }

    private VBoxContainer _paymentForm;
    private Font _paperFigures;

    private void BuildPaymentPaperForm(VBoxContainer receipt)
    {
        _paymentForm = new VBoxContainer { Name = "cashbook-payment-paper", SizeFlagsHorizontal = SizeFlags.ExpandFill, Visible = false };
        _paymentForm.AddThemeConstantOverride("separation", 7);
        receipt.AddChild(_paymentForm);
    }

    private void ShowPaymentPaperForm(ReceiptPaper paper)
    {
        if (_paymentForm is null || !IsInstanceValid(_paymentForm)) return;
        ClearChildren(_paymentForm);
        var sheet = paper?.Form;
        _paymentForm.Visible = sheet is not null;
        _paymentForm.SetMeta("paper_form", sheet?.Form switch { PaymentPaperForm.RailTicket => "rail-ticket", PaymentPaperForm.CreditNote => "credit-note", PaymentPaperForm.Tenancy => "tenancy", PaymentPaperForm.PrintOrder => "print-order", PaymentPaperForm.Display => "stand-account", _ => string.Empty });
        _paymentForm.SetMeta("transaction_id", sheet?.Transaction.ToString("N") ?? string.Empty);
        _paymentForm.SetMeta("original_transaction_id", sheet?.OriginalTransaction?.ToString("N") ?? string.Empty);
        _paymentForm.SetMeta("booked_fare", sheet?.BookedFare.ToString("0.00", CultureInfo.InvariantCulture) ?? string.Empty);
        _paymentForm.SetMeta("returned", sheet?.Returned.ToString("0.00", CultureInfo.InvariantCulture) ?? string.Empty);
        _paymentForm.SetMeta("kept", sheet?.Kept.ToString("0.00", CultureInfo.InvariantCulture) ?? string.Empty);
        _paymentForm.SetMeta("places", sheet?.Places?.ToString(CultureInfo.InvariantCulture) ?? string.Empty);
        if (sheet is null) return;
        _receiptFacts.Visible = false;
        switch (sheet.Form)
        {
            case PaymentPaperForm.Display:
                Rule(_paymentForm, Ink, 2);
                PaperCaps(_paymentForm, $"{sheet.Band}   /   {sheet.Number}", 16, Burgundy);
                BoldLabel(_paymentForm, sheet.Subject, 20, Ink).Name = "payment-stand-subject";
                foreach (var line in sheet.Lines)
                    PaperFigureRow(_paymentForm, line.Label, line.Value, line.Name, line == sheet.Lines[^1]);
                Rule(_paymentForm, RuleInk, 1);
                BoldLabel(_paymentForm, sheet.Mark, 19, Burgundy).Name = "payment-stand-status";
                OverviewLabel(_paymentForm, sheet.Terms, 17, Ink);
                break;
            case PaymentPaperForm.CreditNote: DrawCreditNote(_paymentForm, sheet); break;
            case PaymentPaperForm.RailTicket: DrawRailTicket(_paymentForm, sheet); break;
            case PaymentPaperForm.Tenancy: DrawTenancyPaper(_paymentForm, sheet); break;
            case PaymentPaperForm.PrintOrder: DrawPrintingOrder(_paymentForm, sheet); break;
        }
    }

    private void DrawTenancyPaper(VBoxContainer parent, PaymentPaperSheet sheet)
    {
        PaperCaps(parent, sheet.Band, 14, Burgundy).Name = "payment-premises-band";
        EditorialLabel(parent, sheet.Subject, 24, Ink).Name = "payment-premises-location";
        Rule(parent, Burgundy, 2);
        foreach (var line in sheet.Lines) PaperFigureRow(parent, line.Label, line.Value, line.Name);
    }

    private void DrawPrintingOrder(VBoxContainer parent, PaymentPaperSheet sheet)
    {
        var order = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        order.AddThemeConstantOverride("separation", 14);
        parent.AddChild(order);
        var run = new VBoxContainer { CustomMinimumSize = new Vector2(102, 0) };
        order.AddChild(run);
        PaperCaps(run, _russian ? "Тираж" : "Print run", 15, Burgundy);
        EditorialLabel(run, sheet.Places?.ToString(UiCulture) ?? "", 42, Ink).Name = "payment-print-copies";
        PaperCaps(run, _russian ? "экз." : "copies", 14, MutedInk);
        var docket = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        order.AddChild(docket);
        PaperCaps(docket, sheet.Band, 14, Burgundy);
        EditorialLabel(docket, sheet.Subject, 24, Ink).Name = "payment-print-title";
        Rule(docket, Ink, 2);
        PaperLines(docket, sheet.Lines);
    }

    // ---- source reading ----

    /// <summary>The railway stub for a paid rail booking; null for every other plan or when its payment is not on file.</summary>
    private PaymentPaperSheet RailTicketSheet(OrganizationId owner, MatchdayPlan plan, Fixture fixture)
    {
        if (plan.OptionId is not (MatchdayPlanCatalog.AwayRail or RailPair.Id or MatchdayPlanCatalog.InternationalRail)) return null;
        if (_world.Transactions.FirstOrDefault(item => item.Id == plan.TransactionId) is not { } payment) return null;
        var (route, departure) = PaperJourney(owner, plan, fixture);
        var lines = new List<PaymentPaperLine>
        {
            new(PaperUi("receipt"), $"{MatchDate(payment.Date)} · {PaperMoney(Math.Abs(payment.Amount))}", "payment-paper-receipt"),
            new(PaperUi("funds"), PaperFunds(owner, payment.Id, incoming: false), "payment-paper-funds")
        };
        string mark = null;
        if (plan.Cancellation is { } cancellation)
        {
            mark = PaperUi("mark-cancelled");
            lines.Add(cancellation.RefundTransactionId is { } refundId && _world.Transactions.FirstOrDefault(item => item.Id == refundId) is { } refund
                ? new PaymentPaperLine(PaperUi("credit-line"),
                    $"{MatchDate(refund.Date)} · +{PaperMoney(refund.Amount)} · {PaperUi("number", PaperNumber(refund.Id))}", "payment-paper-credit")
                : new PaymentPaperLine(PaperUi("cancelled-line"), PaperUi("nothing-returned", MatchDate(cancellation.CancelledOn)), "payment-paper-credit"));
        }
        lines.Add(new(PaperUi("custody"), PaperCustody(owner), "payment-paper-custody"));
        return new PaymentPaperSheet(PaymentPaperForm.RailTicket, payment.Id, PaperUi("rail-band"), PaperNumber(payment.Id))
        {
            Route = route, Departure = departure, Places = plan.Capacity, Mark = mark, Lines = lines,
            BookedFare = plan.Cost, Returned = plan.Cancellation?.Refund ?? 0m
        };
    }

    /// <summary>
    /// The credit note for a refund the carrier paid back on cancelled away travel. The original booking is identified from its
    /// own ledger entry (number, date and amount paid), not from the refund. Null for any other transaction.
    /// </summary>
    private ReceiptPaper CreditNotePaper(OrganizationId owner, Guid transaction)
    {
        if (_world.MatchdayPlans.FirstOrDefault(item => item.OrganizationId == owner && item.Cancellation?.RefundTransactionId == transaction)
                is not { Cancellation: { } cancellation } plan
            || _world.Fixtures.FirstOrDefault(item => item.Id == plan.FixtureId) is not { } fixture
            || _world.Transactions.FirstOrDefault(item => item.Id == transaction) is not { } refund) return null;
        var booking = _world.Transactions.FirstOrDefault(item => item.Id == plan.TransactionId);
        var principal = booking is null ? plan.Cost : Math.Abs(booking.Amount);
        var bookedOn = booking?.Date ?? plan.ConfirmedOn;
        var (route, _) = PaperJourney(owner, plan, fixture);
        var notice = fixture.Date.DayNumber - cancellation.CancelledOn.DayNumber;
        var sheet = new PaymentPaperSheet(PaymentPaperForm.CreditNote, refund.Id, PaperUi("credit-band"), PaperNumber(refund.Id))
        {
            Fixture = FixtureLabel(fixture),
            Route = route is null ? null : $"{route} · {MatchDate(fixture.Date)}",
            OriginalTransaction = plan.TransactionId,
            OriginalNumber = PaperNumber(plan.TransactionId),
            OriginalTerms = PaperUi("booked-on", MatchDate(bookedOn), PaperMoney(principal), OptionLabel(plan.OptionId)),
            Terms = PaperUi("notice", MatchDate(cancellation.CancelledOn), PaperDays(notice), PaperDays(MatchdayPlanCancellation.RefundNoticeDays)),
            BookedFare = plan.Cost,
            Returned = refund.Amount,
            Lines = new PaymentPaperLine[]
            {
                new(PaperUi("credited"), PaperFunds(owner, refund.Id, incoming: true), "payment-paper-funds"),
                new(PaperUi("custody"), PaperCustody(owner), "payment-paper-custody")
            }
        };
        // Plain facts stand alone where only text is shown (the archive reader): trip, original booking, settlement.
        var facts = string.Join("\n",
            $"{FixtureLabel(fixture)} · {OptionLabel(plan.OptionId)}",
            $"{PaperUi("against", sheet.OriginalNumber)}: {MatchDate(bookedOn)} · {PaperMoney(principal)}",
            PaperUi("settled", PaperMoney(sheet.BookedFare), PaperMoney(sheet.Returned), PaperMoney(sheet.Kept), MatchDate(refund.Date)));
        return new ReceiptPaper("credit", PaperUi("credit-title"), facts) { Form = sheet };
    }

    /// <summary>Route and departure for away travel: the published journey where one exists, otherwise the two clubs' cities.</summary>
    private (string Route, string Departure) PaperJourney(OrganizationId owner, MatchdayPlan plan, Fixture fixture)
    {
        if (plan.Venue != MatchdayVenue.Away) return (null, null);
        var journey = _simulator.RegionalJourneyFor(owner, fixture.Id);
        var origin = journey?.Origin ?? (_world.Clubs.TryGetValue(fixture.AwayClubId, out var club) ? club.City : null);
        var destination = journey?.Destination ?? _world.VenueOf(fixture).City;
        if (string.IsNullOrWhiteSpace(origin) || string.IsNullOrWhiteSpace(destination)) return (null, null);
        var departure = PaperUi("departs", AtlasCityLabel(origin), MatchDate(fixture.Date));
        if (journey is not null) departure += " · " + PaperUi("journey", journey.Kilometres, TravelDuration(journey.Minutes));
        return ($"{AtlasCityLabel(origin)} → {AtlasCityLabel(destination)}", departure);
    }

    /// <summary>Where the money went or came from, in the cashbook's own words. Only funds this group holds are read.</summary>
    private string PaperFunds(OrganizationId owner, Guid transaction, bool incoming)
    {
        var movement = _world.RestrictedFunds.Where(fund => fund.HolderId == owner)
            .SelectMany(fund => fund.Movements).FirstOrDefault(item => item.TransactionId == transaction);
        if (incoming) return LedgerUi(movement is null ? "into-cash" : "into-fund");
        return LedgerUi(movement?.Kind switch
        {
            FundMovementKind.PurposeSpend => "from-fund",
            FundMovementKind.OffPurposeSpend => "from-fund-off-purpose",
            _ => "from-cash"
        });
    }

    private string PaperCustody(OrganizationId owner) => PaperUi("held", OrganizationName(owner));

    private string PaperMoney(decimal amount) => CampaignCurrency.Format(amount, UiCulture, _russian, receipt: true);

    private string PaperDays(int count) => _russian ? $"{count} {RussianDays(count)}" : PaperUi(count == 1 ? "day" : "days", count);

    private static string PaperNumber(Guid id) => id.ToString("N")[..8].ToUpperInvariant();

    // ---- drawing ----

    private Font PaperFigures => _paperFigures ??= new FontVariation
    {
        BaseFont = GD.Load<Font>("res://fonts/IBMPlexSans.ttf"),
        VariationEmbolden = .45f,
        OpentypeFeatures = new Godot.Collections.Dictionary { { TextServerManager.GetPrimaryInterface().NameToTag("tnum"), 1 } }
    };

    /// <summary>Counterfoil with the booked places and number, a perforation, then the stub with the route and receipts.</summary>
    private void DrawRailTicket(VBoxContainer form, PaymentPaperSheet sheet)
    {
        var stub = new HBoxContainer { Name = "payment-rail-ticket", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        stub.AddThemeConstantOverride("separation", 12);
        form.AddChild(stub);

        var counterfoil = new VBoxContainer { Name = "payment-rail-counterfoil", CustomMinimumSize = new Vector2(86, 0) };
        counterfoil.AddThemeConstantOverride("separation", 2);
        stub.AddChild(counterfoil);
        if (sheet.Places is { } places)
        {
            PaperCaps(counterfoil, PaperUi("places"), 13, MutedInk);
            var count = EditorialLabel(counterfoil, places.ToString(UiCulture), 44, Ink);
            count.Name = "payment-rail-places";
            count.AutowrapMode = TextServer.AutowrapMode.Off;
        }
        var number = PaperCaps(counterfoil, PaperUi("number", sheet.Number), 13, MutedInk);
        number.Name = "payment-paper-number";
        Perforation(stub);

        var main = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        main.AddThemeConstantOverride("separation", 4);
        stub.AddChild(main);
        PaperCaps(main, sheet.Band, 14, Burgundy).Name = "payment-paper-band";
        if (sheet.Route is not null) EditorialLabel(main, sheet.Route, 27, Ink).Name = "payment-paper-route";
        if (sheet.Departure is not null) OverviewLabel(main, sheet.Departure, 17, MutedInk).Name = "payment-paper-departure";
        Rule(main, RuleInk, 1);
        PaperFigureRow(main, PaperUi("fare"), PaperMoney(sheet.BookedFare), "payment-paper-fare", strong: true);
        PaperLines(main, sheet.Lines);
        if (sheet.Mark is not null) PaperStamp(main, sheet.Mark);
    }

    /// <summary>Banded form: number, the original booking on its own, the settlement column, the notice terms, then custody.</summary>
    private void DrawCreditNote(VBoxContainer form, PaymentPaperSheet sheet)
    {
        var band = new PanelContainer { Name = "payment-credit-band", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var ink = new StyleBoxFlat { BgColor = Burgundy, ContentMarginLeft = 12, ContentMarginRight = 12, ContentMarginTop = 6, ContentMarginBottom = 6 };
        TerracePresentation.UseStyle(band, "panel", ink);
        form.AddChild(band);
        var heading = new HBoxContainer();
        band.AddChild(heading);
        var title = PaperCaps(heading, sheet.Band, 15, Sheet);
        title.Name = "payment-paper-band";
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var number = PaperCaps(heading, PaperUi("number", sheet.Number), 15, Sheet);
        number.Name = "payment-paper-number";
        number.AutowrapMode = TextServer.AutowrapMode.Off;

        var reference = new PanelContainer { Name = "payment-credit-original", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var margin = new StyleBoxFlat { DrawCenter = false, BorderColor = Ink, ContentMarginLeft = 11, ContentMarginTop = 3, ContentMarginBottom = 3 };
        margin.BorderWidthLeft = 3;
        TerracePresentation.UseStyle(reference, "panel", margin);
        form.AddChild(reference);
        var original = new VBoxContainer();
        original.AddThemeConstantOverride("separation", 2);
        reference.AddChild(original);
        PaperCaps(original, PaperUi("against", sheet.OriginalNumber), 13, MutedInk).Name = "payment-credit-original-number";
        OverviewLabel(original, sheet.OriginalTerms, 17, Ink).Name = "payment-credit-original-terms";
        if (sheet.Fixture is not null) OverviewLabel(original, sheet.Fixture, 17, Ink).Name = "payment-credit-fixture";
        if (sheet.Route is not null) OverviewLabel(original, sheet.Route, 17, Ink).Name = "payment-paper-route";

        var settlement = new VBoxContainer { Name = "payment-credit-settlement" };
        settlement.AddThemeConstantOverride("separation", 3);
        form.AddChild(settlement);
        PaperFigureRow(settlement, PaperUi("fare"), PaperMoney(sheet.BookedFare), "payment-paper-fare");
        PaperFigureRow(settlement, PaperUi("returned"), "+" + PaperMoney(sheet.Returned), "payment-credit-returned", strong: true);
        Rule(settlement, Ink, 1);
        PaperFigureRow(settlement, PaperUi("kept"), PaperMoney(sheet.Kept), "payment-credit-kept");

        OverviewLabel(form, sheet.Terms, 16, MutedInk).Name = "payment-credit-terms";
        PaperLines(form, sheet.Lines);
    }

    private void PaperFigureRow(Container parent, string label, string amount, string name, bool strong = false)
    {
        var row = new HBoxContainer { Name = name, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        parent.AddChild(row);
        var caption = OverviewLabel(row, label, 17, strong ? Ink : MutedInk);
        caption.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var figure = OverviewLabel(row, amount, strong ? 22 : 18, strong ? Ink : MutedInk);
        figure.Name = "amount";
        figure.AutowrapMode = TextServer.AutowrapMode.Off;
        figure.HorizontalAlignment = HorizontalAlignment.Right;
        figure.SizeFlagsVertical = SizeFlags.ShrinkEnd;
        figure.AddThemeFontOverride("font", PaperFigures);
    }

    private void PaperLines(Container parent, IEnumerable<PaymentPaperLine> lines)
    {
        foreach (var line in lines)
        {
            var row = new VBoxContainer { Name = line.Name };
            row.AddThemeConstantOverride("separation", 0);
            parent.AddChild(row);
            PaperCaps(row, line.Label, 12, MutedInk);
            OverviewLabel(row, line.Value, 17, Ink).Name = "value";
        }
    }

    private Label PaperCaps(Container parent, string text, int size, Color colour)
    {
        var label = BoldLabel(parent, text.ToUpper(UiCulture), size, colour);
        return label;
    }

    private void PaperStamp(Container parent, string text)
    {
        var stamp = new PanelContainer { Name = "payment-paper-mark", SizeFlagsHorizontal = SizeFlags.ShrinkEnd };
        var frame = new StyleBoxFlat
        {
            BgColor = new Color(Burgundy, .07f), BorderColor = Burgundy,
            ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 3, ContentMarginBottom = 3
        };
        frame.SetBorderWidthAll(2);
        frame.SetCornerRadiusAll(3);
        TerracePresentation.UseStyle(stamp, "panel", frame);
        parent.AddChild(stamp);
        var label = PaperCaps(stamp, text, 15, Burgundy);
        label.AutowrapMode = TextServer.AutowrapMode.Off;
    }

    private static void Perforation(Container parent)
    {
        var line = new Control
        {
            Name = "payment-rail-perforation", CustomMinimumSize = new Vector2(8, 0),
            SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore
        };
        line.Draw += () =>
        {
            var x = line.Size.X / 2;
            line.DrawDashedLine(new Vector2(x, 2), new Vector2(x, Math.Max(2, line.Size.Y - 2)), MutedInk, 1.5f, 5f);
        };
        line.Resized += line.QueueRedraw;
        parent.AddChild(line);
    }

    private string PaperUi(string key, params object[] args) => LocalText(PaymentPaperText, key, args);

    private static readonly IReadOnlyDictionary<string, (string English, string Russian)> PaymentPaperText =
        new Dictionary<string, (string English, string Russian)>(StringComparer.Ordinal)
        {
            ["rail-band"] = ("Rail · group booking", "Железная дорога · групповая бронь"),
            ["credit-band"] = ("Credit note · refund", "Кредит-нота · возврат"),
            ["credit-title"] = ("Credit note", "Кредит-нота"),
            ["number"] = ("No. {0}", "№ {0}"),
            ["places"] = ("Places", "Мест"),
            ["departs"] = ("Departs {0} · {1}", "Отправление: {0}, {1}"),
            ["journey"] = ("{0} km · {1} each way", "{0} км · {1} в одну сторону"),
            ["fare"] = ("Booked fare", "Стоимость брони"),
            ["receipt"] = ("Receipt", "Квитанция"),
            ["funds"] = ("Funds", "Средства"),
            ["credit-line"] = ("Credit note", "Кредит-нота"),
            ["cancelled-line"] = ("Cancelled", "Отмена"),
            ["nothing-returned"] = ("{0} · nothing returned", "{0} · без возврата"),
            ["mark-cancelled"] = ("Booking cancelled", "Бронь снята"),
            ["custody"] = ("Custody", "Хранение"),
            ["held"] = ("Held by {0}", "У группы «{0}»"),
            ["against"] = ("Against booking No. {0}", "По брони № {0}"),
            ["booked-on"] = ("Booked {0} · paid {1} · {2}", "Оформлена {0} · оплачено {1} · {2}"),
            ["returned"] = ("Returned to the group", "Возвращено группе"),
            ["kept"] = ("Kept by the carrier", "Удержано перевозчиком"),
            ["notice"] = ("Cancelled {0}, {1} before the match. A refund needs notice of at least {2}.",
                "Отменено {0}, за {1} до матча. Возврат — при отмене не позднее чем за {2}."),
            ["settled"] = ("Booked fare {0} · returned {1} · kept {2} · credited {3}",
                "Стоимость брони {0} · возвращено {1} · удержано {2} · зачислено {3}"),
            ["credited"] = ("Credited", "Зачисление"),
            ["day"] = ("{0} day", "{0} день"),
            ["days"] = ("{0} days", "{0} дн."),
            ["money"] = ("{0} units", "{0} ед.")
        };
}
