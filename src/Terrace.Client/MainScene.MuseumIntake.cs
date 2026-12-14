using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private void PresentFirstAccession(Organization owner)
    {
        ClearChildren(_museumIntake);
        var desk = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        desk.AddThemeConstantOverride("separation", 20);
        _museumIntake.AddChild(desk);
        var mount = new MuseumEmptyMount
        {
            Face = _displayFont, Russian = _russian,
            CustomMinimumSize = new Vector2(185, 230), SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.05f, MouseFilter = MouseFilterEnum.Ignore
        };
        desk.AddChild(mount);
        var slip = DocumentSurface(desk, "museum_label", new Color("d9cdb6"), 1.65f, 22, 12);
        Rule(slip, Ink, 2);
        var maker = owner.Members.Where(entry => WorldState.IsCurrentMember(entry.Value)).Select(entry => entry.Key)
            .OrderBy(id => CharacterName(id), StringComparer.Ordinal).Select(id => (CharacterId?)id).FirstOrDefault();
        var sample = new BannerSpecification(_russian ? "Первый баннер" : "First banner", string.Empty, BannerMaterial.PaintedCloth,
            DesignColour.Red, DesignColour.White, BannerCatalog.MinimumWidth, BannerCatalog.MinimumHeight, maker ?? default);
        var quote = _simulator.QuoteBanner(owner.Id, sample);
        if (quote.UnavailableReason is null)
        {
            var header = Columns(slip);
            var cut = EditorialLabel(header, _russian ? "Изготовить первый баннер" : "Make the first banner", 26, Ink);
            cut.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var date = BoldLabel(header, MatchDate(_world.CurrentDate), 17, Burgundy);
            date.AddThemeFontOverride("font", _figureFont);
            date.AutowrapMode = TextServer.AutowrapMode.Off;
            date.VerticalAlignment = VerticalAlignment.Center;
            var cost = Money(quote.Cost);
            OverviewLabel(slip, _russian ? $"Расписанная ткань, 2 × 1 м. Стоимость материалов — {cost}. Дайте баннеру имя в мастерской. Готовое полотнище сразу поступит в музей."
                : $"Painted cloth, 2 × 1 m. Materials cost {cost}. Name the banner at the bench. The finished cloth goes straight into the collection.", 19, Ink);
            var button = AddButton(slip, _russian ? "Открыть раскрой баннера" : "Open the cutting table", () =>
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
            mount.Programme = quote.UnavailableReason is not null;
            Rule(slip, RuleInk, 1);
            var eventName = booked.Name == CommunityEventCatalog.Find(booked.Kind).Name ? CommunityEventName(booked.Kind) : booked.Name;
            OverviewLabel(slip, _russian ? $"Если событие состоится, в музей поступит памятная вещь. Нужно участников: {booked.RequiredParticipants}."
                : $"A souvenir enters the register if the event takes place with at least {booked.RequiredParticipants} participants.", 19, Ink);
            RoomLink(slip, $"{MatchDate(booked.EventDate)} · {eventName}", () => OpenArchiveRecord(booked.SchedulingHistoryId))
                .Name = "museum-first-event-record";
            return;
        }

        if (quote.UnavailableReason is null) return;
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
                mount.Programme = true;
                EditorialLabel(slip, _russian ? "Привезти программу вечера" : "Collect an evening programme", 26, Ink);
                OverviewLabel(slip, _russian ? $"Вечер историй · {MatchDate(preview.Date)}. Программа попадёт в музей, если придут хотя бы {preview.Required} участника."
                    : $"Stand story evening · {MatchDate(preview.Date)}. The programme enters the collection if at least {preview.Required} people attend.", 19, Ink);
                RoomLink(slip, _russian ? "Подготовить вечер" : "Plan the evening", () =>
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
                }).Name = "museum-first-event";
                return;
            }
        }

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
