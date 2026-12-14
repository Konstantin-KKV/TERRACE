using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private BoxContainer _intakePair;

    // The landing page is a short desk. The case puts each study on its own
    // mount, while the register files the two sources alongside the totals.
    // Reorient the same controls so drafts and keyboard focus survive page turns.
    private void ArrangeIntake()
    {
        if (!_museumIntake.Visible || !IsInstanceValid(_intakePair)) return;
        bool display = _reading == _collectionBook && _readingKey == "display";
        bool register = _reading == _collectionBook && _readingKey == "register";
        bool shortPage = GetViewportRect().Size.Y < 970;
        _intakePair.Vertical = register;
        foreach (BoxContainer choice in _intakePair.GetChildren())
        {
            choice.Vertical = display;
            var mount = choice.GetChild<MuseumEmptyMount>(0);
            mount.CustomMinimumSize = new Vector2(display ? 0 : 177,
                display ? shortPage ? 220 : 306 : shortPage ? 173 : 219);
        }
    }

    private VBoxContainer FirstObjectSlip(bool programme, DateOnly? date = null)
    {
        var desk = new BoxContainer { Name = programme ? "museum-programme-study" : "museum-cloth-study",
            SizeFlagsHorizontal = SizeFlags.ExpandFill };
        desk.AddThemeConstantOverride("separation", 9);
        _intakePair.AddChild(desk);
        desk.AddChild(new MuseumEmptyMount
        {
            Face = _displayFont, Russian = _russian, Programme = programme,
            EventDate = date?.ToString("dd.MM.yyyy", UiCulture), SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = .8f, MouseFilter = MouseFilterEnum.Ignore
        });
        var slip = DocumentSurface(desk, "museum_label", new Color("d9cdb6"), 1.65f, 17, 10);
        Rule(slip, programme ? Burgundy : Ink, 2);
        ArrangeIntake();
        return slip;
    }

    private void PresentFirstAccession(Organization owner)
    {
        ClearChildren(_museumIntake);
        _intakePair = new BoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _intakePair.AddThemeConstantOverride("separation", 16);
        _museumIntake.AddChild(_intakePair);
        var maker = owner.Members.Where(entry => WorldState.IsCurrentMember(entry.Value)).Select(entry => entry.Key)
            .OrderBy(id => CharacterName(id), StringComparer.Ordinal).Select(id => (CharacterId?)id).FirstOrDefault();
        var sample = new BannerSpecification(_russian ? "Первый баннер" : "First banner", string.Empty, BannerMaterial.PaintedCloth,
            DesignColour.Red, DesignColour.White, BannerCatalog.MinimumWidth, BannerCatalog.MinimumHeight, maker ?? default);
        var quote = _simulator.QuoteBanner(owner.Id, sample);
        if (quote.UnavailableReason is null)
        {
            var cloth = FirstObjectSlip(false);
            EditorialLabel(cloth, BiographyText("Make a banner", "Изготовить баннер"), 26, Ink);
            var cost = Money(quote.Cost);
            BoldLabel(cloth, BiographyText($"Painted cloth · {cost}", $"Расписанная ткань · {cost}"), 18, Burgundy);
            OverviewLabel(cloth, BiographyText("Name it at the bench. The finished banner goes into the collection.",
                "Дайте баннеру имя. После изготовления он поступит в музей."), 19, Ink);
            var button = AddButton(cloth, _russian ? "Открыть раскрой баннера" : "Open the cutting table", () =>
            {
                ShowWorkspace(Workspace.Culture);
                _workshopTabs.CurrentTab = 1;
                _bannerWidth.Value = sample.WidthMetres;
                _bannerHeight.Value = sample.HeightMetres;
                SetDraftField(_bannerMaterial, sample.Material.ToString());
                ShowBannerQuote();
                FocusIntakeTarget(_bannerName);
            });
            button.Name = "museum-first-banner";
            button.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            PrimaryStyle(button);
        }

        var booked = _simulator.CommunityEventsOf(owner.Id).Where(item => item.Outcome is null)
            .OrderBy(item => item.EventDate).FirstOrDefault();
        if (booked is not null)
        {
            var record = FirstObjectSlip(true, booked.EventDate);
            EditorialLabel(record, BiographyText("Event on the calendar", "Событие в календаре"), 26, Ink);
            var eventName = booked.Name == CommunityEventCatalog.Find(booked.Kind).Name ? CommunityEventName(booked.Kind) : booked.Name;
            OverviewLabel(record, _russian ? $"Если событие состоится, в музей поступит памятная вещь. Нужно участников: {booked.RequiredParticipants}."
                : $"A souvenir enters the register if the event takes place with at least {booked.RequiredParticipants} participants.", 19, Ink);
            var paper = RoomLink(record, $"{MatchDate(booked.EventDate)} · {eventName}", () => OpenArchiveRecord(booked.SchedulingHistoryId));
            paper.Name = "museum-first-event-record";
            paper.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            paper.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            return;
        }

        var template = CommunityEventCatalog.Find(CommunityEventKind.Culture);
        var funds = _world.RestrictedFunds.Any(fund => fund.HolderId == owner.Id && fund.IsOpen
            && fund.PurposeId == CommunityEventCatalog.FundingPurpose && fund.Balance >= template.Cost);
        if (funds || owner.Cash >= template.Cost)
        {
            var horizon = Math.Min(CommunityEventCatalog.MaximumPlanningDays, DateOnly.MaxValue.DayNumber - _world.CurrentDate.DayNumber);
            for (var days = template.LeadDays; days <= horizon; days++)
            {
                var preview = _simulator.PreviewCommunityEvent(owner.Id, template.Kind, CommunityEventScale.Local, _world.CurrentDate.AddDays(days));
                if (preview.ExpectedParticipants < preview.Required || preview.Funding.FirstOrDefault(option => option.UnavailableReason is null) is not { } funding)
                    continue;
                var programme = FirstObjectSlip(true, preview.Date);
                EditorialLabel(programme, BiographyText("Stand story evening", "Вечер историй"), 26, Ink);
                BoldLabel(programme, $"{MatchDate(preview.Date)}   ·   {Money(preview.Cost)}", 18, Burgundy);
                OverviewLabel(programme, BiographyText(
                    $"To file the programme, at least {preview.Required} must attend. Expected turnout {preview.ExpectedParticipants}.",
                    $"Программа попадёт в музей, если придут хотя бы {preview.Required}. Ожидаем {preview.ExpectedParticipants}."), 19, Ink);
                var prepare = AddButton(programme, BiographyText("Plan the evening", "Подготовить вечер"), () =>
                {
                    ShowWorkspace(Workspace.Culture);
                    ReadPaper(_workshopBook, "programme");
                    SetDraftField(_communityKind, template.Kind.ToString());
                    SetDraftField(_communityScale, CommunityEventScale.Local.ToString());
                    _communityDays.Value = preview.Date.DayNumber - _world.CurrentDate.DayNumber;
                    ShowCommunityPreview();
                    SetDraftField(_communityFunding, funding.FundId?.Value.ToString() ?? string.Empty);
                    ShowCommunityPreview();
                    FocusIntakeTarget(_scheduleCommunity);
                });
                prepare.Name = "museum-first-event";
                prepare.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
                PrimaryStyle(prepare);
                return;
            }
        }

        if (quote.UnavailableReason is null) return;
        var slip = FirstObjectSlip(false);
        EditorialLabel(slip, _russian ? "Материалы для первого баннера" : "Materials for the first banner", 25, Ink);
        var missing = Money(Math.Max(0, -quote.BalanceAfter));
        var note = maker is null
            ? (_russian ? "Чтобы изготовить баннер, группе нужен действующий участник." : "The cloth needs a current member to make it.")
            : (_russian ? $"Для полотнища 2 × 1 м нужно {Money(quote.Cost)}. В кассе не хватает {missing}."
                : $"A 2 × 1 m cloth costs {Money(quote.Cost)}. The group is {missing} short.");
        if (maker is not null && _world.CurrentDate < new DateOnly(9999, 12, 1))
        {
            var today = _world.CurrentDate;
            var nextMonth = new DateOnly(today.Year, today.Month, 1).AddMonths(1);
            var expected = _world.MonthlyDues(owner, nextMonth);
            if (expected > 0) note += _russian
                ? $" Ближайший сбор взносов — {MatchDate(nextMonth)}. При нынешнем составе ожидается {Money(expected)}."
                : $" Member dues are collected on {MatchDate(nextMonth)}. The current roster would bring in {Money(expected)}.";
        }
        OverviewLabel(slip, note, 19, Ink).Name = "museum-intake-block";
        RoomLink(slip, maker is null ? (_russian ? "Открыть состав группы" : "See the group roster")
            : (_russian ? "Открыть кассовую книгу" : "Open the cashbook"), () =>
        {
            ShowWorkspace(maker is null ? Workspace.Group : Workspace.Records);
            if (maker is not null) FocusIntakeTarget(_cashbookOpening);
        }).Name = "museum-intake-recovery";
    }

    private void OpenMuseumIntake()
    {
        // A title can be visible while the actionable part of the accession slip is below the fold.
        // Resolve on demand because a booking, funding or membership change rebuilds the slip.
        var target = _museumIntake.FindChildren("museum-*", "Button", true, false).OfType<Button>()
            .FirstOrDefault(button => !button.Disabled && button.IsVisibleInTree());
        FocusIntakeTarget((Control)target ?? _museumTitle);
        if (target == null) return;
        var edge = target.GetGlobalRect().End.Y + 12;
        var bottom = _campaignScroll.GetGlobalRect().End.Y;
        if (edge > bottom) _campaignScroll.ScrollVertical += (int)Math.Ceiling(edge - bottom);
    }

    private void FocusIntakeTarget(Control target)
    {
        target.GrabFocus();
        _campaignScroll.EnsureControlVisible(target);
    }
}
