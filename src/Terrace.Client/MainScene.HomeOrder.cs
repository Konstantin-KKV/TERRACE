using Godot;
using Terrace.Core;
using Terrace.Simulation;

/// <summary>
/// A compact paper slip beside the home-display choice: what the selected terms would debit, what ordinary cash is left, the next
/// contractual rent and the head count today against the minimum. Read-only: it only reads simulator previews, and its single link
/// returns to the fixture without ordering anything. Attendance and the result are filed on matchday, never here.
/// </summary>
public partial class MainScene
{
    private string ProductionBalance(decimal after) => after >= 0
        ? BiographyText("left ", "останется ") + Money(after)
        : BiographyText("short ", "не хватит ") + Money(-after);

    private PanelContainer _homeOrderSheet;
    private Label _homeOrderHeading;
    private Label _homeOrderPrice;
    private Label _homeOrderBalance;
    private Label _homeOrderOffer;
    private Label _homeOrderRent;
    private Label _homeOrderRentTitle;
    private Label _homeOrderQuality;
    private VSeparator _homeOrderDivider;
    private Label _homeOrderRoster;
    private Button _homeOrderDefer;
    private Label _printTerms;
    private Button _comparePrint;
    private HFlowContainer _homeOrderActions;
    private FixtureId? _homeOrderFixtureId;

    private void BuildHomeOrder(VBoxContainer parent)
    {
        // Plain paper and ink only: no kit photograph or texture behind the figures.
        _homeOrderSheet = new PanelContainer
        {
            Name = "home-order-sheet",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            FocusMode = FocusModeEnum.All,
            Visible = false
        };
        var paper = PaperStyle(Sheet, RuleInk, 18, 12);
        paper.BorderWidthTop = 3;
        paper.BorderColor = Ink;
        _homeOrderSheet.AddThemeStyleboxOverride("panel", paper);
        parent.AddChild(_homeOrderSheet);

        var body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 5);
        _homeOrderSheet.AddChild(body);

