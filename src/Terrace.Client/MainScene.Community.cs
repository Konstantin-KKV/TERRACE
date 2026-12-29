using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private Label _eventTitle, _eventDate, _eventPlace;
    private VBoxContainer _delegatedProgramme;
    private EventId? _programmePlanner;
    private EventId? _programmeRecord;
    private OptionButton _communityKind = null!;
    private OptionButton _communityScale = null!;
    private SpinBox _communityDays = null!;
    private OptionButton _communityFunding = null!;
    private Button _scheduleCommunity = null!;
    private Label _communityConflict = null!;
    private Button _otherCommunityDate = null!;
    private Button _smallerReading = null!;
    private Button _readingBulletin = null!;
    private Label _readingRisk = null!;
    private Button _communityPantry = null!;
    private Label _communityQuote = null!;
    private VBoxContainer _foodCallDesk;
    private Control _driveFields, _driveBookings;
    private Button _driveReturn;
    private EventId? _driveRecord;
    private Control _programmeLedger;
    private Button _showNextMeeting;
    private int _nextMeetingRow;
    private ItemList _communityArchive = null!;
    private Button _communityArtifact = null!;
    private CommunityEventId? _communityEventSelection;
    private ItemList _collectibleArchive = null!;
    private Label _collectibleDescription = null!;
    private Button _collectibleMuseum = null!;
    private Button _planFirstEvent = null!;
    private Control _collectionSection = null!;
    private OptionButton _rankingKind = null!;
    private ItemList _rankingList = null!;
    private VBoxContainer _tierBoard = null!;
    private OptionButton _rankingTier = null!;
    private Label _rankingEvidence = null!;
    private Button _applyTier = null!;
    private string _rankingTarget = string.Empty;
    private Button _rankingSource;
    private Label _rankingSummary;
    private IReadOnlyList<RankingCandidate> _rankingView = Array.Empty<RankingCandidate>();
    private bool _chosenField;
    private PlayerRankingKind RankingRegister => DraftEnum<AchievementField>(_rankingKind) == AchievementField.Football
        ? PlayerRankingKind.FootballSeasons : PlayerRankingKind.TerraceAchievements;

    private void BuildCommunitySections(VBoxContainer right)
    {
        // The programme stays available from a closed bench as well as in the
        // full-page reading desk. Both views use the same event controls.
        var calendar = DocumentSurface(right, "panel_dark", TerraceDesign.Panel, 1, 12, 12);
        var header = Columns(calendar, 10);
        var programmeTitle = EditorialLabel(header, CommunityUi("calendar").ToUpper(UiCulture), 27, TerraceDesign.Text);
        programmeTitle.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont));
        programmeTitle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _showNextMeeting = RoomLink(header, "", GoToProgramme);
        _showNextMeeting.Name = "programme-next";
        _standingLine = BoldLabel(header, "", 18, TerraceDesign.Focus);
        _standingLine.AddThemeFontOverride("font", _figureFont);
        _standingLine.VerticalAlignment = VerticalAlignment.Center;
        _standingLine.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _standingLine.HorizontalAlignment = HorizontalAlignment.Right;
        calendar.Name = "community-planner";
        var layout = Columns(calendar);
        var notice = DocumentSurface(layout, "fanzine", Sheet, .92f);
        _eventTitle = InnerMast(notice, "event-poster", "world_ground_gate",
            BiographyText("Supporters' programme", "Программа объединения"), "", 116);
        _eventDate = BoldLabel(notice, "", 19, Burgundy);
        _eventDate.Name="programme-event-date";
        _eventPlace = OverviewLabel(notice, "", 18, Ink);
        _communityConflict = OverviewLabel(notice, "", 18, Burgundy);
        _communityConflict.Name = "community-date-note";
        _otherCommunityDate = RoomLink(notice,"",() =>
        {
            var date = _simulator.AlternativeCommunityDate(GetSelectedOrganization().Id,
                DraftEnum<CommunityEventKind>(_communityKind),DraftEnum<CommunityEventScale>(_communityScale),CurrentCommunityPreview().Date);
            if (date is { } alternative)
            {
                _communityDays.Value = alternative.DayNumber - _world.CurrentDate.DayNumber;
                _communityDays.GetLineEdit().GrabFocus();
            }
            else ShowCommunityPreview();
        });
        _otherCommunityDate.Name = "community-other-date";
        _smallerReading = RoomLink(notice,"",() =>
        {
            // Change the draft only. The ordinary reserve button still owns payment.
            SetDraftField(_communityScale,CommunityEventScale.Local.ToString());
            ShowCommunityPreview();
            _communityScale.GrabFocus();
        });
        _smallerReading.Name="community-smaller-reading";
        _smallerReading.Visible=false;
        _foodCallDesk=new VBoxContainer { Name="food-call-desk" };
        notice.AddChild(_foodCallDesk);
        _delegatedProgramme = new VBoxContainer { Name = "programme-order-desk", Visible = false };
        notice.AddChild(_delegatedProgramme);
        var counter = DocumentSurface(layout, "receipt", Sheet, 1.35f, 16, 11);
        var controls = new HFlowContainer();
        controls.AddThemeConstantOverride("h_separation", 13);
        controls.AddThemeConstantOverride("v_separation", 7);
        counter.AddChild(controls);
        _driveFields=controls;
        _communityKind = CultureEnum<CommunityEventKind>(controls, CommunityUi("event"), CommunityEventName);
        _communityScale = CultureEnum<CommunityEventScale>(controls, CommunityUi("scale"),
            scale => CommunityUi(scale == CommunityEventScale.Local ? "local" : "open"));
        _communityDays = CultureNumber(controls, CommunityUi("days-ahead"), 1, CommunityEventCatalog.MaximumPlanningDays, 4, ShowCommunityPreview);
        _communityFunding = CultureSelect(controls, CommunityUi("pay-from"));
        _communityKind.ItemSelected += _ => ShowCommunityPreview();
        _communityScale.ItemSelected += _ => ShowCommunityPreview();
        _communityFunding.ItemSelected += _ => ShowCommunityPreview();
        Rule(counter, Burgundy, 1);
        _communityQuote = OverviewLabel(counter, "", 19, Ink);
        _communityQuote.Name="community-forecast";
        _readingRisk = OverviewLabel(counter, "", 18, Burgundy);
        _readingRisk.Name = "programme-filing-risk";
        _readingRisk.Visible = false;
        _readingBulletin=RoomLink(counter,"",() =>
        {
            if (_simulator.ReadingAuthority(GetSelectedOrganization().Id) is {} paper) SeeCivicPaper(paper);
        },false);
        _readingBulletin.Name="community-reading-bulletin";
        var bookings=new HFlowContainer();
        counter.AddChild(bookings);
        _driveBookings=bookings;
        _driveReturn=SeasonLink(counter,BiographyText("Plan another event","К планированию"),"drive-planner",()=>
        {
            _driveRecord=null;
            _programmePlanner = _world.LatestProgrammeOrder(GetSelectedOrganization().Id)?.Minute;
            _programmeRecord = null;
            ShowCommunityPreview();
            FocusIntakeTarget(_communityKind);
        });
        _driveReturn.Visible=false;
        _scheduleCommunity = AddButton(bookings, CommunityUi("schedule"), ScheduleCommunity);
        AddTeamSearch(counter,bookings);
        _scheduleCommunity.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        _communityPantry = RoomLink(counter, BiographyText("Kalinovka food delivery","Продукты для Калиновки"), () =>
        {
            ShowWorkspace(Workspace.World);
            OpenWorldPage(3);
        });
        _communityPantry.Name = "community-pantry";
        _communityPantry.Visible = false;
        _communityDays.Name = "community-programme-days";
        _communityScale.Name = "community-programme-scale";
        _communityKind.Name = "community-programme-kind";
        _communityFunding.Name = "community-programme-payment";
        _scheduleCommunity.Name = "community-reserve";
        PrimaryStyle(_scheduleCommunity);
        var ledger = DocumentSurface(calendar, "panel_dark", TerraceDesign.Panel, 1, 12, 10);
        _programmeLedger = SectionFrame(ledger);
        _programmeLedger.Name = "programme-ledger";
        _communityArchive = NewList(100);
        StyleRegisterIndex(_communityArchive);
        RegisterEndKeys(_communityArchive, first: 1);
        _communityArchive.Name = "community-event-archive";
        _communityArchive.ItemSelected += index => ShowCommunityArchiveEntry((int)index);
        ledger.AddChild(_communityArchive);
        _communityArtifact = RoomLink(ledger, CommunityUi("open-artifact"), OpenCommunityArtifact);
        _communityArtifact.Name = "community-event-artifact";
        // The entire page is rebuilt when the interface language changes.
        _eventCrew = new VBoxContainer { Name = "event-crew" };
        ledger.AddChild(_eventCrew);

        var registers = Columns(right, 9);
        var collection = DocumentSurface(registers, "archive_folder", Sheet, .83f, 15, 13);
        InnerMast(collection, "collectibles-front", "world_station_hall",
            BiographyText("Club archive", "Архив объединения"), CommunityUi("collection"), 114);
        _collectionSection = (Control)collection.GetParent();
        _collectibleArchive = NewList(78);
        StyleRegisterIndex(_collectibleArchive);
        RegisterEndKeys(_collectibleArchive);
        _collectibleArchive.Name = "community-collectibles";
        _collectibleArchive.ItemSelected += index => ShowCollectible((int)index);
        collection.AddChild(_collectibleArchive);
        _collectibleDescription = CultureLabel(collection);
        _collectibleDescription.Name = "community-artifact-note";
        _collectibleMuseum = RoomLink(collection, CommunityUi("open-museum"), OpenSelectedCollectibleInMuseum);
        _collectibleMuseum.Name = "community-museum-link";
        _planFirstEvent = RoomLink(collection, BiographyText("Choose an event", "Выбрать событие"),
            () => FocusIntakeTarget(_communityKind));
        _planFirstEvent.Name = "collection-choose-event";

        var ranks = DocumentSurface(registers, "document", Sheet, 1.45f, 16, 12);
        var boardHead = Columns(ranks, 12);
        var title = EditorialLabel(boardHead, BiographyText("TIER BOARD", "ДОСКА РЕЙТИНГА"), 27, Ink);
        title.AddThemeFontOverride("font", _displayFont);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        title.VerticalAlignment = VerticalAlignment.Center;
        ((Control)ranks.GetParent()).Name = "tier-board";
        _rankingKind = CultureEnum<AchievementField>(boardHead, BiographyText("Field", "Направление"), field => field switch
        {
            AchievementField.OralHistory => BiographyText("Story archive", "Архив историй"),
            AchievementField.Football => BiographyText("Football seasons", "Футбольные сезоны"),
            AchievementField.MutualAid => BiographyText("Mutual aid", "Взаимопомощь"),
            AchievementField.CommunityCup => BiographyText("Supporter cups", "Кубки болельщиков"),
            _ => BiographyText("Banners and displays", "Баннеры и перформансы")
        });
        _rankingKind.Name = "tier-board-kind";
        _rankingKind.FitToLongestItem = true;
        _rankingKind.CustomMinimumSize = new Vector2(225, 0);
        Rule(ranks, Ink, 2);
        _rankingSummary = OverviewLabel(ranks, string.Empty, 18, MutedInk);
        _tierBoard = new VBoxContainer { Name = "tier-board-rows", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        ranks.AddChild(_tierBoard);
        _rankingList = NewList(98);
        _rankingList.Name = "tier-board-entries";
        _rankingList.ItemSelected += index =>
        {
            _rankingTarget = _rankingList.GetItemMetadata((int)index).AsString();
            ShowRankingEntry();
        };
        _rankingKind.ItemSelected += _ =>
        {
            _chosenField = true;
            _rankingTarget = string.Empty;
            RefreshRankings();
        };
        ranks.AddChild(_rankingList);
        _rankingEvidence = CultureLabel(ranks);
        _rankingEvidence.Name = "tier-board-evidence";
        var rankControls = new HFlowContainer();
        ranks.AddChild(rankControls);
        _rankingTier = CultureSelect(rankControls, BiographyText("Our tier", "Наша оценка"));
        _rankingTier.Name = "tier-board-choice";
        Fill(_rankingTier, new[] { (BiographyText("Unranked", "Без оценки"), string.Empty) }.Concat(Enum.GetValues<PlayerTier>().Select(tier => (tier.ToString(), tier.ToString()))), string.Empty);
        _rankingTier.ItemSelected += _ => _applyTier.Disabled = string.IsNullOrEmpty(_rankingTarget);
        _applyTier = AddButton(rankControls, BiographyText("Save tier", "Сохранить оценку"), ApplyPlayerTier);
        _applyTier.Name = "tier-board-save";
        PrimaryStyle(_applyTier);
        _rankingSource = RoomLink(rankControls, BiographyText("Report", "Отчёт"), OpenRankingSource);
        _rankingSource.Name = "tier-board-source";
        WorkshopPages(right, SectionFrame(calendar), SectionFrame(ranks));
    }

    private Label _standingLine;

    private CommunityEventPreview CurrentCommunityPreview()
    {
        var days = Math.Min((int)_communityDays.Value, DateOnly.MaxValue.DayNumber - _world.CurrentDate.DayNumber);
        return _simulator.PreviewCommunityEvent(GetSelectedOrganization().Id, DraftEnum<CommunityEventKind>(_communityKind),
            DraftEnum<CommunityEventScale>(_communityScale), _world.CurrentDate.AddDays(days));
    }

    private void ShowCommunityPreview()
    {
        if (_communityQuote is null) return;
        var preview = CurrentCommunityPreview();
        var selection = DraftField(_communityFunding);
        Fill(_communityFunding, preview.Funding.Select(option => (
            option.FundId is null ? CommunityUi("ordinary-cash") : BiographyText(option.Label,
                CommunityAccountLabel(option.FundId.Value)),
            option.FundId?.Value.ToString() ?? string.Empty)), selection);
        EnsureDraftSelection(_communityFunding);
        var paidFrom = DraftField(_communityFunding);
        var funding = preview.Funding.Single(option => (option.FundId?.Value.ToString() ?? string.Empty) == paidFrom);
        var description = _russian ? CommunityUi($"description-{preview.Template.Kind}") : preview.Template.Description;
        var impact = CommunityImpact(preview.Template.Kind, preview.EstimatedImpact);
        var bookedTeam=_world.CommunityEvents.Exists(e=>e.OrganizationId==GetSelectedOrganization().Id &&
            e.Team!=null && e.Outcome==null && e.EventDate==preview.Date && e.Kind==preview.Template.Kind);
        _eventTitle.Text = preview.Template.Kind==CommunityEventKind.Tournament
            ? BiographyText("Five-a-side cup","Кубок по мини-футболу") : CommunityEventName(preview.Template.Kind);
        _eventDate.Text = LongDate(preview.Date);
        _eventPlace.Text = FiledPlace(preview.Venue);
        _communityQuote.Text = description + "\n" + BiographyText("Cost", "Цена") + "   " + Money(preview.Cost)
            + "     /     " + BiographyText("Expected / required", "Ожидается / нужно") + $"   {preview.ExpectedParticipants} / {preview.Required}"
            + "\n" + (bookedTeam ? BiographyText("Before volunteer work","Без вклада волонтёров") :
                BiographyText("Projection", "Прогноз")) + "   ·   " + impact;
        if(preview.Voices is { } voices)
        {
            var project=CommunityEventName(voices.Learned);
            _communityQuote.Text+="\n"+CharacterName(voices.Regular)+BiographyText(" · three readings. "," · три вечера историй. ")+
                CharacterName(voices.NewHost)+BiographyText(" would lead "," хочет вести «")+project+BiographyText(".","».");
            _communityQuote.Text+="\n"+BiographyText("Lead here · ","Здесь ведёт · ")+CharacterName(voices.Lead(preview.Template.Kind))+
                BiographyText(" · trust +2 if both take part"," · доверие +2 при участии обоих");
        }
        if (preview.Lineage is { } link)
            _communityQuote.Text += "\n" + StoryContinuity(link);
        if(preview.Collection is { } sheet)
            _communityQuote.Text+="\n"+CollectionLine(sheet);
        if(preview.SortingBoots)
            _communityQuote.Text+=BiographyText("\nBoth sorters expected · two pairs for the next cup. Parcel count unchanged.",
                "\nЖдём обоих помощников · две пары бутс к турниру. Число наборов прежнее.");
        else if(preview.PairsLent>0)
            _communityQuote.Text+=BiographyText("\nBoots for first-time players · +","\nБутсы для дебютантов · +")+
                preview.PairsLent+BiographyText(" · projected place "," · прогноз места ")+preview.ExpectedPlace+" / 4";
        else if(preview.PassingBonus>0)
            _communityQuote.Text+=BiographyText("\nPassing drill · both speakers and editor · +","\nПасы · оба автора и редактор · +")+
                preview.PassingBonus+BiographyText(" · projected place "," · прогноз места ")+preview.ExpectedPlace+" / 4";
        else if(preview.RotationBonus>0)
            _communityQuote.Text+=BiographyText("\nIncludes the rotation if both authors play · +","\nВключён план замен при явке обоих авторов · +")+
                preview.RotationBonus+BiographyText(" · projected place "," · прогноз места ")+preview.ExpectedPlace+" / 4";
        else if(preview.ParcelsFromList>0)
            _communityQuote.Text+=BiographyText("\nExtra parcels if both sorters attend · ",
                "\nДополнительные наборы при явке обоих составителей · ")+preview.ParcelsFromList;
        else if(preview.Edition==OralEdition.SeparateSlips)
            _communityQuote.Text+=BiographyText("\nIndividual readings by speakers present · ",
                "\nОтдельные чтения по числу собеседников в зале · ")+preview.StoriesFromInterviews;
        else if(preview.StoriesFromInterviews>0)
            _communityQuote.Text+=BiographyText("\nIncludes joint readings if both speakers attend · ",
                "\nВ том числе от совместных чтений при явке обоих · ")+preview.StoriesFromInterviews;
        var owner=GetSelectedOrganization().Id;
        _readingRisk.Visible = _readingBulletin.Visible = false;
        if(preview.Template.Kind==CommunityEventKind.Culture && DraftEnum<CommunityEventScale>(_communityScale)==CommunityEventScale.Open &&
           _simulator.ReadingAuthority(owner) is {} notice)
        {
            _readingBulletin.Visible=true;
            _readingBulletin.Text=BiographyText("Filing rules · ","Сроки подачи · ")+MatchDate(notice.On)+" →";
            _readingBulletin.AccessibilityName=_readingBulletin.Text;
            _communityQuote.Text+="\n"+ReadingNotice(notice);
        }
        _delegatedProgramme.Visible = false;
        var reason = funding.UnavailableReason;
        if (reason==null && _simulator.IsPlayerControlled(owner))
            foreach (var review in _world.StandDebates)
            {
                if (review.Owner!=owner && review.Other!=owner) continue;
                var session = review.Latest();
                if (!session.Reviewing() || session.Due!=preview.Date) continue;
                var partner = review.Owner==owner ? review.Other : review.Owner;
                _communityQuote.Text += BiographyText("\nByline review with ","\nСверка подписи с группой ")+OrganizationName(partner)
                    + BiographyText(" · This booking takes our delegate off the review. Pick another day to keep both commitments.",
                        " · После оплаты наш представитель пропустит сверку. Можно выбрать другой день и сохранить обе встречи.");
            }
        if (reason==null && _world.DueAsVisitor(owner,preview.Date) is { } booked)
            _communityQuote.Text+=BiographyText("\nCup with ","\nКубок с группой ")+OrganizationName(booked.Owner)+
                BiographyText(" · This booking will empty both places and suspend new cup entries for 28 days. Choose another date to keep them.",
                    " · Если оплатить эту дату, оба места пропадут. Новые заявки на кубок закроются на 28 дней. Выберите другой день, чтобы сохранить места.");
        _driveReturn.Visible=false;
        _driveFields.Visible=_driveBookings.Visible=true;
        _otherCommunityDate.Visible = false;
        if (reason != null)
        {
            var scale = DraftEnum<CommunityEventScale>(_communityScale);
            var first = _simulator.CommunityLeadDays(owner,preview.Template.Kind,scale);
            var days = preview.Date.DayNumber - _world.CurrentDate.DayNumber;
            var alternative = _simulator.AlternativeCommunityDate(owner,preview.Template.Kind,scale,preview.Date);
            if (alternative is { } day)
            {
                _otherCommunityDate.Text = BiographyText("Try ","Проверить дату · ") + LongDate(day);
                _otherCommunityDate.AccessibilityName = _otherCommunityDate.Text;
                _otherCommunityDate.Visible = true;
            }
            if (_russian)
                reason = (!_simulator.IsPlayerControlled(owner),days<first,reason) switch
                {
                    (true,_,_) => "Планировать может только ваша группа.",
                    (_,true,_) => $"На подготовку нужно дней · {first}.",
                    (_,_,var message) when message.StartsWith("This event needs ",StringComparison.Ordinal) && funding.FundId!=null
                        => "В целевом фонде не хватает денег.",
                    (_,_,var message) when message.StartsWith("This event needs ",StringComparison.Ordinal)
                        => $"В кассе не хватает {Money(preview.Cost-GetSelectedOrganization().Cash)}.",
                    (_,_,var message) when message.StartsWith("Too little ",StringComparison.Ordinal)
                        => "В целевом фонде не хватает денег.",
                    _ => ProjectProblem(reason)
                };
        }
        if (preview.Template.Kind==CommunityEventKind.Charity && _simulator.IsPlayerControlled(owner))
        {
            ShowFoodCall(owner,preview.Date);
            if (_world.FoodCalls.FindLast(c=>c.Owner==owner) is {} receipt && receipt.Record==_driveRecord)
            {
                ShowDriveReceipt(receipt);
                return;
            }
            if (_world.FoodCalls.FindLast(c=>c.Owner==owner) is { Answer:null })
            {
                reason=BiographyText("Pledges close tomorrow. No payment today.","Завтра сверка взносов. Сегодня платить не нужно.");
                _otherCommunityDate.Visible=false;
            }
        }
        else _foodCallDesk.Visible=false;
        if (funding.UnavailableReason==CupRuling.CalendarReason && _world.CupHold(owner) is { } held)
            reason=BiographyText("New cup entries resume ","Новые заявки на кубок с ")+MatchDate(held.Ruling.Ends())+
                BiographyText(" · Review in Relationships / "," · Пересмотр в разделе «Отношения» / ")+OrganizationName(held.Owner);
        _smallerReading.Visible=false;
        if (ShowProgrammeOrder(owner, preview, funding.FundId == null && reason == null)) return;
        _communityConflict.Text = reason ?? "";
        _communityConflict.Visible = reason != null;
        if (reason == null && preview.Template.Kind == CommunityEventKind.Culture &&
            DraftEnum<CommunityEventScale>(_communityScale) == CommunityEventScale.Open &&
            preview.ExpectedParticipants < preview.Required)
        {
            _communityConflict.Visible=true;
            _communityConflict.Text=BiographyText("If turnout stays this low, you pay but collect no stories.",
                "При такой явке деньги спишутся, а историй в архиве не прибавится.");
            var small=_simulator.PreviewCommunityEvent(owner,preview.Template.Kind,CommunityEventScale.Local,preview.Date);
            if (small.ExpectedParticipants >= small.Required &&
                small.Funding.Any(option=>option.FundId==funding.FundId && option.UnavailableReason==null))
            {
                _smallerReading.Text=BiographyText("Same day, local · ","В тот же день для своих · ")+Money(small.Cost)+" →";
                _smallerReading.AccessibilityName=_smallerReading.Text;
                _smallerReading.Visible=true;
            }
        }
        SetAvailability(_scheduleCommunity,reason);
        ResetTeamQuote();
        _teamSearch.Visible=_simulator.IsPlayerControlled(owner) && !(preview.Template.Kind==CommunityEventKind.Charity &&
            _world.FoodCalls.FindLast(c=>c.Owner==owner) is {Answer:null});
        _communityPantry.Visible=false;
        if (preview.Template.Kind==CommunityEventKind.Charity && _simulator.IsPlayerControlled(owner))
        {
            var delivery=_world.Pantry;
            if (delivery!=null && delivery.Organizer==owner)
            {
                _communityPantry.Text=PantryTitle(delivery.Delivery==null ? DepotPantry.Booked : DepotPantry.Delivered)+
                    "   /   "+MatchDate(delivery.Monday)+"  →";
                _communityPantry.Visible=true;
            }
            else if (_simulator.PreviewPantry(owner) is { } option)
            {
                _communityPantry.Text=BiographyText("Supply the Kalinovka pantry","Продукты для Калиновки")+
                    "   /   "+Money(DepotPantry.Cost)+"   /   "+MatchDate(option.Order.Monday)+"  →";
                _communityPantry.Visible=true;
            }
        }
    }

    private string ProgrammeReply(ProgrammeOrder order)
    {
        if (order.Answer?.Booking is { } id && _world.CommunityEvents.Find(e => e.Id == id) is { } booked)
        {
            var scope = booked.Scale == CommunityEventScale.Open ? BiographyText("Open", "Открытая встреча")
                : BiographyText("Local", "Местная встреча");
            var delivered = booked.Outcome is { } outcome ? outcome.Result == CommunityEventResult.Completed
                ? CommunityImpact(booked.Kind, outcome.Impact) : BiographyText("Short of volunteers", "Не хватило людей")
                : BiographyText("Booked", "Оплачено");
            return $"{scope} · {Money(booked.Cost)} · {delivered}";
        }
        return order.Answer?.Reply switch
        {
            BookingReply.OfficeChanged => BiographyText("Mandate ended · no payment", "Полномочия отозваны · без оплаты"),
            BookingReply.Unavailable => BiographyText("Volunteer unavailable · no payment", "Исполнитель недоступен · без оплаты"),
            BookingReply.TooLate when order.Reserve == null && !order.AllowLocal && _world.MissedReadingDeadline(order)!=null
                => BiographyText("Filing closed · no payment", "Срок подачи истёк · без оплаты"),
            BookingReply.TooLate => BiographyText("Date no longer available · no payment", "Дата занята · без оплаты"),
            BookingReply.NoCrew => BiographyText("Too few volunteers · no payment", "Не хватило людей · без оплаты"),
            BookingReply.Unfunded => BiographyText("Over budget · no payment", "Не хватило средств · без оплаты"),
            _ => BiographyText("Reply tomorrow · ceiling ", "Ответ завтра · лимит ") + Money(order.Limit) +
                 (order.Reserve != null ? BiographyText(" · open reading", " · открытая встреча") :
                     order.AllowLocal ? BiographyText(" · local allowed", " · можно уменьшить") : BiographyText(" · exact", " · строго по заявке"))
        };
    }

    // The personnel book is an internal view of the group's own receipts.
    // For an older spending instruction use the dates visible when it was signed.
    private void BookingHistory(Container parent,OrganizationId group,CharacterId person,
        DateOnly day,BookingReferences proof,string prefix)
    {
        if (!_simulator.IsPlayerControlled(group)) return;
        var rows=BookingReferences.Credits(_world,group,person,day).OrderByDescending(c=>c.On).ToArray();
        if (rows.Length==0) return;
        int Count(ServiceField field)=>rows.Count(c=>c.Field==field);
        string Field(ServiceField field)=>field switch
        {
            ServiceField.Art=>BiographyText("Art and photography","Оформление и фото"),
            ServiceField.Coordination=>BiographyText("Coordination","Организация"),
            ServiceField.Reliability=>BiographyText("Delivered shifts","Выполнено смен"),
            ServiceField.Absent=>BiographyText("Missed shifts","Пропущено смен"),
            ServiceField.Aid=>BiographyText("Food drives","Раздачи"),
            _=>BiographyText("Cups played","Участие в кубках")
        };
        var book=new FoldableContainer { Name=prefix+"-book",Folded=true,
            Title=proof!=null ? BiographyText("Booking references · two shifts and a visit","Основание поручения · две смены и участие")
                : BiographyText("Project record · last 365 days","Работа в группе · 365 дней") };
        parent.AddChild(book);
        var page=new VBoxContainer();
        book.AddChild(page);
        var counts=string.Join("    /    ",new[]{ServiceField.Art,ServiceField.Coordination,ServiceField.Aid,ServiceField.Sport,
            ServiceField.Reliability,ServiceField.Absent}.Select(f=>Field(f)+" "+Count(f)));
        var text=OverviewLabel(page,CharacterName(person)+"   ·   "+MatchDate(day)+"\n"+counts,16,Ink);
        text.Name=prefix+"-balance";
        foreach (var field in Enum.GetValues<ServiceField>()) text.SetMeta(field.ToString(),Count(field));
        if (proof!=null)
        {
            OverviewLabel(page,BiographyText("Two coordination shifts at least a week apart and attendance at this kind of event. Permission covers one booking.",
                "Две организаторские смены с перерывом от недели и участие в таком же мероприятии. Доверено оформить одну бронь."),16,Ink);
            var file=Columns(page,8);
            int i=0;
            foreach (var id in new[]{proof.First,proof.Last,proof.Practice})
            {
                string label=i<2 ? BiographyText("Shift","Смена") : BiographyText("Attendance","Участие");
                var record=_world.History.First(h=>h.Id==id);
                var button=RoomLink(file,label+" · "+OverviewDate(record.Date),()=>OpenArchiveRecord(id));
                button.Name=prefix+"-proof-"+i++;
                button.SetMeta("source",id.Value.ToString("N"));
            }
        }
        var receipts=rows.GroupBy(c=>c.Record).ToList();
        var line=Columns(page,8);
        var list=new OptionButton{Name=prefix+"-work",FitToLongestItem=false,ClipText=true,
            SizeFlagsHorizontal=SizeFlags.ExpandFill};
        line.AddChild(list);
        foreach (var groupBySource in receipts)
            list.AddItem(OverviewDate(groupBySource.First().On)+" · "+
                string.Join(" / ",groupBySource.Select(c=>Field(c.Field))));
        RoomLink(line,BiographyText("Open record","К записи"),()=>OpenArchiveRecord(receipts[list.Selected].Key)).Name=prefix+"-paper";
    }

    private bool ShowProgrammeOrder(OrganizationId owner, CommunityEventPreview preview, bool ordinary)
    {
        var desk = _delegatedProgramme;
        ClearChildren(desk);
        if (!_simulator.IsPlayerControlled(owner)) return false;
        var last = _world.LatestProgrammeOrder(owner);
        if (last != null)
        {
            desk.Visible = true;
            if (_programmeRecord == last.Minute || _programmePlanner != last.Minute &&
                _world.CurrentDate.DayNumber - last.ProgrammeDay().DayNumber <= 1)
            {
                _driveFields.Visible = _driveBookings.Visible = _foodCallDesk.Visible = false;
                _driveReturn.Visible = true;
                _communityConflict.Visible = _otherCommunityDate.Visible = _communityPantry.Visible = false;
                _readingBulletin.Visible = false;
                ResetTeamQuote();
                _eventTitle.Text = CommunityEventName(last.Kind);
                _eventDate.Text = LongDate(last.ProgrammeDay());
                var actual = _world.CommunityEvents.Find(e => e.Id == last.Answer?.Booking);
                _eventPlace.Text = actual != null ? FiledPlace(actual.Venue) :
                    BiographyText("No confirmed booking", "Бронь не оформлена");
                OverviewLabel(desk, CharacterName(last.Worker) + "   /   " + ProgrammeReply(last), 18, Burgundy)
                    .Name = "programme-answer";
                if (_world.MissedReadingDeadline(last) is {} paper)
                {
                    int days = paper.ReadingDays();
                    var line = BiographyText($"Open readings now need {days} days’ notice. ", $"Теперь заявку подают за {days} дн. ") +
                        (last.Answer?.Reply == BookingReply.Moved
                            ? MatchDate(last.Day) + " → " + MatchDate(last.ProgrammeDay())
                            : BiographyText("Open reading unavailable on ", "Открытый вечер уже нельзя оформить на ") + MatchDate(last.Day));
                    OverviewLabel(desk, line, 17, Ink).Name = "programme-filing-result";
                    RoomLink(desk, BiographyText("Filing rules · ","Сроки подачи · ") + MatchDate(paper.On) + " →",
                        () => SeeCivicPaper(paper)).Name = "programme-ruling";
                }
                else if (last.Reserve is {} second)
                {
                    string label = last.Answer == null
                        ? BiographyText("Only if filing closes early · ", "Только если срок истечёт · ")
                        : BiographyText("Reserve date unused · ", "Запасная дата не понадобилась · ");
                    OverviewLabel(desk, label + MatchDate(second.Day), 17, Ink).Name = "programme-filing-result";
                }
                BookingHistory(desk,owner,last.Worker,last.Issued,last.References,"filed");
                _communityQuote.Text = BiographyText("Booking authority · 1h · ", "Поручение · 1 ч · ") +
                    CharacterName(last.Chair) + " → " + CharacterName(last.Worker) + "\n" +
                    MatchDate(last.Issued) + "   /   " + BiographyText("Ceiling ", "Лимит ") + Money(last.Limit) +
                    (last.Reserve != null ? BiographyText(" · open, one reserve date", " · открытая встреча, одна запасная дата") :
                        last.AllowLocal ? BiographyText(" · local allowed", " · можно уменьшить") :
                        BiographyText(" · exact scale", " · строго по заявке"));
                if (actual != null)
                    _communityQuote.Text += "\n" + BiographyText("Paid from ordinary cash · ", "Из кассы оплачено · ") +
                        MatchDate(actual.ScheduledOn) + "   /   " + Money(actual.Cost);
                return true;
            }
            RoomLink(desk, BiographyText("Last instruction · ", "Последнее поручение · ") + OverviewDate(last.ProgrammeDay()), () =>
            {
                _programmeRecord = last.Minute;
                ShowCommunityPreview();
            }).Name = "programme-record";
            if (last.Answer == null) return false;
        }
        if (!ordinary) return false;
        var scale = DraftEnum<CommunityEventScale>(_communityScale);
        var offers = _simulator.ProgrammeOffers(owner, preview.Template.Kind, scale, preview.Date);
        if (offers.Count == 0) return false;
        desk.Visible = true;
        var chosen = new OptionButton { Name = "programme-volunteer", FitToLongestItem = false, ClipText = true };
        foreach (var request in offers) chosen.AddItem(CharacterName(request.Order.Worker));
        OverviewLabel(desk, BiographyText("Tomorrow · 1h to book · ordinary cash up to ",
            "Завтра · 1 ч на бронь · из кассы до ") + Money(preview.Cost), 18, Ink).Name = "programme-authority";
        desk.AddChild(chosen);
        var history=new VBoxContainer();
        desk.AddChild(history);
        void Explain()
        {
            ClearChildren(history);
            var proposed=offers[chosen.Selected].Order;
            BookingHistory(history,owner,proposed.Worker,proposed.Issued,proposed.References,"proposed");
        }
        chosen.ItemSelected+=_=>Explain();
        Explain();
        var links = new HFlowContainer();
        desk.AddChild(links);
        void Ask(bool local, ReadingReserve reserve = null)
        {
            var proposal = offers[chosen.Selected];
            RunCultureAction(() =>
            {
                var job = _simulator.DelegateProgramme(proposal,local,reserve);
                _programmeRecord = job.Minute;
                return CharacterName(job.Worker) + " · " + ProgrammeReply(job);
            });
        }
        RoomLink(links, BiographyText("Delegate as shown", "Поручить по заявке"), () => Ask(false))
            .Name = "programme-delegate";
        if (scale == CommunityEventScale.Open)
            RoomLink(links, BiographyText("Delegate with local fallback", "Поручить с правом уменьшить"), () => Ask(true))
                .Name = "programme-smaller";
        if (_world.ReadingAtRisk(offers[0].Order) != null)
        {
            int remaining = preview.Date.DayNumber - _world.CurrentDate.DayNumber - 1;
            _readingRisk.Visible = true;
            _readingRisk.Text = BiographyText(
                $"Tomorrow’s review could require up to {NationalInstitutionalProfile.LongestReading} days’ notice. You’ll have {remaining}. Pay today to keep the date.",
                $"Завтра срок подачи могут увеличить до {NationalInstitutionalProfile.LongestReading} дн. Останется {remaining}. Оплата сегодня закрепит дату.");
            var fallback = new VBoxContainer();
            desk.AddChild(fallback);
            void Later()
            {
                ClearChildren(fallback);
                if (_simulator.ProgrammeReserve(offers[chosen.Selected]) is not {} second) return;
                RoomLink(fallback, BiographyText("If filing closes, move to ", "Если срок истечёт, перенести на ") +
                    MatchDate(second.Day), () => Ask(false,second)).Name = "programme-reserve";
            }
            chosen.ItemSelected += _ => Later();
            Later();
        }
        return false;
    }

    private string CommunityAccountLabel(RestrictedFundId id)
    {
        var fund=_world.RestrictedFunds.Single(f=>f.Id==id);
        return (fund.PurposeId==DepotPantry.Appeal ? "Только продукты · " : "Целевой фонд · ")+Money(fund.Balance);
    }

    private void ScheduleCommunity() => RunCultureAction(() =>
    {
        var preview = CurrentCommunityPreview();
        var fund = Guid.TryParse(DraftField(_communityFunding), out var id) ? new RestrictedFundId(id) : (RestrictedFundId?)null;
        _simulator.Execute(new ScheduleCommunityEventCommand(GetSelectedOrganization().Id, preview.Template.Kind,
            DraftEnum<CommunityEventScale>(_communityScale), preview.Date, fund));
        return CommunityUi("scheduled", CommunityEventName(preview.Template.Kind), MatchDate(preview.Date));
    });

    private void RefreshCommunitySections()
    {
        var organizationId = GetSelectedOrganization().Id;
        ShowCommunityPreview();
        _communityArchive.Clear();
        _standingLine.Text = CommunityUi("standing", _simulator.CommunityStanding(organizationId));
        var events = _simulator.CommunityEventsOf(organizationId).ToDictionary(e=>e.Id);
        var held=events.Values.Where(e=>e.Outcome?.Result==CommunityEventResult.Completed).ToArray();
        int cups=held.Count(e=>e.Kind==CommunityEventKind.Tournament);
        int designs=held.Count(e=>e.Kind==CommunityEventKind.Culture &&
            e.Team?.Jobs.Any(j=>e.Outcome.Participants.Contains(j.Worker))==true);
        int shifts=held.Count(e=>e.Team!=null && e.Team.Jobs.All(j=>e.Outcome.Participants.Contains(j.Worker)));
        _communityArchive.AddItem(BiographyText(
            $"Cups · {cups}    /    Art and photo dates · {designs}    /    Full crews · {shifts}",
            $"Турниры · {cups}    /    Оформление и фото · {designs}    /    Все на смене · {shifts}"));
        _communityArchive.SetItemSelectable(0, false);
        var selected = 1;
        var next = events.Values.Where(e => e.Outcome == null).MinBy(e => e.EventDate);
        _nextMeetingRow = 0;
        _showNextMeeting.Visible = events.Count != 0;
        _showNextMeeting.Text = next == null
            ? BiographyText("Past events", "Прошедшие события") + " · " + events.Count + "  ↓"
            : BiographyText("Next event", "Ближайшее событие") + " · " + OverviewDate(next.EventDate) + "  ↓";
        foreach (var item in events.Values.OrderByDescending(item => item.EventDate))
        {
            var status = item.Outcome is { } outcome
                ? $"{CommunityUi(outcome.Result == CommunityEventResult.Completed ? "completed" : "understaffed")} | {CommunityImpact(item.Kind, outcome.Impact)}"
                    + (outcome.TournamentPlace is { } place ? CommunityUi("place", place) : string.Empty)
                    + (outcome.TraditionHistoryId is not null ? CommunityUi("tradition") : string.Empty)
                : CommunityUi("booked", item.RequiredParticipants);
            var name = item.Name == CommunityEventCatalog.Find(item.Kind).Name ? CommunityEventName(item.Kind) : item.Name;
            var entry = $"{MatchDate(item.EventDate)}   /   {name}   ·   {status}";
            // Keep the result ahead of custom titles that might exceed the register width.
            var result = item.Outcome switch
            {
                null => BiographyText($"Need {item.RequiredParticipants}", $"Нужно {item.RequiredParticipants} чел."),
                { Result: not CommunityEventResult.Completed } => CommunityUi("understaffed"),
                { TournamentPlace: { } rank } => BiographyText($"Place {rank}/4", $"Место {rank} из 4"),
                { TraditionHistoryId: not null } => BiographyText("New tradition", "Стало традицией"),
                var done => CommunityImpact(item.Kind, done.Impact)
            };
            var row = _communityArchive.AddItem($"{MatchDate(item.EventDate)}   /   {result}   ·   {name}");
            _communityArchive.SetItemTooltip(row, entry);
            if (next?.Id == item.Id) _nextMeetingRow = row;
            _communityArchive.SetItemMetadata(row, item.Id.Value.ToString());
            if (item.Id == _communityEventSelection) selected = row;
        }
        _programmeLedger.Visible = _communityArchive.Visible = _communityArchive.ItemCount > 1;
        if (_communityArchive.Visible) _communityArchive.Select(selected);
        ShowCommunityArchiveEntry(selected);

        _collectibleArchive.Clear();
        foreach (var item in _simulator.CollectiblesOf(organizationId).OrderByDescending(item => item.AcquiredOn))
        {
            events.TryGetValue(item.SourceEventId,out var source);
            var index = _collectibleArchive.AddItem($"{CollectibleTitle(item,source)} | {MatchDate(item.AcquiredOn)}");
            _collectibleArchive.SetItemMetadata(index, item.Id.Value.ToString());
        }
        _collectibleArchive.Visible = _collectibleArchive.ItemCount > 0;
        _planFirstEvent.Visible = _collectibleArchive.ItemCount == 0;
        if (_collectibleArchive.ItemCount == 0)
        {
            _collectibleDescription.Text = CommunityUi("no-artifacts");
            _collectibleMuseum.Hide();
        }
        else
        {
            _collectibleArchive.Select(0);
            ShowCollectible(0);
        }
        if (_reading == _workshopBook && _readingKey == "programme") FitProgramme();
        RefreshRankings();
    }

    private async void GoToProgramme()
    {
        if (!_communityArchive.IsVisibleInTree()) return;
        if (_nextMeetingRow > 0)
        {
            _communityArchive.Select(_nextMeetingRow);
            ShowCommunityArchiveEntry(_nextMeetingRow);
        }
        var events = _communityArchive;
        events.EnsureCurrentIsVisible();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!IsInstanceValid(events) || !events.IsVisibleInTree() || events != _communityArchive) return;
        if (_nextMeetingRow > 0 && _eventCrew.FindChild("crew-role", true, false) is OptionButton role)
            role.GrabFocus();
        else
        {
            events.GrabFocus();
            _campaignScroll.EnsureControlVisible(_programmeLedger.Size.Y <= _campaignScroll.Size.Y
                ? _programmeLedger : events);
        }
    }

    private string StoryContinuity(StoryLineage link)
    {
        string NameOf(CharacterId? id) => id is { } actor ? _world.Characters[actor].Name : "";
        var text = link.Stage switch
        {
            StoryStage.HandedOn => BiographyText("Two generations", "Два поколения") + " · " +
                NameOf(link.Witness) + " → " + NameOf(link.Successor),
            StoryStage.Fading => BiographyText("More than two years since the last reading", "Перерыв больше двух лет"),
            StoryStage.Dormant => BiographyText("First gathering after a long break", "Первая встреча после долгого перерыва"),
            StoryStage.NewAudience => BiographyText("No one from the last reading", "Никого с прошлого вечера"),
            StoryStage.Rebuilding => BiographyText("The circle is meeting again", "Собираем круг заново"),
            _ => BiographyText("Returning reader", "С прошлого вечера") + " · " + NameOf(link.Witness)
        };
        return text + BiographyText(" · stories +", " · историй +") + link.Stories;
    }

    private void ShowCommunityArchiveEntry(int row)
    {
        _communityEventSelection = row > 0 && row < _communityArchive.ItemCount
            && Guid.TryParse(_communityArchive.GetItemMetadata(row).AsString(), out var id) ? new CommunityEventId(id) : null;
        _communityArtifact.Visible = SelectedCommunityArtifact() is not null;
        DrawEventCrew(_communityEventSelection);
    }

    private CollectibleId? SelectedCommunityArtifact() => _communityEventSelection is { } selected
        ? _simulator.CommunityEventsOf(GetSelectedOrganization().Id).SingleOrDefault(item => item.Id == selected)?.Outcome?.CollectibleId
        : null;

    private async void OpenCommunityArtifact()
    {
        if (SelectedCommunityArtifact() is not { } id) return;
        for (var index = 0; index < _collectibleArchive.ItemCount; index++)
        {
            if (_collectibleArchive.GetItemMetadata(index).AsString() != id.Value.ToString()) continue;
            _collectibleArchive.Select(index);
            _collectibleArchive.EnsureCurrentIsVisible();
            ShowCollectible(index);
            _collectibleArchive.GrabFocus();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (IsInsideTree() && _collectionSection.IsVisibleInTree())
                _campaignScroll.EnsureControlVisible(_collectionSection);
            return;
        }
    }

    private string CollectibleTitle(SupporterCollectible item,CommunityEvent source)
    {
        // Do not translate player titles or imported names by a loose text match.
        var name = item.Name;
        if (_russian && source?.Outcome?.CollectibleId == item.Id
            && item.Name == CommunityEventCatalog.Find(source.Kind).CollectibleName)
            name = source.Kind switch
            {
                CommunityEventKind.Culture => "Программа вечера историй",
                CommunityEventKind.Charity => "Благодарность за сбор продуктов",
                CommunityEventKind.Tournament => "Значок турнира",
                _ => item.Name
            };
        return name;
    }

    private string CollectibleNote(SupporterCollectible item,CommunityEvent source,string title)
    {
        string note = item.Description;
        if (_russian && source?.Outcome is { } result)
        {
            var template = CommunityEventCatalog.Find(source.Kind);
            var generated = $"{template.CollectibleName}, from {source.Name} in {source.Locality} on {result.Date:yyyy-MM-dd}. {result.Impact} {template.ImpactLabel}."
                + (result.TournamentPlace is { } rank ? $" Tournament place {rank} of four." : string.Empty);
            if (note == generated)
            {
                note = $"{title} · {AtlasCityLabel(source.Locality)} · {MatchDate(result.Date)}. {CommunityImpact(source.Kind, result.Impact)}"
                    + (result.TournamentPlace is { } place ? CommunityUi("place", place) : string.Empty) + ".";
            }
        }
        if(source?.Outcome is { } turnout && _simulator.AnniversaryDisplay(source) is { } edition &&
            edition.Presented(turnout))
            note+="\n"+EditionKind(edition.Medium)+"   /   "+EditionCaption(edition);
        if(source!=null && _world.History.FirstOrDefault(e=>e.Type is ProgrammeReturn.Met or ProgrammeReturn.Missed &&
            e.RelatedEntityIds.ElementAt(1)==source.Id.Value) is { } feedback) note+="\n"+ProgrammeFeedback(feedback);
        return note;
    }

    private string ProgrammeFeedback(HistoricalEvent e)
    {
        var lead=CharacterName(new CharacterId(e.RelatedEntityIds.ElementAt(3)));
        var partner=CharacterName(new CharacterId(e.RelatedEntityIds.ElementAt(4)));
        return e.Type switch
        {
            ProgrammeReturn.Met=>partner+BiographyText(" backed "," поддерживает · ")+lead+BiographyText(" · trust +2"," · доверие +2"),
            ProgrammeReturn.Missed=>BiographyText("The pair could not lead together. Trust unchanged.","Вдвоём провести встречу не удалось. Доверие без изменений."),
            _=>BiographyText("Lead · ","Ведёт · ")+lead+BiographyText("   /   Partner · ","   /   Помогает · ")+partner
        };
    }

    private void ShowCollectible(int index)
    {
        var organizationId = GetSelectedOrganization().Id;
        var id = Guid.Parse(_collectibleArchive.GetItemMetadata(index).AsString());
        var item = _simulator.CollectiblesOf(organizationId).SingleOrDefault(asset => asset.Id.Value == id);
        var source = item is null ? null : _simulator.CommunityEventsOf(organizationId).SingleOrDefault(record => record.Id == item.SourceEventId);
        var title = source != null && source.Name == CommunityEventCatalog.Find(source.Kind).Name
            ? CommunityEventName(source.Kind) : source?.Name;
        _collectibleDescription.Text = source is null ? item?.Description ?? string.Empty
            : CommunityUi("artifact-source", CollectibleNote(item,source,title), title, FiledPlace(source.Venue), MatchDate(source.EventDate));
        _collectibleMuseum.Visible = item is not null;
    }

    private void OpenSelectedCollectibleInMuseum()
    {
        var selected = _collectibleArchive.GetSelectedItems();
        if (selected.Length == 1 && Guid.TryParse(_collectibleArchive.GetItemMetadata(selected[0]).AsString(), out var id))
            OpenMuseumCollectible(new CollectibleId(id));
    }

    private string CommunityUi(string key, params object[] args) => LocalText(CommunityText, key, args);

    private string CommunityEventName(CommunityEventKind kind) =>
        _russian ? CommunityUi($"event-{kind}") : CommunityEventCatalog.Find(kind).Name;

    private string CommunityImpact(CommunityEventKind kind, int amount) =>
        _russian ? CommunityUi($"impact-{kind}", amount) : $"{amount} {CommunityEventCatalog.Find(kind).ImpactLabel}";

    private static readonly IReadOnlyDictionary<string, (string English, string Russian)> CommunityText =
        new Dictionary<string, (string English, string Russian)>(StringComparer.Ordinal)
        {
            ["calendar"] = ("Supporter community events", "События болельщиков"),
            ["event"] = ("Event", "Событие"),
            ["scale"] = ("Scale", "Масштаб"),
            ["local"] = ("Local", "Для своей группы"),
            ["open"] = ("Open to the wider stand", "Для всей трибуны"),
            ["days-ahead"] = ("Days ahead", "Через сколько дней"),
            ["pay-from"] = ("Pay from", "Источник оплаты"),
            ["ordinary-cash"] = ("Ordinary cash", "Общая касса"),
            ["schedule"] = ("Schedule community event", "Запланировать событие"),
            ["scheduled"] = ("Scheduled {0} for {1}.", "Запланировано на {1} · {0}."),
            ["event-preview"] = ("{0}\n{1}, {2}\nCost {3:0.00} units | {4} expected, {5} needed\nProjected: {6}.",
                "{0}\n{1} · {2}\nЦена {3:0.00} ед. · Ожидается {4}, нужно {5}\nОжидаемый результат · {6}"),
            ["event-Culture"] = ("Stand story evening", "Вечер историй трибуны"),
            ["event-Charity"] = ("Rail depot food drive", "Сбор продуктов у депо"),
            ["event-Tournament"] = ("Supporters' five-a-side cup", "Кубок болельщиков по мини-футболу"),
            ["description-Culture"] = ("Members share and document stories for a local audience.", "Участники делятся историями трибуны и записывают их для архива."),
            ["description-Charity"] = ("Members sort and distribute donated food through a fictional neighbourhood group.", "Участники сортируют и раздают собранные продукты вместе с районным объединением."),
            ["description-Tournament"] = ("Supporter sides play a small friendly football tournament.", "Команды болельщиков проводят товарищеский турнир."),
            ["impact-Culture"] = ("{0} stories archived", "Историй для архива · {0}"),
            ["impact-Charity"] = ("{0} food parcels distributed", "Наборов продуктов · {0}"),
            ["impact-Tournament"] = ("{0} team performance", "Результат команды · {0}"),
            ["open-artifact"] = ("Open the event memento", "Открыть памятный предмет"),
            ["open-museum"] = ("View in the museum", "Посмотреть в музее"),
            ["collection"] = ("Collectible archive", "Коллекция группы"),
            ["standing"] = ("Aid and archive · {0}/100", "Помощь и архив · {0}/100"),
            ["completed"] = ("Completed", "Состоялось"),
            ["understaffed"] = ("Understaffed", "Не хватило участников"),
            ["place"] = (" | Place {0}/4", " | Место {0} из 4"),
            ["tradition"] = (" | Tradition established", " | Стало традицией"),
            ["booked"] = ("Booked | {0} participants needed", "Запланировано | Нужно участников: {0}"),
            ["no-artifacts"] = ("The collection is empty. Complete a supporter event to file its keepsake here with the date and place.", "Коллекция пока пуста. Проведите событие для болельщиков. Здесь появится памятная вещь с датой и местом встречи."),
            ["artifact-source"] = ("{0}\nSource: {1} · {2} · {3}", "{0}\nИсточник: {1} · {2} · {3}")
        };

    private void RefreshRankings()
    {
        _rankingList.Clear();
        var records = _simulator.PlayerRankingsOf(GetSelectedOrganization().Id, RankingRegister);
        var field = DraftEnum<AchievementField>(_rankingKind);
        if (!_chosenField && records.Count > 0 && records.All(record => record.Field != field))
        {
            field = records[0].Field;
            SetDraftField(_rankingKind, field.ToString());
        }
        var candidates = _rankingView = records.Where(record => record.Field == field).ToArray();
        if (candidates.All(item => item.Id != _rankingTarget))
            _rankingTarget = candidates.FirstOrDefault()?.Id ?? string.Empty;
        foreach (var candidate in candidates)
        {
            var index = _rankingList.AddItem(RankingLabel(candidate));
            _rankingList.SetItemMetadata(index, candidate.Id);
            if (candidate.Id == _rankingTarget) _rankingList.Select(index);
        }
        _rankingList.Visible = _rankingList.ItemCount > 0;
        ClearChildren(_tierBoard);
        var filed = candidates.Count(record => record.PlayerTier.HasValue);
        _rankingSummary.Text = candidates.Count == 0 ? BiographyText("No results yet", "Результатов пока нет")
            : BiographyText($"Rated here   {filed} / {candidates.Count}", $"Оценено в разделе   {filed} из {candidates.Count}");
        _tierBoard.Visible = filed > 0;
        foreach (var tier in Enum.GetValues<PlayerTier>())
        {
            var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            row.AddThemeConstantOverride("separation", 14);
            _tierBoard.AddChild(row);
            var rung = EditorialLabel(row, tier.ToString(), 21, Sheet);
            rung.CustomMinimumSize = new Vector2(48, 0);
            rung.HorizontalAlignment = HorizontalAlignment.Center;
            rung.AddThemeFontOverride("font", _figureFont);
            TerracePresentation.UseStyle(rung, "normal", PaperStyle(tier == PlayerTier.S ? Burgundy : Ink, Ink, 3, 1));
            var names = candidates.Where(item => item.PlayerTier == tier).Select(RankingLabel).ToList();
            var items = OverviewLabel(row, names.Count == 0 ? "—" : string.Join(" · ", names), 19, names.Count == 0 ? MutedInk : Ink);
            items.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            items.VerticalAlignment = VerticalAlignment.Center;
            Rule(_tierBoard, RuleInk, 1);
        }
        ShowRankingEntry();
    }

    private string RankingLabel(RankingCandidate record)
    {
        if (record.Activity is not { } activity) return record.Name;
        var title = activity.Name == CommunityEventCatalog.Find(activity.Kind).Name
            ? CommunityEventName(activity.Kind) : activity.Name;
        return title + "   ·   " + MatchDate(activity.EventDate);
    }

    private RankingCandidate SelectedAchievement() => _rankingView.FirstOrDefault(entry => entry.Id == _rankingTarget);

    private void OpenRankingSource()
    {
        var entry = SelectedAchievement();
        if (entry?.Report is { } report) OpenArchiveRecord(report);
        else if (entry?.Season is { } id && entry.Club is { } club)
        {
            ShowWorkspace(Workspace.World);
            OpenArchivedClubSeason(_world.Clubs[club], _world.Seasons.Single(season => season.Id == id));
        }
    }

    private void ShowRankingEntry()
    {
        var item = SelectedAchievement();
        _rankingSource.Visible = item is not null;
        _rankingSource.Text = item?.Season != null ? BiographyText("League table →", "Таблица лиги →")
            : item?.Id.StartsWith("banner:", StringComparison.Ordinal) == true
                ? BiographyText("Last appearance →", "Последний показ →") : BiographyText("Open report →", "К отчёту →");
        _rankingEvidence.Text = item is null ? DraftEnum<AchievementField>(_rankingKind) switch
        {
            AchievementField.OralHistory => BiographyText("Hold a story evening to file the first account.", "Проведите вечер историй для первой записи."),
            AchievementField.MutualAid => BiographyText("Complete a food drive to record the parcels delivered.", "Проведите сбор продуктов. Здесь появится число выданных наборов."),
            AchievementField.CommunityCup => BiographyText("Finish a supporter cup to record the result.", "Сыграйте кубок болельщиков, чтобы записать результат."),
            AchievementField.Football => BiographyText("The first league game opens this table.", "Таблица появится после первого матча лиги."),
            _ => BiographyText("Show a banner or perform a scored display.", "Покажите на трибуне баннер или перформанс с оценкой.")
        }
            : TierBoardEvidence(item) + "   ·   " + BiographyText($"Result {item.SimulationTier}", $"Результат {item.SimulationTier}");
        SetDraftField(_rankingTier, item?.PlayerTier?.ToString() ?? string.Empty);
        _rankingTier.Disabled = _applyTier.Disabled = item is null;
    }

    private string TierBoardEvidence(RankingCandidate item)
    {
        if (!_russian) return item.Evidence;
        if (item.Activity is { Outcome: { } outcome } activity)
            return outcome.TournamentPlace is { } place ? $"Место: {place} из 4" : CommunityImpact(activity.Kind, outcome.Impact);
        return item.Evidence.Replace("Final position", "Итоговое место").Replace("Provisional position", "Текущее место")
            .Replace(" points from ", " очк. за ").Replace(" matches", " матч.").Replace(" points", " очк.").Replace(" appearance(s)", " показов").Replace(" notable", " особо отмеченных")
            .Replace("Performance quality", "Качество выступления");
    }

    private void ApplyPlayerTier() => RunCultureAction(() =>
    {
        var selectedTier = Enum.TryParse<PlayerTier>(DraftField(_rankingTier), out var tier) ? tier : (PlayerTier?)null;
        _simulator.Execute(new SetPlayerTierCommand(GetSelectedOrganization().Id, RankingRegister,
            _rankingTarget, selectedTier));
        return selectedTier is { } assigned ? BiographyText($"Filed under {assigned}.", $"Записано в тир {assigned}.") : BiographyText("Tier cleared.", "Оценка снята.");
    });
}
