using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private VBoxContainer _exchangeSection = null!;
    private HBoxContainer _exchangeHeading = null!;
    private Label _exchangeCash = null!;
    private Button _exchangeRegisterLink = null!;
    private HBoxContainer _exchangeComparison = null!;
    private HBoxContainer _nationalBrief = null!;
    private ItemList _programRecord = null!;
    private Label _programDetails = null!;
    private Button _programFixture = null!;
    private FixtureId? _exchangeFixture;

    private void BuildInternationalSection(VBoxContainer section)
    {
        _exchangeSection = section;
        _exchangeHeading = new HBoxContainer();
        _exchangeHeading.AddThemeConstantOverride("separation", 14);
        section.AddChild(_exchangeHeading);
        EditorialLabel(_exchangeHeading, ExchangeUi("heading"), 37, Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _exchangeCash = OverviewLabel(_exchangeHeading, string.Empty, 20, Ink);
        _exchangeCash.AutowrapMode = TextServer.AutowrapMode.Off;
        _exchangeCash.VerticalAlignment = VerticalAlignment.Center;
        _exchangeRegisterLink = RoomLink(_exchangeHeading, ExchangeUi("open-register"),
            () => _campaignScroll.EnsureControlVisible(_programDetails));
        _exchangeRegisterLink.Name = "exchange-open-register";
        _exchangeComparison = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _exchangeComparison.AddThemeConstantOverride("separation", 20);
        section.AddChild(_exchangeComparison);

        _nationalBrief = new HBoxContainer();
        _nationalBrief.AddThemeConstantOverride("separation", 22);
        section.AddChild(_nationalBrief);
        Rule(section, RuleInk, 1);
        EditorialLabel(section, ExchangeUi("register"), 27, Ink);
        _programRecord = NewList(105);
        _programRecord.Name = "exchange-register";
        _programRecord.ItemSelected += index => ShowExchangeRecord((int)index);
        section.AddChild(_programRecord);
        _programDetails = OverviewLabel(section, string.Empty, 20, MutedInk);
        _programDetails.Name = "exchange-receipt";
        _programFixture = RoomLink(section, ExchangeUi("open-matchday"), () => OpenMatchday(_exchangeFixture));
        _programFixture.Name = "exchange-open-matchday";
    }

    private async void OpenExchangeDossier()
    {
        ShowWorkspace(Workspace.World);
        var tabs = (TabContainer)_exchangeSection.GetParent();
        tabs.CurrentTab = tabs.GetTabIdxFromControl(_exchangeSection);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (IsInsideTree() && _exchangeSection.IsVisibleInTree())
            _campaignScroll.ScrollVertical += (int)Math.Ceiling(_exchangeHeading.GlobalPosition.Y - _campaignScroll.GlobalPosition.Y);
    }

    private void RefreshInternationalSection()
    {
        if (_exchangeSection is null || !_exchangeSection.IsVisibleInTree()) return;
        var owner = GetSelectedOrganization();
        _exchangeCash.Text = ExchangeUi("cash", owner.Cash);
        ClearChildren(_exchangeComparison);
        foreach (var partner in _simulator.InternationalExchangePartners(owner.Id))
        {
            var sheet = Panel(_exchangeComparison, PaperStyle(new Color("e4e2d6"), RuleInk, 24, 21), 1f);
            EditorialLabel(sheet, partner.Name, 28, Ink);
            OverviewLabel(sheet, $"{partner.City} · {partner.Country}", 20, Burgundy);
            Rule(sheet, Ink, 1);
            BuildExchangeAction(sheet, owner, InternationalProgramKind.VisitAbroad, partner);
            Rule(sheet, RuleInk, 1);
            BuildExchangeAction(sheet, owner, InternationalProgramKind.HostExchange, partner);
        }
        ClearChildren(_nationalBrief);
        var national = _simulator.PreviewInternationalProgram(owner.Id, InternationalProgramKind.NationalMatch);
        OverviewLabel(_nationalBrief, ExchangeUi("national-terms", national.Destination, MatchDate(national.Date), national.Cost), 20, Ink)
            .SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var nationalAction = AddButton(_nationalBrief, ExchangeUi("national-action"), () => ArrangeExchange(owner.Id, national.Kind, null));
        SetAvailability(nationalAction, ExchangeReason(national.UnavailableReason));
        if (national.UnavailableReason is { } reason)
            OverviewLabel(_nationalBrief, ExchangeReason(reason), 18, Burgundy).SizeFlagsHorizontal = SizeFlags.ExpandFill;

        _programRecord.Clear();
        var selected = 0;
        foreach (var program in _simulator.InternationalProgramsOf(owner.Id)
            .OrderByDescending(item => _world.Fixtures.Single(fixture => fixture.Id == item.FixtureId).Date))
        {
            var fixture = _world.Fixtures.Single(item => item.Id == program.FixtureId);
            var status = program.Outcome is null ? ExchangeUi("scheduled") : ExchangeUi("attended", program.Outcome.Participants.Count);
            var index = _programRecord.AddItem($"{MatchDate(fixture.Date)} · {FixtureLabel(fixture)} · {status}");
            _programRecord.SetItemMetadata(index, fixture.Id.Value.ToString());
            if (_exchangeFixture == fixture.Id) selected = index;
        }
        _exchangeRegisterLink.Visible = _programRecord.ItemCount > 0;
        if (_programRecord.ItemCount > 0) _programRecord.Select(selected);
        ShowExchangeRecord(selected);
    }

    private void BuildExchangeAction(VBoxContainer sheet, Organization owner, InternationalProgramKind kind, InternationalExchangePartner partner)
    {
        var visit = kind == InternationalProgramKind.VisitAbroad;
        var preview = _simulator.PreviewInternationalProgram(owner.Id, kind, partner.Id);
        EditorialLabel(sheet, ExchangeUi(visit ? "visit" : "host"), 23, Ink);
        OverviewLabel(sheet, preview.Destination, 19, Ink);
        OverviewLabel(sheet, ExchangeUi("terms", preview.Cost, MatchDate(preview.Date), preview.BookingLeadDays), 19, Ink);
        var total = preview.Cost + _simulator.LowestExchangeAttendanceQuote(owner.Id, kind);
        var balance = owner.Cash - total;
        var after = ExchangeUi(balance >= 0 ? "remaining" : "short", Math.Abs(balance));
        OverviewLabel(sheet, ExchangeUi("attendance-total", total, after), 19, balance >= 0 ? Ink : Burgundy);
        if (visit)
            OverviewLabel(sheet, ExchangeUi(PilotPyramid.IsEnrolled(_world) ? "book-by" : "travel-notice", preview.TravelDays), 18, MutedInk);
        OverviewLabel(sheet, ExchangeUi("attendance-trust", preview.ExpectedTrustGain, preview.ExpectedPartnerTrustGain), 19, MutedInk);
        var action = AddButton(sheet, ExchangeUi(visit ? "visit-action" : "host-action", partner.City), () => ArrangeExchange(owner.Id, kind, partner.Id));
        action.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        action.SetMeta("partner_id", partner.Id.Value.ToString());
        action.SetMeta("program_kind", kind.ToString());
        var reason = ExchangeReason(preview.UnavailableReason, preview.Date.Year);
        SetAvailability(action, reason);
        if (reason is not null) OverviewLabel(sheet, reason, 18, Burgundy);
    }

    private void ArrangeExchange(OrganizationId owner, InternationalProgramKind kind, OrganizationId? partner)
    {
        RunCultureAction(() =>
        {
            var program = _simulator.ArrangeInternationalProgram(owner, kind, partner);
            _exchangeFixture = program.FixtureId;
            return ExchangeUi("added");
        });
    }

    private void ShowExchangeRecord(int index)
    {
        _exchangeFixture = null;
        _programFixture.Hide();
        _programDetails.Text = ExchangeUi("empty");
        if (index >= _programRecord.ItemCount || !Guid.TryParse(_programRecord.GetItemMetadata(index).AsString(), out var id)) return;
        _exchangeFixture = new FixtureId(id);
        var group = GetSelectedOrganization().Id;
        var program = _simulator.InternationalProgramsOf(group).FirstOrDefault(item => item.FixtureId == _exchangeFixture);
        var fixture = _world.Fixtures.FirstOrDefault(item => item.Id == _exchangeFixture);
        if (program is null || fixture is null) return;
        var (ground, city) = _world.VenueOf(fixture);
        var organizedHere = program.OrganizerId == group;
        var payment = organizedHere ? _world.Transactions.FirstOrDefault(item => item.Id == program.TransactionId) : null;
        var venue = _world.CountryOf(fixture) is { } country ? $"{ground} · {city} · {country.Name}" : $"{ground} · {city}";
        var outcome = program.Outcome is { } result
            ? organizedHere ? ExchangeUi("attended", result.Participants.Count)
                : ExchangeUi("attended-by", OrganizationName(program.OrganizerId), result.Participants.Count)
            : ExchangeUi("needs-attendance");
        _programDetails.Text = payment is null ? $"{venue}\n{outcome}"
            : ExchangeUi("receipt", venue, Math.Abs(payment.Amount), MatchDate(payment.Date), outcome);
        if (!organizedHere) _programDetails.Text += "\n" + ExchangeUi("arranged-by", OrganizationName(program.OrganizerId));
        if (_simulator.MatchdayPlanFor(group, fixture.Id) is { } booking)
            _programDetails.Text += "\n" + ExchangeUi("paid-booking", OptionLabel(booking.OptionId), booking.Cost,
                (payment is null ? 0m : Math.Abs(payment.Amount)) + booking.Cost);
        _programFixture.Visible = _simulator.MatchdayVenueFor(group, fixture.Id) is not null;
    }

    private string ExchangeReason(string message, int year = 0) => message switch
    {
        "The exchange needs at least two active supporters." => ExchangeUi("need-roster"),
        "The pilot exchange invitation is for domestic associations." => ExchangeUi("domestic-only"),
        "This organization already arranged this program." => ExchangeUi("already-arranged"),
        "An earlier visit abroad is still pending. It must be played before another is arranged." => ExchangeUi("visit-pending"),
        "An earlier hosted exchange is still pending. It must be played before another is arranged." => ExchangeUi("host-pending"),
        _ when message == $"This organization already arranged a visit abroad for {year}." => ExchangeUi("visit-year", year),
        _ when message == $"This organization already arranged a hosted exchange for {year}." => ExchangeUi("host-year", year),
        "The domestic federation has suspended international club licensing. National fixtures remain available." => ExchangeUi("license-suspended"),
        "The partner club's federation has suspended international club licensing." => ExchangeUi("partner-license-suspended"),
        "The national friendly is already on the world calendar. You can make a matchday plan for it." => ExchangeUi("national-arranged"),
        _ => message
    };

    private string ExchangeUi(string key, params object[] args) => LocalText(ExchangeText, key, args);

    private static readonly IReadOnlyDictionary<string, (string English, string Russian)> ExchangeText =
        new Dictionary<string, (string English, string Russian)>(StringComparer.Ordinal)
        {
            ["heading"] = ("Supporter exchanges", "Обмены болельщиков"),
            ["open-dossier"] = ("Open supporter exchanges", "Открыть обмены болельщиков"),
            ["register"] = ("Arranged fixtures", "Согласованные матчи"),
            ["open-register"] = ("View receipts", "К квитанциям"),
            ["visit"] = ("Visit abroad", "Выезд к партнёрам"),
            ["host"] = ("Host the delegation", "Приём делегации"),
            ["terms"] = ("{0:0.##} units to arrange · {1} · {2} days to prepare", "{0:0.##} ед. за организацию · {1} · дн. на подготовку: {2}"),
            ["book-by"] = ("Book group travel at least {0} days before kickoff.", "Групповая бронь закрывается за {0} дн. до матча."),
            ["travel-notice"] = ("Travel notice · {0} days", "На подготовку поездки · {0} дн."),
            ["cash"] = ("Ordinary cash · {0:0.##}", "В кассе группы · {0:0.##}"),
            ["attendance-total"] = ("With group attendance · from {0:0.##} units · {1}", "С участием группы · от {0:0.##} ед. · {1}"),
            ["remaining"] = ("{0:0.##} left", "останется {0:0.##}"),
            ["short"] = ("{0:0.##} short", "не хватает {0:0.##}"),
            ["ticket-deadline"] = ("Book by {0}.", "Бронь до {0} включительно."),
            ["attendance-trust"] = ("If your group attends · our trust +{0} · their trust +{1}.",
                "При участии группы · наше доверие +{0} · их доверие +{1}."),
            ["visit-action"] = ("Arrange a visit to {0}", "Организовать выезд в {0}"),
            ["host-action"] = ("Invite supporters from {0}", "Пригласить болельщиков из {0}"),
            ["national-action"] = ("Arrange national friendly", "Организовать матч сборных"),
            ["national-terms"] = ("National friendly · {0} · {1} · {2:0.##} units", "Матч сборных · {0} · {1} · {2:0.##} ед."),
            ["scheduled"] = ("Scheduled", "Согласован"),
            ["attended"] = ("Supporters attended · {0}", "Присутствовало болельщиков · {0}"),
            ["attended-by"] = ("Attendance from {0} · {1}", "Участников от группы «{0}» · {1}"),
            ["added"] = ("Fixture added. Arrange group attendance in Matchday.", "Матч добавлен. Бронь группы доступна на экране дня матча."),
            ["empty"] = ("Arranged exchanges will appear here.", "Здесь будут согласованные выезды и приёмы."),
            ["needs-attendance"] = ("Group attendance is booked separately in Matchday.", "Участие группы оформляется отдельно на экране дня матча."),
            ["receipt"] = ("{0}\nArranged for {1:0.##} units on {2}. {3}", "{0}\nОрганизация оплачена {2} · {1:0.##} ед. {3}"),
            ["paid-booking"] = ("{0} · {1:0.##} units · total paid {2:0.##}", "{0} · {1:0.##} ед. · всего оплачено {2:0.##}"),
            ["arranged-by"] = ("Arranged by {0}.", "Матч организовала группа «{0}»."),
            ["ledger-visit"] = ("Visit to {0}", "Выезд к группе «{0}»"),
            ["ledger-host"] = ("Hosting {0}", "Приём группы «{0}»"),
            ["open-matchday"] = ("Open matchday planning", "Открыть план матча"),
            ["need-roster"] = ("The exchange needs at least two active supporters.", "Для обмена нужно минимум двое активных болельщиков."),
            ["domestic-only"] = ("The national friendly is organized by domestic associations.", "Матч сборных организуют группы внутренней лиги."),
            ["already-arranged"] = ("This organization already arranged this program.", "Группа уже согласовала эту программу."),
            ["visit-pending"] = ("A visit is already on the calendar.", "Один выезд уже стоит в календаре."),
            ["host-pending"] = ("A delegation is already due to visit.", "Один приём уже стоит в календаре."),
            ["visit-year"] = ("The visit for {0} is already booked.", "Выезд на {0} год уже согласован."),
            ["host-year"] = ("The home exchange for {0} is already booked.", "Приём на {0} год уже согласован."),
            ["license-suspended"] = ("The federation has suspended the club’s license for international matches.", "Федерация приостановила лицензию клуба на международные матчи."),
            ["partner-license-suspended"] = ("The partner club’s international license is suspended.", "Международная лицензия клуба партнёра приостановлена."),
            ["national-arranged"] = ("The national friendly is already on the calendar.", "Матч сборных уже есть в календаре.")
        };
}