        _homeOrderHeading = BoldLabel(body, string.Empty, 17, Burgundy);
        Rule(body, RuleInk, 1);
        var ledger = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        ledger.AddThemeConstantOverride("separation", 20);
        body.AddChild(ledger);
        var order = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.15f };
        ledger.AddChild(order);
        _homeOrderPrice = EditorialLabel(order, string.Empty, 24, Ink);
        _homeOrderPrice.Name = "home-order-price";
        _homeOrderBalance = HomeOrderLine(order, "home-order-balance", 19, Ink);
        _homeOrderOffer = HomeOrderLine(order, "home-order-offer", 17, Burgundy);
        ledger.AddChild(_homeOrderDivider = new VSeparator());
        var rent = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        ledger.AddChild(rent);
        _homeOrderQuality = HomeOrderLine(rent, "home-order-quality", 20, Ink);
        _homeOrderQuality.TooltipText = GradeExplanation();
        _homeOrderRentTitle = BoldLabel(rent, BiographyText("NEXT RENT", "БЛИЖАЙШАЯ АРЕНДА"), 15, Burgundy);
        _homeOrderRent = HomeOrderLine(rent, "home-order-rent", 18, Ink);
        Rule(body, RuleInk, 1);
        _homeOrderRoster = HomeOrderLine(body, "home-order-roster", 18, Ink);
        var terms = Columns(body, 10);
        _printTerms = HomeOrderLine(terms, "order-print-terms", 18, Burgundy);
        _printTerms.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _comparePrint = RoomLink(terms, BiographyText("Compare in Workshop", "Сравнить в мастерской"), ComparePrint);
        _comparePrint.Name = "order-compare";
        _comparePrint.TooltipText = BiographyText("Return to the matching draft. No payment or reservation.",
            "Вернуться к этому эскизу без оплаты и брони.");
        _motifBallot = new VBoxContainer { Name="motif-review",Visible=false };
        body.AddChild(_motifBallot);
        _homeOrderActions = new HFlowContainer();
        _homeOrderActions.AddThemeConstantOverride("h_separation", 12);
        body.AddChild(_homeOrderActions);
        _homeOrderDefer = RoomLink(_homeOrderActions, string.Empty, ReturnFromHomeOrder);
        _homeOrderDefer.Name = "home-order-defer";
    }

    private Label HomeOrderLine(Container body, string name, int size, Color colour)
    {
        var line = OverviewLabel(body, string.Empty, size, colour);
        line.Name = name;
        line.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return line;
    }

    private void HideHomeOrder()
    {
        if (_homeOrderSheet is null) return;
        _homeOrderSheet.Visible = false;
        _homeOrderFixtureId = null;
        _homeOrderSheet.RemoveMeta("fixture_id");
        _homeOrderSheet.RemoveMeta("layout_id");
    }

    private void ComparePrint()
    {
        if (!_comparePrint.IsVisibleInTree() || _homeOrderFixtureId is not { } id ||
            SelectedMatchdayFixture() is not { } fixture || fixture.Id != id ||
            !CanComparePrint(fixture)) return;
        _reviewedStandFixture = null;
        LeaveLegacyMatchday();
        OpenStandWorkshopForFixture(id);
        if (WorkshopEstimateFixture(GetSelectedOrganization())?.Id == id)
            OpenRunStudy(preferFit: true);
    }

    private bool CanComparePrint(Fixture fixture)
    {
        var group = GetSelectedOrganization();
        if (_reviewedStandFixture != fixture.Id || _choreoPartnerId != null ||
            fixture.Kind != FootballFixtureKind.Club || fixture.Date <= _world.CurrentDate ||
            _editedDesign is not { } id || _simulator.ChoreographyFor(group.Id,fixture.Id) != null ||
            !StandDesignCatalog.TryParseLayoutId(_choreoLayoutId, out var selected, out int number) ||
            selected != id) return false;
        var design = _simulator.GetStandDesign(id);
        return design.OwnerId == group.Id && number == design.Latest.Number && SavedStandMatchesDraft(design);
    }

    /// <param name="selected">The preview currently chosen in the display form, or null when nothing can be ordered.</param>
    private void RefreshHomeOrder(Organization org, Fixture fixture, ChoreographyPreview selected)
    {
        if (_homeOrderSheet is null) return;
        if (selected is null || fixture is null || org is null)
        {
            HideHomeOrder();
            return;
        }

        _homeOrderFixtureId = fixture.Id;
        _homeOrderSheet.SetMeta("fixture_id", fixture.Id.Value.ToString("N"));
        _homeOrderSheet.SetMeta("layout_id", selected.Layout.Id);
        _homeOrderSheet.Visible = true;

        var layout = LayoutName(selected.Layout.Id, selected.Layout.Label);
        _homeOrderHeading.Text = (FixtureLabel(fixture) + " · " + MatchDate(fixture.Date)).ToUpper(UiCulture);

        // Price and payer. A joint proposal moves money only if the partner accepts; a refusal is recorded and costs nothing.
        string price;
        if (selected.PartnerId is { } partnerId)
        {
            var partner = OrganizationName(partnerId);
            price = BiographyText(
                $"{layout} · {Money(selected.OrganizerCost)} from {OrganizationName(org.Id)} + {Money(selected.PartnerCost)} from {partner} if the partner accepts.",
                $"{layout} · {Money(selected.OrganizerCost)} от {OrganizationName(org.Id)} + {Money(selected.PartnerCost)} от {partner}, если партнёр согласится.");
        }
        else
            price = BiographyText($"{layout} · {Money(selected.OrganizerCost)}\nPayer: {OrganizationName(org.Id)}",
                $"{layout} · {Money(selected.OrganizerCost)}\nПлательщик: {OrganizationName(org.Id)}");
        _homeOrderPrice.Text = price;
        _homeOrderOffer.Visible = _simulator.AvailableClubOffer(org.Id) != null;
        if (_homeOrderOffer.Visible)
        {
            var until = OverviewDate(fixture.Date.AddDays(ClubMaterials.Days - 1));
            _homeOrderOffer.Text = selected.PartnerId == null && selected.Layout.Id is StandWork.Flags or ClubMaterials.Cards &&
                fixture.Kind == FootballFixtureKind.Club && fixture.HomeClubId == org.ClubId
                ? BiographyText($"Pay now. If the full crew performs, claim {Money(selected.OrganizerCost)} in Council by {until}. One claim in all.",
                    $"Оплата сейчас. При полном показе до {until} включительно можно вернуть {Money(selected.OrganizerCost)} в совете. Только один возврат.")
                : BiographyText("Outside the offer. Only a solo home league display of flags or cards qualifies.",
                    "Клуб этот заказ не оплатит. Только флаги или карточки своей группы на домашнем матче лиги.");
        }

        // Ordinary cash only: restricted funds are held outside Organization.Cash and are not counted here.
        var after = selected.BalanceAfter;
        _homeOrderBalance.Text = after >= 0
            ? BiographyText($"Spendable cash · {Money(org.Cash)} → {Money(after)}",
                $"Свободно в кассе · {Money(org.Cash)} → {Money(after)}")
            : BiographyText($"Ordinary cash short for this payment · {Money(-after)}",
                $"Свободных денег на эту оплату не хватает · {Money(-after)}");
        _homeOrderBalance.AddThemeColorOverride("font_color", after < 0 ? Burgundy : Ink);

        RefreshHomeOrderRent(org, after, selected.UnavailableReason is null);

        // Today's eligible head count against the minimum. Who takes part is decided from the matchday roster.
        var counted = selected.PartnerId is { } joint
            ? BiographyText($"{selected.OrganizerParticipants} from {OrganizationName(org.Id)} + {selected.PartnerParticipants} from {OrganizationName(joint)}",
                $"{selected.OrganizerParticipants} от {OrganizationName(org.Id)} + {selected.PartnerParticipants} от {OrganizationName(joint)}")
            : selected.OrganizerParticipants.ToString(UiCulture);
        _homeOrderQuality.Text = string.Empty;
        _homeOrderRoster.Text = BiographyText(
            $"Eligible today: {counted}. Needed on {OverviewDate(fixture.Date)}: {selected.Layout.MinimumParticipants}. Attendance is filed after the display.",
            $"Сегодня доступны: {counted}. На {OverviewDate(fixture.Date)} нужны: {selected.Layout.MinimumParticipants}. Явку запишут после перформанса.");
        _printTerms.GetParent<Control>().Visible = selected.Layout.Design != null;
        _comparePrint.Visible = false;
        _printTerms.Text = "";
        if (selected.Layout.Design is { } design)
        {
            var cutoff = fixture.Date.AddDays(-System.Math.Max(1, design.PreparationDays));
            int missing = System.Math.Max(0, selected.Layout.MinimumParticipants - selected.ProjectedParticipants);
            var date = OverviewDate(cutoff);
            _printTerms.Text = cutoff < _world.CurrentDate
                ? BiographyText($"Print cutoff passed on {date}.", $"Срок печати истёк {date}.")
                : BiographyText($"Send to print by {date}.", $"В печать до {date} включительно.");
            if (missing > 0) _printTerms.Text += BiographyText(
                $" Short by {missing}. A partial display still costs the full price.",
                $" Не хватает людей — {missing}. Неполный показ оплачивается целиком.");
            _printTerms.SetMeta("missing",missing);
            _printTerms.SetMeta("cutoff",cutoff.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture));
            _comparePrint.Visible = (missing > 0 || selected.BalanceAfter < 0 || cutoff < _world.CurrentDate) &&
                CanComparePrint(fixture);
            if (selected.ProjectedQuality is { } forecast)
            {
                _homeOrderQuality.Text = BiographyText($"Drawing {design.EstimatedQuality}/100 · today's crew\n",
                    $"Эскиз {design.EstimatedQuality}/100 · при текущем составе\n")
                    + DisplayGrade(design.EstimatedQuality, selected.ProjectedParticipants, selected.Layout.MinimumParticipants, forecast, false);
                if (missing > 0) _homeOrderQuality.Text += BiographyText(
                    $"\nFind {missing} more or simplify the design.", $"\nНужно ещё {missing} чел. или эскиз попроще.");
            }
        }

        _homeOrderQuality.Visible = _homeOrderQuality.Text.Length > 0;
        _homeOrderDivider.Visible = _homeOrderQuality.GetParent<Control>().Visible =
            _homeOrderQuality.Visible || _homeOrderRent.Visible;
        if (YardAllocation.For(_world,fixture) is {} yard)
        {
            var terms = BiographyText($"Harbour Cup · Mill Yard · {yard.Places} places · one block",
                $"Кубок гавани · Mill Yard · мест {yard.Places} · один сектор");
            var restriction = selected.UnavailableReason is YardAllocation.Crew or YardAllocation.Material or YardAllocation.Section
                ? MotifReason(selected.UnavailableReason)
                : BiographyText("Paper, card or light cloth.","Бумага, картон или лёгкая ткань.");
            _homeOrderRoster.Text = terms + "\n" + restriction + "\n" + _homeOrderRoster.Text;
            _homeOrderRoster.SetMeta("yard",yard.Source.Value.ToString("N"));
        }
        else if (_homeOrderRoster.HasMeta("yard")) _homeOrderRoster.RemoveMeta("yard");
        if (WharfHearing.For(_world,fixture) is {} trial)
            _homeOrderRoster.Text=(selected.UnavailableReason is WharfHearing.Row or WharfHearing.Edge ?
                MotifReason(selected.UnavailableReason) : WharfFinding(trial))+"\n"+_homeOrderRoster.Text;
        RefreshHearing(org,fixture,selected);
        _homeOrderDefer.Text = BiographyText($"Leave {Money(org.Cash)} in the treasury", $"Оставить в кассе {Money(org.Cash)}");
        _homeOrderDefer.TooltipText = BiographyText("Return to the fixture without booking.", "Вернуться к матчу без заказа.");

        _homeOrderSheet.AccessibilityName = string.Join(". ", _homeOrderHeading.Text, _homeOrderPrice.Text, _homeOrderBalance.Text,
            _homeOrderRent.Visible ? _homeOrderRent.Text : "", _homeOrderRoster.Text, _homeOrderQuality.Text, _printTerms.Text);
    }

    /// <summary>The next contractual rent of the lease in force, from the headquarters preview; no estimate when there is no lease.</summary>
    private void RefreshHomeOrderRent(Organization org, decimal after, bool available)
    {
        var lease = _simulator.PreviewHeadquarters(org.Id);
        if (lease.Premises != HeadquartersPremisesKind.RentedRoom || lease.NextRentDueOn is not { } due)
        {
            _homeOrderRent.Visible = _homeOrderRentTitle.Visible = false;
            _homeOrderRent.Text = BiographyText("No rent scheduled.", "Аренда не назначена.");
            _homeOrderRent.AddThemeColorOverride("font_color", MutedInk);
            return;
        }

        _homeOrderRent.Visible = _homeOrderRentTitle.Visible = true;
        var difference = (available ? after : org.Cash) - lease.WeeklyRent;
        var balance = ProductionBalance(difference);
        var comparison = available ? BiographyText("After order and rent: ", "После заказа и аренды: ")
            : BiographyText("From current cash, after rent: ", "Из текущей кассы после аренды: ");
        var text = MatchDate(due) + " · " + Money(lease.WeeklyRent) + "\n" + comparison + balance;
        if (lease.OutstandingRentWeeks > 0)
            text += "\n" + BiographyText($"Already due and unpaid · {lease.OutstandingRentWeeks} wk · {Money(lease.OutstandingRent)}",
                $"Уже к оплате · недель: {lease.OutstandingRentWeeks} · {Money(lease.OutstandingRent)}");
        // The settlement rule as the simulator applies it: an uncovered week ends the lease, the deposit is kept, no debt is carried.
        if (difference < 0 || lease.OutstandingRentWeeks > 0)
            text += "\n" + BiographyText(
                $"If rent goes unpaid, the group loses the room and its {Money(lease.Deposit)} deposit.",
                $"При неоплате группа потеряет комнату и залог {Money(lease.Deposit)}.");
        _homeOrderRent.Text = text;
        _homeOrderRent.AddThemeColorOverride("font_color", difference < 0 ? Burgundy : Ink);
    }

    /// <summary>Navigation only: no command is executed, so cash, proposals and attendance are untouched.</summary>
    private void ReturnFromHomeOrder()
    {
        if (_homeOrderFixtureId is not { } fixtureId) return;
        OpenMatchday(fixtureId);
    }
}
