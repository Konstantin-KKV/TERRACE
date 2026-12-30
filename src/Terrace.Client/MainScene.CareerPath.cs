using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private void OpenLifeSource(EventId source,StoryKind kind=StoryKind.Life)
    {
        _storyOwner = _world.Career.CharacterId;
        _storyFilter = kind;
        _storySelection = source;
        ReadPaper(_journalDesk,"career-path");
    }

    private static EventId PersonalVisitRecord(PersonalCareer career, PassportStamp stamp) =>
        career.Trips.Find(t => t.FixtureId == stamp.FixtureId && t.OutcomeId != null)?.OutcomeId
        ?? career.AwayDays?.Find(t => t.Fixture == stamp.FixtureId && t.Outcome != null)?.Outcome ?? stamp.HistoryId;

    private enum StoryKind { All, Life, Matches, Groups }
    private sealed record StoryEntry(HistoricalEvent Event, StoryKind Kind, string Heading,
        PersonalActivity Activity = null, PersonalTrip Trip = null, CareerDuty Duty = null,
        CareerCommitment Commitment = null, PassportKeepsake Keepsake = null, PassportStamp Visit = null,
        FanzineIssue Issue = null, PersonalAwayDay AwayDay = null, Dispatch Report = null, CourtSession Sport = null,
        SectionPass Hall = null, SectionExchange Contact = null, WitnessPage Witness = null, CityExchange Exchange = null)
    {
        public EventId Id => Event?.Id ?? Visit.HistoryId;
        public DateOnly Date => Event?.Date ?? Visit.Date;
    }

    // Transient reading position. Never store an event description or another person's selection.
    private CharacterId? _storyOwner;
    private StoryKind _storyFilter;
    private EventId? _storySelection;

    private static CharacterId? StoryContact(StoryEntry item)
    {
        if(item.Exchange is { } city) return city.Friend;
        if(item.Witness is { } witness) return witness.Reader;
        if(item.Contact is { } exchange) return exchange.Contact;
        if((item.Commitment?.Counterpart ?? item.Commitment?.Partner?.Pupil ?? item.Commitment?.OpeningPair?.Peer) is { } participant) return participant;
        if(item.Event?.Type == IntervalMeeting.Settlement && item.Trip?.Interval is { End.Result:IntervalResult.Met } talk)
            return talk.Peer;
        if(item.Event?.Type is PromisedAccount.Evidence or ContactRepair.Evidence or LeavingContact.Evidence)
            return new CharacterId(item.Event.RelatedEntityIds.ElementAt(1));
        return null;
    }

    private List<StoryEntry> PersonalStory(PersonalCareer career)
    {
        var activities = career.Activities.ToLookup(item => item.RecordId);
        var awayDays = (career.AwayDays ?? []).ToDictionary(d => d.Decision);
        foreach (var day in career.AwayDays ?? [])
            if (day.Outcome is { } outcome) awayDays.Add(outcome, day);
        var bookings = career.Trips.ToLookup(item => item.BookedId);
        var results = career.Trips.Where(item => item.OutcomeId.HasValue).ToLookup(item => item.OutcomeId.Value);
        var commitments = career.Commitments.ToLookup(item => item.RecordId);
        var duties = (career.Duties ?? []).ToLookup(item => item.Record);
        var keepsakes = (career.Keepsakes ?? []).ToLookup(item => item.HistoryId);
        var entries = new List<StoryEntry>();
        var tickets = (career.SectionPasses ?? []).ToDictionary(p => p.Receipt);
        var games = tickets.Values.ToDictionary(p => p.Match);
        foreach (var pass in games.Values)
            if (pass.Result is { } result) tickets.Add(result.Record,pass);
        var contacts = (career.SectionFriends ?? []).ToDictionary(e => e.Receipt);
        var comparisons = (career.CityExchanges ?? []).ToDictionary(e => e.Receipt);
        var exchanges = contacts.Values.Where(e => e.Introduction == null).Select(e => e.Action)
            .Concat(comparisons.Values.Select(e => e.Action)).ToHashSet();
        var sport = (career.Sport ?? []).ToDictionary(s => s.Reservation);
        foreach (var s in career.Sport ?? [])
            if (s.Record is { } attended) sport[attended] = s;
        var printed = (career.Press?.Publication ?? []).ToDictionary(e => e.Id);
        var byMatch = (career.Press?.Reports ?? []).ToDictionary(r => r.Fixture);
        var reports = (career.Press?.Reports ?? []).SelectMany(r => r.RecordIds().Select(key => (key,r)))
            .ToDictionary(pair => pair.key,pair => pair.r);
        // History is the visibility boundary. A stored task or transaction alone grants no access.
        var history = _simulator.PersonalHistory(career.CharacterId);
        var visible = history.Select(item => item.Id).ToHashSet();
        // One signed issue produces a publication and a duty. Present one event with both
        // pieces of evidence, provided the personal history authorizes each independently.
        var signed = _world.FanzineIssues.Where(item => item.EditorId == career.CharacterId && visible.Contains(item.HistoryId))
            .ToDictionary(item => item.Id.Value);
        var paired = (career.Duties ?? []).Where(item => item.Kind == CareerDutyKind.EditIssue && visible.Contains(item.Record))
            .Where(item => signed.TryGetValue(item.Subject, out var issue) && issue.OrganizationId == item.Group)
            .ToDictionary(item => item.Record, item => signed[item.Subject]);
        var files=(career.Keepsakes ?? []).ToDictionary(item=>item.HistoryId);
        var editions=(career.WitnessPages ?? []).Where(w=>visible.Contains(w.Page))
            .ToDictionary(w=>w.Entry(career,files[w.Page].Caption).Id);
        var boundIssues=(career.Folios??[]).ToDictionary(f=>f.Entry(career).Id);
        var publications = paired.Values.Select(item => item.HistoryId).ToHashSet();
        publications.UnionWith(editions.Where(p=>visible.Contains(p.Key)).Select(p=>p.Value.Page));
        foreach (var record in history)
        {
            var id = record.Id;
            if (publications.Contains(id)) continue;
            if (record.Type is MemberReservation.Held or MemberReservation.Reversed)
                entries.Add(new(record,StoryKind.Life,record.Type==MemberReservation.Held
                    ? BiographyText("First copy reserved","Предзаказ атрибутики")
                    : BiographyText("Preorder refunded","Возврат предзаказа")));
            else if(editions.TryGetValue(id,out var edition))
                entries.Add(new(record,StoryKind.Matches,PageTitle(edition.Joint)+" · "+CharacterName(edition.Reader),
                    Keepsake:files[edition.Page],Witness:edition));
            else if(record.Type is GuestRegistration.Evidence or GuestTicket.Ordered or GuestTicket.Resolved)
                entries.Add(new(record,StoryKind.Matches,BiographyRecordText(record,career)));
            else if (record.Type==LeavingContact.Evidence || record.Type==NationalFollowing.Evidence || PortLoyalty.Private(record.Type) || StubAuction.Private(record.Type) || record.Type is ProgrammeMove.Evidence or TicketGift.Given or ShirtSlip.Checked or ShirtSlip.Bought or ShirtTransfer.Evidence or SupporterTrust.PrivatePledge or SupporterTrust.PrivateRefund or ClubFollowing.Evidence or ClubConversation.Evidence or ClubLetter.Posted or ClubLetter.Answered or ClubOrigin.Evidence or ClubContinuity.Evidence or ReaderResponse.Evidence or HouseholdMove.Evidence)
                entries.Add(new(record, StoryKind.Life, BiographyRecordText(record,career)));
            else if (comparisons.TryGetValue(id, out var swap))
                entries.Add(new(record, StoryKind.Matches, BiographyText("Two grounds", "Два стадиона") +
                    " · " + CharacterName(swap.Friend), Exchange:swap));
            else if (tickets.TryGetValue(id,out var pass))
                entries.Add(new(record, StoryKind.Matches, SectionHeading(pass,id), Hall: pass));
            else if (contacts.TryGetValue(id,out var contact))
                entries.Add(new(record, StoryKind.Groups, ExchangeHeading(contact), Hall: games[contact.Match], Contact: contact));
            else if (sport.TryGetValue(id, out var session))
                entries.Add(new(record, StoryKind.Life, CourtHeading(session, id), Sport: session));
            else if (reports.TryGetValue(id,out var article))
                entries.Add(new(record, StoryKind.Matches, PressAction(record.Type) + " · " + PaperName(article.Desk), Report: article));
            else if (printed.TryGetValue(id,out var movement))
                entries.Add(new(record, StoryKind.Life, PrintEventName(movement),
                    Report: byMatch[movement.Fixture]));
            else if (awayDays.TryGetValue(id, out var awayDay))
                entries.Add(new(record, awayDay.Group.HasValue ? StoryKind.Matches : StoryKind.Life,
                    AwayDayLabel(awayDay.Choice, awayDay.Outcome == id ? awayDay.Result : null), AwayDay: awayDay));
            else if (activities[id].FirstOrDefault() is { } action)
                entries.Add(new(record, StoryKind.Life, CareerUi($"activity-{action.Kind}"), Activity: action));
            else if (record.Type is IntervalMeeting.Invitation or IntervalMeeting.Settlement &&
                career.Trips.Find(t => t.Interval != null && record.RelatedEntityIds.Contains(t.Id.Value)) is { } visit)
                entries.Add(new(record, StoryKind.Matches, record.Type == IntervalMeeting.Settlement
                    ? BiographyText("Half-time","Перерыв")+" · "+CharacterName(visit.Interval.Peer)
                    : BiographyRecordText(record,career), Trip:visit));
            else if (record.Type is VoiceChoice.Listening or VoiceChoice.Joining &&
                career.Trips.Find(t=>t.Voice!=null && record.RelatedEntityIds.Contains(t.Id.Value)) is {} listened)
                entries.Add(new(record,StoryKind.Matches,BiographyRecordText(record,career),Trip:listened));
            else if (record.Type is WelcomeShift.Signup or WelcomeShift.Settlement &&
                career.Trips.Find(t => t.Welcome != null && record.RelatedEntityIds.Contains(t.Id.Value)) is { } volunteer)
                entries.Add(new(record, StoryKind.Matches, record.Type == WelcomeShift.Settlement
                    ? BiographyText("Welcome desk · shift record","Встреча зрителей · итог смены")
                    : BiographyRecordText(record,career), Trip:volunteer));
            else if(record.Type==MorningReturn.Evidence && career.Trips.Find(t=>t.Morning?.Entry==id) is {} moved)
                entries.Add(new(record,StoryKind.Matches,BiographyText("Later return","Перенос возвращения"),Trip:moved));
            else if (bookings[id].FirstOrDefault() is { } booking)
                entries.Add(new(record, StoryKind.Matches, CareerUi($"travel-{booking.Travel}"), Trip: booking));
            else if (results[id].FirstOrDefault() is { } trip)
                entries.Add(new(record, StoryKind.Matches, TripResultText(trip.Result.Value), Trip: trip));
            else if (keepsakes[id].FirstOrDefault() is { } memory)
                entries.Add(new(record, StoryKind.Matches, KeepsakeLabel(memory.Kind), Keepsake: memory));
            else if (duties[id].FirstOrDefault() is { } duty)
            {
                var issue = paired.GetValueOrDefault(id);
                var title = issue == null ? DutyLabel(duty.Kind) : BiographyText("Fanzine · ", "Фанзин · ") + issue.Title;
                entries.Add(new(record, StoryKind.Groups, title, Duty: duty, Issue: issue));
            }
            else if (commitments[id].FirstOrDefault() is { } role)
                entries.Add(new(record, StoryKind.Groups, boundIssues.TryGetValue(id,out var issuePair)
                    ? FolioTitle(issuePair)
                    : role.Reunion != null ? BiographyText("Match anniversary · ","Годовщина матча · ") + CharacterName(role.Counterpart.Value)
                    : role.Copy != null ? BiographyText("Personal copy · ", "Личный экземпляр · ") + CharacterName(role.Counterpart.Value)
                    : career.InterestSessions?.Find(s=>s.Meeting==role.RecordId) is { } gathering
                    ? ConversationSubject(gathering.Field)+" · "+CharacterName(gathering.Contact)
                    : role.Partner is { } workshop ? BiographyText("Return shift","Смена после перерыва")+" · "+CharacterName(workshop.Pupil)
                    : role.OpeningPair is { } first ? BiographyText("First shift","Первая смена")+" · "+CharacterName(first.Peer)
                    : role.Counterpart is { } participant
                    ? (record.Type == GuestConversation.Evidence ? BiographyText("After the trip", "После выезда")
                        : role.Kind==CareerCommitmentKind.Mentor && role.Subject!=null
                        ? BiographyText("Taught from my work","Занятие по моей работе")
                        : exchanges.Contains(role.RecordId) ? BiographyText("Meeting", "Встреча")
                        : role.Kind == CareerCommitmentKind.MeetSupporter && role.Subject == null && record.RestrictedTo is { Count: 0 }
                        ? BiographyText("Practice","Занятие") : PersonActionLabel(role.Kind)) + " · " + CharacterName(participant)
                    : CareerRecordText(role, career.CharacterId, record.Description), Commitment: role));
            else
                entries.Add(new(record, id == career.StartedId || record.Type is "PersonalShiftChanged" or CivilPosting.Evidence or ContactRepair.Evidence or PromisedAccount.Evidence or ParcelNotice.Evidence or OfficePreference.Evidence or PersonalCareer.CoverStarted or RoomLease.Evidence or CareerAimEntry.Evidence or Nameplate.Evidence or CareerPortrait.Evidence or SelfRecord.Evidence or SymbolChoice.Evidence or SportingMemory.Evidence or KitReport.Evidence or SeasonNote.Evidence || LifeChapter.IsRecord(record.Type) ? StoryKind.Life : StoryKind.Groups,
                    BiographyRecordText(record, career)));
        }
        // Group arrivals have passport stamps even without a personal booking. Only show this
        // holder's stamp, never resolve the underlying group's potentially private record.
        var resolved = entries.Where(item => item.Trip?.OutcomeId == item.Id)
            .Select(item => item.Trip.FixtureId).ToHashSet();
        resolved.UnionWith(entries.Where(e => e.AwayDay?.Outcome == e.Id).Select(e => e.AwayDay.Fixture));
        foreach (var stamp in _world.PassportStamps.Where(item => item.CharacterId == career.CharacterId))
            if (!resolved.Contains(stamp.FixtureId))
                entries.Add(new(null, StoryKind.Matches, BiographyText("Stamp", "Штамп") + " · " + stamp.Ground, Visit: stamp));
        return entries.OrderByDescending(item => item.Date).ToList();
    }

    private string TripResultText(PersonalTripResult result) => CareerUi(result switch
    {
        PersonalTripResult.Cancelled => "record-returned",
        PersonalTripResult.MissedDeparture => "record-missed",
        PersonalTripResult.Attended => "record-attended",
        PersonalTripResult.AttendedWithGroup => "record-attended-with-group",
        PersonalTripResult.AccessDenied => "record-denied",
        PersonalTripResult.StayedAway => "record-absent",
        PersonalTripResult.TimeConflict => "record-time-conflict",
        _ => "record-health-conflict"
    });

    private void BuildCareerPath(VBoxContainer page, PersonalCareer career, Character supporter, PassportView visits,
        FinancialTransaction[] payments)
    {
        if (_storyOwner != supporter.Id)
        {
            _storyOwner = supporter.Id;
            _storyFilter = StoryKind.All;
            _storySelection = null;
        }
        var timing = new RouteTiming("story");
        var entries = PersonalStory(career);
        timing.Mark("history", entries.Count);
        var spread = Columns(page, 12);
        spread.Name = "career-path";
        var file = DocumentSurface(spread, "archive_folder", Newsprint, .9f, 20, 16);
        var cover = Columns(file, 18);
        AddCareerPortrait(cover, supporter, 126);
        var currentPhoto=cover.GetChild<TextureRect>(0);
        var oldPhoto=new TextureRect {Name="biography-cover",Visible=false,CustomMinimumSize=currentPhoto.CustomMinimumSize,
            SizeFlagsHorizontal=SizeFlags.ShrinkBegin,SizeFlagsVertical=SizeFlags.ShrinkCenter,
            ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCovered};
        cover.AddChild(oldPhoto);
        var owner = ColumnBody(cover);
        var club = _world.Clubs[_world.PrimaryClub(supporter.Id)];
        var banner=CareerKicker(owner, BiographyText("MY STORY", "МОЙ ПУТЬ") + "   /   " + ClubTableName(club.Id), Burgundy);
        var privateName=EditorialLabel(owner,PersonalCoverName(career, supporter),33,Ink);
        privateName.Name="biography-holder";
        void SetCover(BiographyMoment moment)
        {
            privateName.Text=moment==null ? PersonalCoverName(career, supporter) :
                moment.Names?.ForReader(_russian) is {Length:>0} whenWritten ? whenWritten : CharacterName(supporter.Id);
            banner.Text=BiographyText("MY STORY","МОЙ ПУТЬ")+"   /   "+ClubTableName(moment?.Club ?? club.Id);
            oldPhoto.Visible=moment!=null && career.Portraits!=null;
            currentPhoto.Visible=!oldPhoto.Visible;
            if (!oldPhoto.Visible) return;
            oldPhoto.SetMeta("plate",moment.Portrait);
            oldPhoto.AccessibilityName=privateName.Text+" · "+LongDate(moment.Day);
            oldPhoto.Texture=moment.Portrait==0 ? DesignKitPreview.IdentityIcon(supporter.Id,supporter.Name,_world)
                : HistoricPlateImage(moment.Portrait);
            if (oldPhoto.Texture==null)
            {
                oldPhoto.Texture=DesignKitPreview.Initials(supporter.Id,supporter.Name);
                oldPhoto.AccessibilityName+=" · "+MissingCaption(moment.Portrait);
            }
        }
        Rule(owner, TerraceDesign.ResolveClubTheme(club).Palette.Deep, 4);
        BoldLabel(owner, BiographyText("Since ", "Ведётся с ") + LongDate(career.StartedOn), 17, Ink);
        IReadOnlyDictionary<EventId,BiographyMoment> moments=null;
        var years=new OptionButton {Name="biography-year",FitToLongestItem=false,Visible=false,
            SizeFlagsHorizontal=SizeFlags.ExpandFill,AccessibilityName=BiographyText("Year of entry","Год записи")};
        var toolbar=Columns(owner,8);
        var toggle=RoomLink(toolbar,BiographyText("Biography","Биография"),()=>{},arrow:false);
        toggle.Name="biography-toggle";
        toggle.ToggleMode=true;
        var goals=RoomLink(toolbar,BiographyText("Goals","Цели"),()=>FocusCareer("career-direction-picker"),arrow:false);
        goals.Name="career-path-goals";
        toolbar.AddChild(years);
        var aim = career.Aims?.LastOrDefault();
        var now = OverviewLabel(owner, aim == null || aim.Aim == CareerAim.None
            ? BiographyText("No fixed plans. Choose a match when it suits you.", "Пока без планов. Ходите на матчи в своём ритме.")
            : MatchDate(aim.On) + "   /   " + AimTitle(aim.Aim), 19, Burgundy);
        now.Name = "career-current-aim";
        now.SetMeta("aim", (int)(aim?.Aim ?? CareerAim.None));
        var year=0;
        var tabs = new HFlowContainer { Name = "career-path-filters" };
        file.AddChild(tabs);
        var correspondent=BoldLabel(file,"",19,Burgundy);
        correspondent.Name="contact-heading";
        var evidence = new VBoxContainer { Name = "contact-evidence", Visible = false };
        file.AddChild(evidence);
        var list = new ItemList
        {
            Name = "career-path-events",
            AccessibilityName = BiographyText("Dated entries", "Записи по датам")
        };
        list.AddThemeFontSizeOverride("font_size", 19);
        list.AddThemeConstantOverride("v_separation", 13);
        file.AddChild(list);
        // The diary remains one chronological sequence. Bound the text shaping work in ItemList
        // while keeping the selection and evidence links keyed by the original history IDs.
        var position = Columns(file, 8);
        var previous = RoomLink(position, BiographyText("← Previous", "← Назад"), () => {}, arrow: false);
        previous.Name = "career-path-previous";
        var count = BoldLabel(position, "", 17, MutedInk);
        count.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var next = RoomLink(position, BiographyText("Next →", "Дальше →"), () => {}, arrow: false);
        next.Name = "career-path-next";
        // Keep dates alongside their evidence. Projects, contacts and recognition
        // can grow independently of the currently selected page of the diary.
        var direction=new VBoxContainer();
        file.AddChild(direction);
        BuildPersonalDirection(direction,career,entries);
        timing.Mark("direction");
        var biography=new VBoxContainer {Name="biography-moment",Visible=false};
        file.AddChild(biography);
        // The diary can be much longer than its selected entry. Let the
        // practice record share the right page without rebuilding it on selection.
        var right = ColumnBody(spread, 1.16f);
        var detail = ColumnBody(right);
        detail.Name = "career-path-detail";
        detail.AddThemeConstantOverride("separation", 7);
        var practicePage = DocumentSurface(right, "document", Sheet, 1, 17, 11);
        practicePage.Name = "career-practice";
        var practicePaper = practicePage.GetParent<Control>();
        Rule(practicePage, Ink, 2);
        var practice = _simulator.CareerPractice();
        var summary = Columns(practicePage, 8);
        BoldLabel(summary, BiographyText("EXPERIENCE TODAY", "ОПЫТ НА СЕГОДНЯ"), 19, Burgundy)
            .SizeFlagsHorizontal = SizeFlags.ExpandFill;
        BoldLabel(summary, MatchDate(_world.CurrentDate), 17, MutedInk).AutowrapMode = TextServer.AutowrapMode.Off;
        PrintLine(practicePage, BiographyText("Logistics sessions", "Занятий по логистике"),
            $"{career.EducationSessions} / {PersonalCareer.EducationTarget}");
        PrintLine(practicePage, BiographyText("Away trips completed", "Состоявшиеся выезды"),
            PracticeTotal(practice.CompletedAwayTrips,PersonalPractice.AwayTripTarget));
        PrintLine(practicePage, BiographyText("Workshop weeks", "Недель практики"),
            PracticeTotal(practice.WorkshopWeeks,PersonalPractice.WorkshopWeekTarget));
        Rule(practicePage, RuleInk, 1);
        if (supporter.Skills.Count > 0)
            FieldLine(practicePage, BiographyText("Skills", "Навыки"), string.Join(", ", supporter.Skills.OrderBy(skill => skill).Select(LocalizedSkill)));
        var travelSkill = supporter.Skills.Contains(CharacterSkill.Logistics) || practice.KnowsAwayRoutine;
        var printSkill = supporter.Skills.Contains(CharacterSkill.CulturalWork) || practice.HasWorkshopRoutine;
        var ready = BiographyText("Experienced", "Опыт есть");
        PrintLine(practicePage, BiographyText("Organising trips", "Организация выездов"), travelSkill
            ? ready : BiographyText("Study or travel", "Учёба или выезды"));
        PrintLine(practicePage, BiographyText("Editing a fanzine", "Подготовка фанзина"), printSkill
            ? ready : BiographyText("Workshop practice", "Практика в мастерской"));
        BuildPracticeRegister(practicePage,career);
        var visible = new List<StoryEntry>();
        var filters = new Dictionary<StoryKind, Button>();
        CharacterId? conversation=null;
        ContactBook contactBook=null;
        void SelectEntry(int index)
        {
            var entry = visible[index];
            _storySelection = entry.Id;
            var source = entry.Event == null ? BiographyText("Passport", "Паспорт") : BiographyProvenance(entry.Event.Provenance);
            count.Text = $"{index + 1}   /   {visible.Count}     ·     " + source;
            ClearChildren(detail);
            ClearChildren(evidence);
            detail.SetMeta("history_id", entry.Id.Value.ToString());
            var state=toggle.ButtonPressed ? moments.GetValueOrDefault(entry.Id) : null;
            SetCover(state);
            if (toggle.ButtonPressed) ShowBiographyMoment(biography,state);
            ShowStoryEvidence(detail, career, entry, visits, payments);
            if(StoryContact(entry) is { } person)
            {
                var caption=conversation.HasValue?BiographyText("All entries","Все записи")
                    :BiographyText("Our history","История общения")+" · "+CharacterName(person);
                RoomLink(detail,caption,()=>
                {
                    conversation=conversation.HasValue?null:person;
                    contactBook=conversation.HasValue?_simulator.ReadContactBook(career.CharacterId,person):null;
                    Filter(StoryKind.All);
                    list.GrabFocus();
                    _campaignScroll.ScrollVertical = 0;
                }).Name="contact-timeline";
                if(conversation.HasValue && contactBook!=null)
                    BuildContactBook(evidence,contactBook,entry.Id);
            }
            if (entry.Commitment is { Kind: CareerCommitmentKind.Contribute, Subject: { } originId }
                && entries.FirstOrDefault(e => e.Id.Value == originId) is { } original)
            {
                var open = RoomLink(detail,BiographyText("Open the original record", "Открыть исходную запись"),() =>
                {
                    // The original duty can predate the introduction and be
                    // outside both the peer filter and the selected year.
                    OpenLifeSource(original.Id, original.Kind);
                    FocusCareer("career-path-events");
                });
                open.Name = "contribution-source";
            }
        }
        string Caption(StoryKind kind)=>kind switch
        {
            StoryKind.Life => BiographyText("Personal", "Личное"),
            StoryKind.Matches => BiographyText("Matches", "Матчи"),
            StoryKind.Groups => BiographyText("Groups", "Группы"),
            _ => BiographyText("All", "Все")
        };
        int first = 0;
        void OpenRow(int index, bool focus = false)
        {
            if ((uint)index >= (uint)visible.Count) return;
            first = index / ArchivePageSize * ArchivePageSize;
            int end = Math.Min(visible.Count, first + ArchivePageSize);
            list.Clear();
            for (int i = first; i < end; i++)
            {
                var item = visible[i];
                var text = item.Date.ToString("dd.MM.yy", UiCulture) + "     " + item.Heading;
                var row = list.AddItem(text);
                list.SetItemTooltip(row, text);
                list.SetItemMetadata(row, item.Id.Value.ToString());
            }
            previous.Disabled = first == 0;
            next.Disabled = end == visible.Count;
            list.Select(index - first);
            list.EnsureCurrentIsVisible();
            SelectEntry(index);
            if (focus) list.GrabFocus();
        }
        void Filter(StoryKind filter)
        {
            _storyFilter = filter;
            cover.Visible = !conversation.HasValue;
            evidence.Visible = conversation.HasValue && contactBook != null;
            practicePaper.Visible = !conversation.HasValue && !toggle.ButtonPressed;
            direction.Visible = !conversation.HasValue && !toggle.ButtonPressed;
            biography.Visible = !conversation.HasValue && toggle.ButtonPressed;
            tabs.Visible=!conversation.HasValue;
            correspondent.Visible=conversation.HasValue;
            if(conversation is { } reader)
                correspondent.Text=BiographyText("Our history","История общения")+" · "+CharacterName(reader);
            var pool=toggle.ButtonPressed
                ? entries.Where(e=>moments.ContainsKey(e.Id) && (year==0 || e.Date.Year==year))
                    .OrderBy(e=>moments[e.Id].Order).ToList()
                : entries;
            foreach (var (kind, tab) in filters)
            {
                tab.SetPressedNoSignal(kind==filter);
                var total=kind==StoryKind.All ? pool.Count : pool.Count(item=>item.Kind==kind);
                tab.Text=$"{Caption(kind)}  {total}";
            }
            visible=pool.Where(item => (filter == StoryKind.All || item.Kind == filter) &&
                (!conversation.HasValue || StoryContact(item)==conversation)).ToList();
            list.SetMeta("contact_count",conversation.HasValue?visible.Count:0);
            previous.Visible = next.Visible = visible.Count > ArchivePageSize;
            list.Visible = visible.Count != 0;
            list.CustomMinimumSize = new Vector2(0, Math.Clamp(visible.Count, 2, 6) * 43 + 12);
            if (visible.Count == 0)
            {
                first = 0;
                ClearChildren(evidence);
                list.Clear();
                ClearChildren(detail);
                SetCover(null);
                if (toggle.ButtonPressed) ShowBiographyMoment(biography,null);
                if (detail.HasMeta("history_id")) detail.RemoveMeta("history_id");
                count.Text = BiographyText("No entries in this section yet.", "В этом разделе пока нет записей.");
                MemberPrint(detail, "career-path-waiting", TerraceKitArt.Photo("world_ground_gate"), club.Name, supporter.Name, 208);
                return;
            }
            OpenRow(Math.Max(0, visible.FindIndex(item => item.Id == _storySelection)));
        }
        previous.Pressed += () => OpenRow(first - ArchivePageSize, true);
        next.Pressed += () => OpenRow(first + ArchivePageSize, true);
        list.ItemSelected += index => SelectEntry(first + (int)index);
        list.GuiInput += input =>
        {
            if (input is not InputEventKey { Pressed: true } key || key.AltPressed || key.MetaPressed ||
                key.CtrlPressed || list.ItemCount == 0) return;
            int target = key.Keycode switch
            {
                Key.Home when !key.Echo => 0,
                Key.End when !key.Echo => visible.Count - 1,
                Key.Up when list.IsSelected(0) => first - 1,
                Key.Down when list.IsSelected(list.ItemCount - 1) => first + list.ItemCount,
                _ => -1
            };
            if ((uint)target >= (uint)visible.Count) return;
            list.AcceptEvent();
            OpenRow(target, true);
        };
        foreach (var kind in Enum.GetValues<StoryKind>())
        {
            var button = RoomLink(tabs, Caption(kind), () => { conversation=null; contactBook=null; Filter(kind); }, arrow: false);
            button.Name = "career-path-" + kind;
            button.ToggleMode = true;
            StyleIndexEntry(button);
            filters.Add(kind, button);
        }
        toggle.Toggled+=enabled=>
        {
            if (enabled && moments==null)
            {
                moments=_simulator.BiographyOf(supporter.Id);
                years.AddItem(BiographyText("All years","Все годы"),0);
                foreach(var y in moments.Values.Select(m=>m.Day.Year).Distinct().OrderDescending())
                    years.AddItem(y.ToString(UiCulture),y);
            }
            years.Visible=enabled;
            goals.Visible=!enabled;
            now.Visible = !enabled;
            direction.Visible=!enabled;
            biography.Visible=enabled;
            toggle.Text=enabled ? BiographyText("Back to goals","К целям") : BiographyText("Biography","Биография");
            Filter(_storyFilter);
        };
        years.ItemSelected+=_=>
        {
            year=years.GetSelectedId();
            Filter(_storyFilter);
        };
        timing.Mark("summary");
        Filter(_storyFilter);
        timing.Mark("filter", list.ItemCount);
    }

    private void BuildContactBook(VBoxContainer detail,ContactBook book,EventId selected)
    {
        var line=book.Sources.FirstOrDefault(e=>e.Source==selected);
        var page=DocumentSurface(detail,"archive_folder",Newsprint,1f,14,9);
        page.Name="contact-book";
        page.SetMeta("assessed",book.Assessed);
        page.SetMeta("cooperation",book.Cooperation);
        page.SetMeta("disagreements",book.Disagreements);
        page.SetMeta("familiarity",book.Familiarity);
        page.SetMeta("credit",book.RespectReceived);
        if(book.Trust is { } trust && book.Friendship is { } feeling)
        {
            var closeness=feeling>30?BiographyText("close","близкие"):feeling>0?BiographyText("warm","тёплые"):
                feeling==0?BiographyText("neutral","нейтральные"):BiographyText("strained","напряжённые");
            BoldLabel(page,BiographyText($"My ties today · {closeness}    /    My trust {trust}",
                $"Отношения · {closeness}    /    Моё доверие {trust}"),18,Ink);
        }
        else
            BoldLabel(page,BiographyText("No current assessment of trust or closeness",
                "Оценки доверия и близости пока нет"),18,Ink).Name="contact-unknown";
        PrintLine(page,BiographyText("Days in contact","Дней общения"),book.Familiarity.ToString(UiCulture));
        PrintLine(page,BiographyText("Shared projects","Совместных дел"),book.Cooperation.ToString(UiCulture));
        PrintLine(page,BiographyText("Credit given / received","Признание вклада · моё / ответное"),
            $"{book.RespectGiven} / {book.RespectReceived}");
        PrintLine(page,BiographyText("Differences of opinion","Разногласия"),book.Disagreements.ToString(UiCulture));
        if(line==null) return;
        var why=line.Reason switch
        {
            ContactSource.Editor=>line.CreditedOwner
                ?BiographyText("You edited the two signed pages. The other author credited you.",
                    "Вы собрали выпуск из двух подписанных страниц. Соавтор отметил ваш вклад.")
                :BiographyText("You gave the other author editorial credit for the two pages.",
                    "Вы отметили вклад соавтора в редактуру двух страниц."),
            ContactSource.WorkshopThanks=>BiographyText("Your former group received the acknowledgment of your workshop shift.",
                "Прежняя группа получила подтверждение вашей смены в мастерской."),
            ContactSource.PrivateCall=>BiographyText("You stayed in touch privately after leaving the group.",
                "После выхода из группы вы созвонились лично."),
            ContactSource.CityWork=>BiographyText("You stayed for a shared activity. One day in contact, one project together.",
                "В этот день вы остались после встречи. Совместное занятие вошло в историю один раз."),
            ContactSource.FirstShift=>BiographyText("You shared your first workshop shift after meeting earlier.",
                "После знакомства вы вместе отработали первую смену в мастерской."),
            ContactSource.ReturnShift=>BiographyText("Your former pupil shared the work when you returned.",
                "В первую смену после перерыва вам помог человек, которого вы учили."),
            ContactSource.Lesson=>BiographyText("You taught this session. It counts as work together.",
                "Вы провели занятие. Оно учтено как совместная работа."),
            ContactSource.Endorsement=>BiographyText("You vouched for this person.","Вы поручились за этого человека."),
            ContactSource.SharedSignature=>BiographyText("Both signatures acknowledge the other person’s work.",
                "Обе подписи подтверждают вклад друг друга."),
            ContactSource.Meeting=>BiographyText("You met on this day. It counts once in your contact history.",
                "В этот день вы встречались. В истории общения он учтён один раз."),
            _ when line.Differed=>BiographyText("This entry records a disagreement. Friendship and trust were unchanged.",
                "Мы разошлись во мнениях. Близость и доверие не изменились."),
            _ when line.Worked=>BiographyText("You worked together on this date.","В этот день вы работали вместе."),
            _=>null
        };
        if(why!=null) OverviewLabel(page,why,17,Burgundy).Name="contact-reason";
    }

    private void ShowStoryEvidence(VBoxContainer detail, PersonalCareer career, StoryEntry entry, PassportView visits,
        FinancialTransaction[] payments)
    {
        var print = entry.Event?.Type == IndependentPublication.RecordType
            ? career.Press?.Publication?.Find(e => e.Id == entry.Id) : null;
        var fixtureId = entry.Report?.Fixture ?? entry.AwayDay?.Fixture ?? entry.Trip?.FixtureId ?? entry.Keepsake?.FixtureId ?? entry.Visit?.FixtureId ?? AlbumMatch(entry.Event);
        var match = fixtureId is null ? null : _world.Fixtures.FirstOrDefault(item => item.Id == fixtureId);
        var stamp = visits.Entries.FirstOrDefault(item => item.FixtureId == fixtureId);
        var heading = entry.Heading;
        var picture = (entry.Duty?.Kind, entry.Activity?.Kind) switch
        {
            (CareerDutyKind.ArrangeTravel, _) => TerraceKitArt.Photo("world_station_platform"),
            (CareerDutyKind.EditIssue, _) or (_, PersonalActionKind.Volunteer) => PhaseSixArt.Environment("print-workshop"),
            (_, PersonalActionKind.Study) => TerraceKitArt.Photo("world_station_hall"),
            _ when entry.Contact?.Introduction != null => PhaseSixArt.Environment("print-workshop"),
            _ when entry.Sport != null => StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(entry.Sport.Venue.Value)),
            _ when entry.Event?.Type == CareerAimEntry.Evidence => TerraceKitArt.Photo("hq_native"),
            _ when entry.Event?.Type is RoomLease.Evidence or HouseholdMove.Evidence => TerraceKitArt.Photo("world_station_hall"),
            _ when entry.Kind == StoryKind.Groups => PhaseSixArt.Environment("meeting-room"),
            _ => PhaseSixArt.Environment("01-basement")
        };
        if (match != null)
        {
            heading = FixtureLabel(match);
            picture = entry.AwayDay?.Choice switch
            {
                AwayDayChoice.ScoreDesk => PhaseSixArt.Environment("print-workshop"),
                AwayDayChoice.StationShift => TerraceKitArt.Photo("world_station_platform"),
                AwayDayChoice.AtHome => PhaseSixArt.Environment("01-basement"),
                _ => StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(_world.GroundIdOf(match)?.Value))
            };
        }
        var visit = entry.Commitment == null ? null : career.CityVisits?.Find(v => v.Meeting == entry.Id);
        if (visit != null)
        {
            heading = VisitTitle(visit);
            picture = visit.Activity switch
            {
                CityActivity.SupportersPub => PhaseSixArt.Environment("meeting-room"),
                CityActivity.ClubShop => PhaseSixArt.Environment("02-established"),
                CityActivity.Square => TerraceKitArt.Photo("world_station_hall"),
                CityActivity.Training => StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(visit.Venue)),
                CityActivity.Exhibition => PhaseSixArt.Environment("gallery"),
                CityActivity.PrintTable when visit.Tenancy==null =>
                    visit.Place=="a back room of the station cafe" ? TerraceKitArt.Photo("world_station_hall")
                        : BorrowedPrintTable(visit.Place) ?? TerraceKitArt.Photo("hq_native"),
                _ => visit.Tenancy == null ? TerraceKitArt.Photo("hq_native") : PhaseSixArt.Environment("meeting-room")
            };
        }
        var conversation = career.Conversations?.Find(e=>e.Record==entry.Id);
        var following = career.OtherClubs?.Find(e => e.Record == entry.Id);
        if (following != null)
        {
            var venue = OtherStamp(career,following.FamilyStory.HasValue ? following.Home : following.Away);
            var ground = _world.Fixtures.Single(f => f.Id == venue.FixtureId);
            picture = StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(_world.GroundIdOf(ground)?.Value));
        }
        if (career.Continuity is { } transferMemory && transferMemory.Record==entry.Id)
        {
            var date=OtherStamp(career,transferMemory.Home);
            var original=_world.Fixtures.Single(f=>f.Id==date.FixtureId);
            picture=StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(_world.GroundIdOf(original)?.Value));
        }
        var issued = LongDate(entry.Date);
        MemberPrint(detail, "career-path-print", picture, issued, heading, 234);
        var note = DocumentSurface(detail, match == null ? "document" : "ticket", Sheet, 1, 18, 14);
        var links = new HFlowContainer { Name = "career-path-links" };
        MovedCourtNotice(note, visit?.SaturdayFixture);
        if (visit is { Participants.Count: > 1 })
        {
            var others = visit.Participants.Where(p => p != visit.Host).Select(p => _world.Characters[p].Name);
            OverviewLabel(note,BiographyText("Also there   ·   ","Также на встрече   ·   ") + string.Join(", ",others),18,Ink)
                .Name = "city-others";
        }
        if (visit != null && _simulator.LessonWithHost(visit.Meeting) is { } lessonWithHost)
            CityLessonLink(links, lessonWithHost);
        if (visit != null && _simulator.PreviousWorkWithHost(visit.Meeting) is { } priorWork)
            SharedWorkLink(links,priorWork);
        int? followUpHours = null;
        if (visit != null && _simulator.CityReply(visit) is { } reply)
        {
            OverviewLabel(note,CityReplyText(visit,reply),19,Burgundy);
            if(career.OralHistory?.Find(leaf=>leaf.Visit==visit.Receipt) is { } issue)
            {
                OverviewLabel(note,InterviewCaption(issue),18,Ink).Name="oral-entry";
                PrintTestimony(note,issue,"oral-diary");
            }
            if (reply.Type == CityVisit.FollowUp)
            {
                var job = new EventId(reply.RelatedEntityIds.Last());
                followUpHours = career.Activities.Find(a => a.RecordId == job)?.Hours ??
                    career.Commitments.Find(c => c.RecordId == job)?.Hours;
                SeasonLink(links,BiographyText("After the visit","После встречи"),"city-follow-up",
                    () => OpenLifeSource(job, StoryKind.All));
            }
        }
        void Link(string key, string en, string ru, Action after = null)
        {
            var button = RoomLink(links, BiographyText(en, ru), () =>
            {
                if (key == "day" && match != null && _personalFixture != match.Id)
                {
                    _personalFixture = match.Id;
                    RefreshPersonalCareer();
                }
                if (key == "membership" && entry.Commitment?.OrganizationId is { } id && _careerGroup != id
                    && _simulator.CareerOrganizations().Any(item => item.Id == id))
                {
                    _careerGroup = id;
                    _careerAllPeople = false;
                    RefreshPersonalCareer();
                }
                if (key == "reporting" && entry.Report != null)
                {
                    SelectReporter(career);
                    _pressFixture = entry.Report.Fixture;
                }
                if (key == "sport" && entry.Sport?.Meet is { } meet) SelectMeet(meet.Sport,entry.Sport.Day);
                else if (key == "sport" && entry.Sport != null) SelectCourtPage(entry.Sport.Slot().IsShift, entry.Sport.Day, hall: entry.Sport.Hall != null);
                if (key == "shirt-counter" && career.ShirtSlips?.Find(s => s.Record ==
                    (career.KitReports?.Find(r => r.Record == entry.Id)?.Trace ?? entry.Id)) is { } shirt)
                {
                    _shirtClaim = shirt.Piece.Claim;
                    _ticketChoice = shirt.Ticket;
                }
                if (key == "ticket-box" && career.TicketGifts?.Find(g => g.Receipt == entry.Id) is { } gift)
                    _ticketChoice = gift.Stub.Id;
                if (key == "ticket-box" && career.Charity?.Auctions.FirstOrDefault(a =>
                        a.Registration == entry.Id || a.Result?.Record == entry.Id) is { } source)
                    _ticketChoice = source.Stub.Id;
                VisitStorySource(key);
                after?.Invoke();
            });
            button.Name = "career-source-" + key;
            button.ThemeTypeVariation = TerraceDesign.PaperLink;
        }
        if (match != null)
        {
            var (ground, city) = _world.VenueOf(match);
            BoldLabel(note, $"{MatchDate(match.Date)}   /   {ground}   /   {AtlasCityLabel(city)}", 19, Burgundy);
            Rule(note, Burgundy, 2);
            var matchLine = Columns(note);
            if (_world.Clubs.TryGetValue(match.HomeClubId, out var home)) ClubPrint(matchLine, home, 60);
            if (_world.Clubs.TryGetValue(match.AwayClubId, out var away)) ClubPrint(matchLine, away, 60);
            var outcome = EditorialLabel(matchLine, entry.Heading, 26, Ink);
            outcome.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            outcome.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            if (stamp?.Score is { } score)
            {
                var result = BoldLabel(matchLine, score, 32, Burgundy);
                result.AutowrapMode = TextServer.AutowrapMode.Off;
                result.AddThemeFontOverride("font", _figureFont);
            }
            AlbumProof(note,entry.Event,career);
            if (entry.Keepsake is { } keepsake)
            {
                if (keepsake.Source is { } fact) MemorySourceLine(note,fact,"story-memory",true);
                OverviewLabel(note, keepsake.Caption, 19, Ink).Name="story-memory-caption";
            }
            if(entry.Witness is { } witness)
            {
                var wanted=CharacterName(witness.Reader)+"   /   "+KeepsakeLabel(witness.Proposal);
                BoldLabel(note,wanted,18,Burgundy).Name="page-source";
                OverviewLabel(note,witness.Joint
                    ? BiographyText("One hour comparing notes, one filing. Both names are in your passport.",
                        "Час на сверку впечатлений, час на запись. В паспорте обе подписи.")
                    : BiographyText("You filed the result alone. They'll wait for another shared match before asking again.",
                        "Вы записали счёт отдельно. Собеседник предложит снова обменяться впечатлениями после общего матча."),17,Ink);
            }
            if (entry.AwayDay is { } plan)
            {
                if(plan.Result==AwayDayResult.FiledScore && plan.Outcome==entry.Id && match?.Result is {} final)
                {
                    BoldLabel(note,$"{FixtureLabel(match)}   /   {final.HomeGoals}–{final.AwayGoals}",19,Burgundy).Name="score-desk-result";
                    OverviewLabel(note,BiographyText("Private portfolio · written from the result sheet. No stadium visit.",
                        "Личное портфолио · по протоколу игры. Без посещения стадиона."),17,Ink);
                }
                if (plan.Group is { } party) BoldLabel(note, OrganizationName(party), 18, Ink);
                if (plan.Decision == entry.Id)
                {
                    PrintLine(note, BiographyText("Time reserved", "Время в плане"), CareerUi("hours-short", plan.Journey?.TotalHours() ?? PersonalAwayDay.Hours(plan.Choice)));
                    if (plan.Result == null) Link("day", "Plan for this day", "План на этот день");
                }
            }
            if (entry.Trip is { Scarf:{ } scarf } garment && (entry.Id==garment.OutcomeId || entry.Id==garment.BookedId))
            {
                var job=_world.GoodsRuns.First(g=>g.Id==scarf.Run);
                var sample=new Control { Name="scarf-proof", CustomMinimumSize=new Vector2(0,148),
                    MouseFilter=MouseFilterEnum.Ignore, AccessibilityName=GoodsLabel(job) };
                sample.SetMeta("serial",scarf.Item.ToString());
                sample.SetMeta("revision",scarf.Revision);
                sample.Draw+=()=>PaintGoods(sample,job.Proof,job.Rate,job.Tribute);
                note.AddChild(sample);
                OverviewLabel(note,ScarfReceipt(scarf),18,Burgundy).Name="scarf-worn";
                if (entry.Id==garment.OutcomeId && scarf.End?.Result==ScarfResult.Worn)
                {
                    if (scarf.Repair is { } past)
                        OverviewLabel(note,MendReceipt(scarf.Item,past),18,Ink).Name="scarf-mended";
                    else if (_simulator.PreviewScarfMend(garment.Id) is { } mend)
                        RoomLink(note,BiographyText($"Mend scarf · 1 h · {mend.Before} → {mend.After}/100",
                            $"Заштопать шарф · 1 ч · {mend.Before} → {mend.After}/100"),()=>RunCareerAction(()=>
                        {
                            _simulator.MendScarf(garment.Id,mend);
                            return MendReceipt(scarf.Item,mend);
                        },"career-path-events")).Name="scarf-mend";
                    else if (ScarfTrip.LastWear(career,scarf.Item)?.Id==garment.Id)
                        OverviewLabel(note,BiographyText("Mend on a later day with an hour at home, before packing again.",
                            "Заштопать можно со следующего дня за час дома, пока шарф не собран в дорогу."),17,Ink);
                }
            }
            if (entry.Trip?.Voice is {} choice && (entry.Event?.Type is VoiceChoice.Listening or VoiceChoice.Joining ||
                entry.Trip.OutcomeId==entry.Id) &&
                _world.ChantPlans.Find(c=>c.Id==choice.Chorus) is {Outcome:{} performance} chorus &&
                _world.MatchdayPlans.Find(p=>p.Id==chorus.AttendancePlanId)?.Outcome is {} attendanceSheet)
            {
                var who=_world.Career.CharacterId;
                string status=performance.Voices.Contains(who) ? BiographyText("Sang with the group","Мой голос в хоре") :
                    attendanceSheet.Attendees.Contains(who) ? BiographyText("Listened with the group","В секторе · без пения") :
                    BiographyText("Outside the group section","Вне сектора группы");
                var record=OverviewLabel(note,ChantName(chorus.MotifId,chorus.MotifName)+" · "+status+"\n"+
                    BiographyText("Voices ","Голосов ")+performance.Voices.Count+"/"+attendanceSheet.Attendees.Count+
                    " · "+ChantUi("performance-"+performance.Performance)+" · "+performance.CrowdIntensity+"/100",18,Burgundy);
                record.Name="voice-result";
                record.SetMeta("source",performance.HistoryId.Value.ToString("N"));
            }
            if (entry.Trip is { Crossing:{} crossing } moved && (entry.Id==moved.BookedId || entry.Id==moved.OutcomeId))
                OverviewLabel(note,CrossingTitle(crossing),18,Ink).Name="wharf-diary";
            if (entry.Event?.Type==IntervalMeeting.Settlement && entry.Trip?.Interval is {End.Result:IntervalResult.Met} reunion &&
                entry.Trip.Crossing?.OldNeighbours(_world,career.CharacterId,reunion.Peer)==true)
                OverviewLabel(note,BiographyText("From North Bank to Wharf Park. Meeting again brought you closer.",
                    "От North Bank до Wharf Park. Новая встреча укрепила доверие."),18,Ink).Name="wharf-reunion";
            if (entry.Event?.Type == IntervalMeeting.Settlement && entry.Trip?.Interval?.End is { } interval)
                OverviewLabel(note,IntervalText(interval.Result),19,Burgundy).Name="interval-outcome";
            if (entry.Event?.Type is IntervalMeeting.Invitation or IntervalMeeting.Settlement &&
                entry.Trip?.Interval is { Programme:{ } page } conversationAtMatch)
            {
                var text = entry.Event.Type == IntervalMeeting.Invitation
                    ? BiographyText("I offered to show my match notes.", "Договорились обсудить запись о матче сборных.")
                    : conversationAtMatch.End?.Result == IntervalResult.Met
                        ? BiographyText("We compared our accounts of the friendly. Their trust grew.",
                            "Сверили впечатления о матче сборных. Доверия стало больше.")
                        : BiographyText("We missed each other. My notes stayed private.", "Разминулись. Запись осталась у меня.");
                OverviewLabel(note,text,18,Ink).Name = "interval-page-outcome";
                SeasonLink(links,BiographyText("National match notes","Запись о матче сборных"),"interval-national-page",
                    () => SectionJournal(page.Page));
                SeasonLink(links,BiographyText("My side","За кого болели"),"interval-national-side",
                    () => SectionJournal(page.Choice));
            }
            if (entry.Event?.Type is not (IntervalMeeting.Settlement or IntervalMeeting.Invitation) &&
                entry.Trip?.Welcome is { } shift)
            {
                if (entry.Event.Type == WelcomeShift.Settlement)
                    OverviewLabel(note,WelcomeText(shift.End?.Result),19,Burgundy).Name="welcome-outcome";
                else if (entry.Event.Type != WelcomeShift.Signup)
                    PrintLine(note,BiographyText("Welcome desk","Встреча зрителей"),WelcomeText(shift.End?.Result));
            }
            if (entry.Trip?.Stay is { } stay && entry.Trip.BookedId==entry.Id)
                StayTerms(note,stay,"stay-history");
            if(entry.Trip?.Morning is {} later && later.Entry==entry.Id)
                BoldLabel(note,MorningTerms(later),18,Burgundy).Name="morning-change-record";
            else if (entry.Trip is { } returned && PersonalRefund.Closed(returned))
            {
                var credit = ReturnedFare(returned);
                PrintLine(note, OverviewDate(credit.Day) + " · " + TripResultText(returned.Result.Value), Money(credit.Amount));
            }
            else if (entry.Trip is { } ticket && ticket.BookedId == entry.Id)
            {
                PrintLine(note, BiographyText("Time reserved", "Время на матч"), CareerUi("hours-short", ticket.Hours+(ticket.Morning?.Moved ?? 0)));
                if (ticket.Result is null && _simulator.UpcomingPersonalFixtures().Any(item => item.Id == match.Id))
                    Link("day", "Booked match", "Матч в расписании");
            }
            if (entry.Report != null)
            {
                if (print != null)
                {
                    OverviewLabel(note,PrintReceipt(print),19,Ink);
                    if (print.Series != null) PrintSeriesProof(note,print.Series,"print-series-source");
                    if (print.Trade is { } work) OverviewLabel(note,TradeTerms(work,entry.Report),17,Ink);
                    PrintLine(note,BiographyText("Business till","Касса дела"),Money(print.Till));
                }
                OverviewLabel(note, entry.Report.Copy,19,Ink);
                Link("reporting","Open the original","Открыть оригинал");
            }
            if (stamp != null)
            {
                var company = stamp.OrganizationId == null ? BiographyText("Independently", "Самостоятельно") : stamp.With;
                OverviewLabel(note, BiographyText("Passport stamp", "Штамп в паспорте") + "   ·   " + company, 19, Ink);
                if (entry.Keepsake?.Source?.Kind != MatchMemoryKind.ReturnVisit)
                    Link("travel-book", "Find stamp", "Найти штамп", () => _showStoryStamp?.Invoke(stamp.FixtureId));
                if (entry.Trip is { } paidTicket) AddPersonalStandLink(links,career,paidTicket,match);
                else if (entry.AwayDay?.Outcome == entry.Id)
                    AddStandVisitLink(links,match,() => _simulator.ReadPartyStand(career.CharacterId,entry.Id));
            }
            else
                OverviewLabel(note, BiographyText("No attendance stamp.", "Отметки о посещении нет."), 18, MutedInk);
        }
        else if (entry.Duty is { } duty && _world.Organizations.TryGetValue(duty.Group, out var group)
            && group.Members.TryGetValue(career.CharacterId, out var status) && WorldState.IsCurrentMember(status))
        {
            RenderCareerDutyReceipt(ColumnBody(note), duty);
            if (entry.Issue is { } issue)
            {
                var read = RoomLink(links, BiographyText("Read issue", "Читать номер"), () =>
                {
                    ClearChildren(detail);
                    var back = RoomLink(detail, BiographyText("← Entry", "← К записи"), () =>
                    {
                        ClearChildren(detail);
                        ShowStoryEvidence(detail, career, entry, visits, payments);
                        FocusCareer("career-read-issue");
                    }, arrow: false);
                    back.Name = "career-issue-return";
                    var number = _simulator.FanzineIssuesOf(group.Id).TakeWhile(item => item.Id != issue.Id).Count() + 1;
                    var plate = BuildEditionPlate(detail, "career-issue", 1f);
                    FillEditionPlate(plate, issue, number, OrganizationName(group.Id));
                    back.GrabFocus();
                });
                read.Name = "career-read-issue";
                read.ThemeTypeVariation = TerraceDesign.PaperLink;
            }
            if (_journalDesk.Pages.ContainsKey("duties"))
                Link("duties", "Group duties", "Поручения", () => _showStoryDuty?.Invoke(duty));
        }
        else if (entry.Commitment is { } role)
        {
            if (role.OrganizationId is { } id && _world.Organizations.TryGetValue(id, out var organization))
                BoldLabel(note, OrganizationName(organization.Id), 22, Burgundy);
            var colleague = role.Counterpart ?? role.Partner?.Pupil ?? role.OpeningPair?.Peer;
            if (colleague is { } person && _world.Characters.TryGetValue(person, out var other))
            {
                var witness = Columns(note);
                AddCareerPortrait(witness, other, 98);
                var contact = ColumnBody(witness);
                EditorialLabel(contact, other.Name, 24, Ink);
                if (role is { Kind: CareerCommitmentKind.MeetSupporter, Subject: not null } &&
                    _simulator.PersonalMeetingStamp(role.RecordId, career.CharacterId) is { } shared)
                {
                    OverviewLabel(contact, CareerRecordText(role, career.CharacterId, entry.Event.Description), 18, Ink)
                        .Name = "career-guest-visit";
                    OverviewLabel(contact, shared.Ground, 17, MutedInk);
                    Link("travel-book", "My stamp", "Мой штамп", () => _showStoryStamp?.Invoke(shared.FixtureId));
                }
                else if (role.Kind is CareerCommitmentKind.Mentor or CareerCommitmentKind.VouchForTrainee or CareerCommitmentKind.MatchDebrief or CareerCommitmentKind.ShareHistory or CareerCommitmentKind.Contribute
                    || role.Kind == CareerCommitmentKind.MeetSupporter && role.Subject == null && entry.Event.RestrictedTo is { Count: 0 })
                {
                    if (career.InterestSessions?.Any(s=>s.Meeting==role.RecordId)!=true &&
                        career.Folios?.Any(f=>f.Entry(career).Id==role.RecordId)!=true)
                        OverviewLabel(contact, CareerRecordText(role, career.CharacterId, entry.Event.Description), 18, Ink);
                }
                if (_world.Relationships.LastOrDefault(item => item.From == career.CharacterId && item.To == person && item.IsKnown) is { } tie)
                    PrintLine(contact, BiographyText("My trust today", "Моё доверие сегодня"), tie.Trust.ToString(UiCulture));
            }
            if (role.Partner!=null || role.OpeningPair!=null)
            {
                bool returned = role.Partner!=null;
                var shiftSource = role.Partner?.Lesson ?? role.OpeningPair.Conversation;
                var cost = role.Partner?.Cost ?? role.OpeningPair.Cost;
                OverviewLabel(note,BiographyText($"Shared workload   ·   health −{cost} instead of −{2*cost}",
                    $"Смена вдвоём   ·   здоровье −{cost} вместо −{2*cost}"),18,Ink).Name="shift-colleague";
                RoomLink(note,returned ? BiographyText("Original lesson","К занятию до смены")
                    : BiographyText("First conversation","К знакомству"),()=>OpenLifeSource(shiftSource,StoryKind.Groups))
                    .Name="shift-source";
                if (returned && _simulator.CanReviewShift(role))
                {
                    var pupil = role.Partner.Pupil;
                    var shiftGroup = role.OrganizationId.Value;
                    var until = MatchDate(DateOnly.FromDayNumber(Math.Min(DateOnly.MaxValue.DayNumber,role.On.DayNumber+28)));
                    OverviewLabel(note,BiographyText($"A follow-up with {CharacterName(pupil)} is possible through {until}.",
                        $"До {until} можно ещё раз позаниматься с {CharacterName(pupil)}."),17,Ink);
                    RoomLink(note,BiographyText("Review the shift together · 2h","Разобрать смену вместе · 2 ч"),
                        ()=>RunCareerAction(()=>
                        {
                            if (!_simulator.CanReviewShift(role)) return BiographyText("Recheck availability.","Проверьте доступность занятия.");
                            var summary = _simulator.DoCareerChoice(CareerCommitmentKind.Mentor,shiftGroup,pupil);
                            return CareerRecordText(career.Commitments[^1],career.CharacterId,summary);
                        })).Name="shift-review";
                }
            }
            if (role.Reunion is { } reunion)
            {
                void Source(EventId id,string key)
                {
                    var stamp = _world.PassportStamps.First(s => s.HistoryId == id && s.CharacterId == career.CharacterId);
                    var fixture = _world.Fixtures.First(f => f.Id == stamp.FixtureId);
                    var score = fixture.Result is { } result ? $"  {result.HomeGoals}–{result.AwayGoals}" : "";
                    var line = MatchDate(stamp.Date) + " · " + stamp.Ground + "\n" + FixtureLabel(fixture) + score;
                    var link = SeasonLink(note,line,key,() => OpenLifeSource(PersonalVisitRecord(career,stamp),StoryKind.Matches));
                    link.Alignment = HorizontalAlignment.Left;
                    link.SetMeta("stamp",id.Value.ToString());
                }
                Source(reunion.First,"reunion-first");
                Source(reunion.Later,"reunion-later");
                RoomLink(note,BiographyText("Earlier conversation","Предыдущий разговор"),
                    () => OpenLifeSource(reunion.Contact,StoryKind.Groups)).Name = "reunion-contact";
            }
            if (role.Copy is { } copy)
            {
                RoomLink(note, BiographyText("Signed issue", "Подписанный номер"),
                    () => OpenLifeSource(copy.Duty, StoryKind.Groups)).Name = "copy-source-issue";
                if (copy.Visit is { } stampId && _world.PassportStamps.FirstOrDefault(s =>
                    s.HistoryId == stampId && s.CharacterId == career.CharacterId) is { } sourceStamp)
                {
                    var matchRecord = PersonalVisitRecord(career,sourceStamp);
                    RoomLink(note, BiographyText("My visit", "Моё посещение") + " · " + MatchDate(sourceStamp.Date),
                        () => OpenLifeSource(matchRecord, StoryKind.Matches)).Name = "copy-source-stamp";
                }
            }
            if (role.Lead is { } message)
            {
                OverviewLabel(note,IntroductionText(role),18,Ink).Name="introduction-result";
                RoomLink(note,BiographyText("Earlier conversation","Предыдущий разговор"),
                    ()=>OpenLifeSource(message.Prior,StoryKind.Groups)).Name="introduction-origin";
            }
            if (career.Folios?.Find(f=>f.Entry(career).Id==entry.Id) is { } edition)
            {
                BoldLabel(note,CharacterName(career.CharacterId)+"   +   "+CharacterName(edition.Reader),18,Burgundy).Name="folio-byline";
                void Source(EventId id,string key)
                {
                    var sheet=career.WitnessPages.Single(w=>w.Page==id);
                    var item=career.Keepsakes.Single(k=>k.HistoryId==id);
                    RoomLink(note,item.Caption,()=>OpenLifeSource(sheet.Entry(career,item.Caption).Id,StoryKind.Matches)).Name=key;
                }
                Source(edition.First,"folio-first");
                Source(edition.Second,"folio-second");
            }
            if (career.InterestSessions?.Find(s=>s.Meeting==entry.Id) is { } topicMeeting)
            {
                InterestLinks(note,topicMeeting);
                SeasonLink(links,BiographyText("Original goal","Исходная цель"),"interest-plan",()=>OpenLifeSource(topicMeeting.Plan));
            }
            Link("membership", "Group and people", "Группа и люди", () =>
            {
                if (colleague is { } target && role.OrganizationId == _careerGroup)
                    _showStoryPerson?.Invoke(target);
            });
        }
        else if (entry.Exchange is { } programmes)
            ShowCityExchange(note, links, programmes);
        else if (entry.Hall is { } pass)
            SectionProof(note,links,career,pass,entry.Id,entry.Contact);
        else if (entry.Event?.Type==ShirtTransfer.Evidence &&
            career.ShirtTransfers?.Find(s=>s.Receipt==entry.Id) is { } transfer)
        {
            PrintLine(note,LongDate(transfer.On),SaleTitle(transfer));
            PrintLine(note,BiographyText("Buying fund","Касса скупки"),Money(transfer.TillBefore)+" → "+Money(transfer.TillBefore-transfer.Paid));
            SeasonLink(links,BiographyText("Original purchase","Исходная покупка"),"resale-purchase",()=>SectionJournal(transfer.Purchase));
            SeasonLink(links,BiographyText("Register result","Ответ реестра"),"resale-trace",()=>SectionJournal(transfer.Search));
        }
        else if (entry.Event?.Type == KitReport.Evidence &&
            career.KitReports?.Find(r => r.Record == entry.Id) is { } kitReply)
        {
            PrintLine(note,LongDate(kitReply.On),KitHeadline(kitReply));
            OverviewLabel(note,KitConclusion(kitReply),19,Ink).Name = "kit-conclusion";
            SeasonLink(links,BiographyText("Original issue sheet","Ведомость выдачи"),"kit-maker",
                () => OpenLifeSource(kitReply.Trace));
            Link("shirt-counter","Inspect shirt","Осмотреть футболку");
        }
        else if (entry.Event?.Type is ShirtSlip.Checked or ShirtSlip.Bought &&
            career.ShirtSlips?.Find(s => s.Record == entry.Id) is { } receipt)
        {
            PrintLine(note, LongDate(receipt.On),ShirtLabel(receipt.Piece.Claim));
            if (receipt.Document != null)
                OverviewLabel(note,ShirtVerdict(receipt.Piece.Assess(receipt.Document)),19,Burgundy);
            Link("shirt-counter","Inspect shirt","Осмотреть футболку");
        }
        else if (entry.Event?.Type==ProgrammeMove.Evidence &&
            career.Programmes?.Find(m=>m.Record==entry.Id) is { } issueMove)
        {
            PrintLine(note,LongDate(issueMove.On),ProgrammeHeading(issueMove));
            SeasonLink(links,BiographyText("Inspect programme","Открыть программку"),"programme-original",
                ()=>OpenProgrammeFair(issueMove.Item.Serial));
            if (issueMove.Previous is { } priorReceipt)
                SeasonLink(links,BiographyText("Previous receipt","Предыдущая запись"),"programme-prior",()=>OpenLifeSource(priorReceipt));
            if (issueMove.Legacy is { } familyProof)
            {
                SeasonLink(links,BiographyText("Family colours","Семейная история"),"programme-family",()=>OpenLifeSource(familyProof.Origin));
                SeasonLink(links,BiographyText("Family visit","Встреча с семьёй"),"programme-visit",()=>OpenLifeSource(familyProof.Release));
            }
        }
        else if (entry.Event?.Type == TicketGift.Given)
        {
            PrintLine(note, LongDate(entry.Date),entry.Heading);
            Link("ticket-box","Gift receipt","Дарственная");
        }
        else if (entry.Event != null && StubAuction.Private(entry.Event.Type))
        {
            PrintLine(note,LongDate(entry.Date),entry.Heading);
            Link("ticket-box","Tickets and court fund","Билеты и фонд площадки");
        }
        else if (entry.Event?.Type == SportingMemory.Evidence &&
            career.SportingMemories?.Find(m => m.Entry(career).Id == entry.Id) is { } favourite)
            SportingMemoryDetail(note,links,favourite);
        else if (entry.Event?.Type is GuestTicket.Ordered or GuestTicket.Resolved &&
            career.GuestTickets?.Find(g=>g.Record==entry.Id || g.Result?.Record==entry.Id) is {} guestJourney &&
            GuestMatch.Find(guestJourney.Number) is {} guestMatch)
        {
            PrintLine(note,MatchDate(guestMatch.Day),BiographyText(guestMatch.Match,guestMatch.MatchRu));
            PrintLine(note,BiographyText("Personal travel","Личный проезд"),Money(guestMatch.Journey));
            Link("guest-edition","Open the match notice","Условия входа на матч",()=>OpenPersonalReport(-guestMatch.Number));
        }
        else if (entry.Sport is { } session)
        {
            PrintLine(note, MatchDate(session.Day), _world.Venues[session.Venue].Name);
            var slot = session.Slot();
            PrintLine(note, slot.IsCup || session.Meet != null ? BiographyText("Referee", "Судья") : BiographyText("Instructor", "Тренер"),
                slot.Instructor.Badge);
            if (session.Meet != null) ReadMeet(note,session,entry.Id == session.Record);
            if (session.Assessment != null) HallDecision(note, session, entry.Id == session.Record);
            if (session.Hall is { } hall) HallTerms(note, hall, entry.Id == session.Record ? session.Result : null);
            if (session.Shift != null) CourtAttendance(note, session.Shift,
                entry.Id == session.Record && session.Result == CourtResult.Completed);
            else if (session.Round != null && session.Record == entry.Id) CupScorecard(note, career, session);
            else if (session.Entered != null) CupRoster(note, career.CharacterId, session.Entered);
            Link("sport", "Court timetable", "Расписание занятий");
        }
        else if (entry.Activity is { } activity)
        {
            if (activity.Kind==PersonalActionKind.Rest &&
                career.RestPlans?.Find(p=>p.On==activity.On && p.Result==RestOutcome.Taken) is { } planned)
            {
                PrintLine(note,BiographyText("Set aside on","Запланировано"),OverviewDate(planned.Booked));
                PrintLine(note,BiographyText("Condition","Здоровье"),$"{planned.Before} → {planned.After}");
            }
            if (activity.Kind == PersonalActionKind.Study)
                PrintLine(note, BiographyText("Logistics sessions to date", "Занятий по логистике на сегодня"),
                    $"{career.EducationSessions} / {PersonalCareer.EducationTarget}");
            if (activity.ReportNumber is { } number && Matchbook.First.Sheet(number) is { } report)
            {
                PrintLine(note, BiographyText("Ground in the report","Стадион по протоколу"), BookCaption(report));
                Link("matchbook", "Read the match report", "Открыть протокол", () => OpenPersonalReport(number));
            }
            if (activity.Kind == PersonalActionKind.Volunteer)
                PrintLine(note, BiographyText("Workshop weeks to date", "Недель практики на сегодня"),
                    _simulator.CareerPractice().WorkshopWeeks.ToString(UiCulture));
            Link("day", "Today's schedule", "План на сегодня", () => FocusCareer("act-" + activity.Kind));
        }
        else if (entry.Event?.Type==OfficePreference.Evidence && career.OfficeChoices?.Find(r=>r.Entry(career).Id==entry.Id) is { } officeChoice)
        {
            OverviewLabel(note,OfficeReplyCaption(officeChoice),18,Ink);
            Link("membership","Group and people","Группа и люди");
        }
        else if(entry.Event?.Type==ContactRepair.Evidence && career.ContactRepairs?.Find(t=>t.Entry(career).Id==entry.Id) is { } call)
        {
            BoldLabel(note,RepairTitle(call.Reader),19,Burgundy);
            OverviewLabel(note,call.Reunion==null
                ? BiographyText("Two hours on the phone after a late account. The original promise stays on record.",
                    "Двухчасовой разговор после запоздалого письма. Первое обещание осталось в дневнике.")
                : BiographyText("You talked after another shared match.","Вы поговорили после нового общего матча."),18,Ink);
            BuildRepairOffer(note,call.Reader,"story");
        }
        else if(entry.Event?.Type==PromisedAccount.Evidence && career.LetterAt(entry.Id) is { } letter)
        {
            OverviewLabel(note,LetterSource(letter.Request),18,Ink);
            if(letter.Missed!=null && career.LastBreach(letter.Request.Reader)==letter &&
                entry.Event.Description is nameof(AccountStep.Late) or nameof(AccountStep.Missed))
                BuildRepairOffer(note,letter.Request.Reader,"story");
            OverviewLabel(note,BiographyText("Deadline · ","Срок · ")+LongDate(letter.Request.Due),17,MutedInk);
            if(entry.Event.Description is nameof(AccountStep.Kept) or nameof(AccountStep.Late))
                OverviewLabel(note,letter.Copy,18,Ink).Name="account-original";
            if(entry.Event.Description==nameof(AccountStep.Missed))
                OverviewLabel(note,BiographyText("They waited for your account. Trust fell.",
                    "Человек ждал вашего рассказа. Доверие снизилось."),17,Burgundy);
            Link("day","Work and match","Работа и матч");
        }
        else if (entry.Event?.Type==ParcelNotice.Evidence && career.ParcelLoss is { } loss)
        {
            OverviewLabel(note,ParcelCaption(loss),18,Burgundy).Name="parcel-journal";
            Link("day","Work schedule","График работы",()=>FocusCareer("work-"+career.Employment));
        }
        else if (entry.Event?.Type==CivilPosting.Evidence && career.Postings?.Find(p=>p.Entry(career).Id==entry.Id) is { } post)
        {
            var left=career.WorkChanges?.Find(c=>c.Day>post.Signed && c.Day<career.PostingEnd(post));
            if(left!=null)
                OverviewLabel(note,BiographyText("Schedule changed on ","График изменился ")+LongDate(left.Day),18,Burgundy);
            else OverviewLabel(note,PostingCaption(post),18,Ink);
            PrintPostingWork(note,post);
            Link("day","Work schedule","График работы",()=>FocusCareer("work-"+career.Employment));
        }
        else if (entry.Event?.Type == StandBallot.Record && _simulator.ReviewOfMyAnswer(entry.Id) is { } verdict)
        {
            var line = OverviewLabel(note, HearingSummary(verdict), 18, Burgundy);
            line.Name = "stand-personal-verdict";
            line.SetMeta("source", verdict.Evidence().Id.Value.ToString());
        }
        else if (entry.Event?.Type == "PersonalShiftChanged"
            && career.WorkChanges?.FirstOrDefault(change => change.RecordId == entry.Id) is { } shift)
        {
            Link("day", "Today's schedule", "План на сегодня", () => FocusCareer("work-" + shift.After));
        }
        else if (entry.Event?.Type == SelfRecord.Evidence &&
            career.Descriptions?.Find(x => x.Entry(career).Id == entry.Id) is { } disclosure)
        {
            if (disclosure.Particulars is { Closed:false } leaf)
            {
                string Show(string[] values)=>values.Length==0?BiographyText("Unspecified","Не указано"):string.Join(", ",values);
                OverviewLabel(note,BiographyText("Citizenships · ","Гражданства · ")+Show(leaf.Citizenships),18,Ink).Name="filed-citizenships";
                CitizenshipLines(note,"filed-official",disclosure.Day,leaf.Citizenships);
                if (_simulator.EarlierCitizenships(disclosure) is { } amendment)
                {
                    void Changes(string key, string en, string ru, IEnumerable<string> terms)
                    {
                        var words = string.Join(", ", terms);
                        if (words.Length > 0) OverviewLabel(note, BiographyText(en, ru) + " · " + words, 17, Ink).Name = key;
                    }
                    Changes("filed-added", "Added to my record", "Добавлено в запись", amendment.Added);
                    Changes("filed-removed", "Removed from my record", "Убрано из записи", amendment.Removed);
                    Changes("filed-renamed", "Wording", "Написание",
                        amendment.Spelling.Select(s => s.Before + " → " + s.After));
                    SeasonLink(links, BiographyText("Earlier record · ", "Прежняя запись · ") +
                        amendment.Filed.ToString("dd.MM.yyyy"), "filed-prior", () => OpenLifeSource(amendment.Previous));
                }
                OverviewLabel(note,BiographyText("Ancestry · ","Происхождение · ")+Show(leaf.Ancestries),18,Ink).Name="filed-ancestry";
            }
            if (disclosure.Description is { } details)
            {
                if (details.BirthCity is { } home && Matchbook.First.Places.FirstOrDefault(c => c.Id == home) is { } town)
                {
                    var sheet = Matchbook.First.Reports.First(s => s.Venue == town.Key || Matchbook.First.Team(s.Home).City == town.Key);
                    Link("birthplace", "Find birthplace in the atlas", "Найти место рождения в атласе", () => OpenPersonalReport(sheet.Number));
                }
                if (details.PrivateNames is { } names)
                {
                    if (names.Full.Length>0) PrintLine(note,BiographyText("Private name","Личное имя"),names.Full);
                    if (names.InEnglish!=null) PrintLine(note,BiographyText("English spelling","Написание на английском"),names.InEnglish);
                    if (names.InRussian!=null) PrintLine(note,BiographyText("Russian spelling","Написание на русском"),names.InRussian);
                    if (names.Hometown.Length>0) PrintLine(note,BiographyText("Hometown","Родной город"),names.Hometown);
                }
                if (details.OriginCountry is { } origin)
                    PrintLine(note,BiographyText("Country of origin","Страна происхождения"),origin);
                if (details.PreviousHomes is {Length:>0} addresses)
                {
                    BoldLabel(note,BiographyText("Earlier homes · my account","Прежние места жительства · из воспоминаний"),17,Burgundy).Name="former-caption";
                    int i=0;
                    foreach (var address in addresses)
                        OverviewLabel(note,$"{address.From}–{address.Until}   /   {address.City} · {address.Country}",18,Ink)
                            .Name="former-entry-"+i++;
                }
                foreach (var (key, value) in new[] {
                    (BiographyText("Birthplace","Место рождения"),details.Birthplace),
                    (BiographyText("Nationality","Национальная идентичность"),details.Nationality),
                    (BiographyText("Ethnic identity","Этническая идентичность"),details.Ethnicity),
                    (BiographyText("Local ties","Близкое место"),details.Region),
                    (BiographyText("Cultures","Культуры"),string.Join(", ",details.Cultures)),
                    (BiographyText("Attachment","Связь"),details.Belonging==LocalIdentity.Unspecified?"":Places()[(int)details.Belonging]),
                    (BiographyText("Religious affiliation","Вероисповедание"),details.Affiliation),
                    (BiographyText("Tradition","Традиция"),details.Tradition),
                    (BiographyText("Observance","Практика"),details.Practice) })
                    if (value.Length>0) PrintLine(note,key,value);
            }
            if (disclosure.View is { } held)
            {
                var levels = _russian ? new[] {"Низкая","Средняя","Высокая"} : new[] {"Low","Medium","High"};
                if (disclosure.Reflection is { } source)
                {
                    OverviewLabel(note,ReflectionCaption(source),18,Burgundy).Name="shift-source";
                    OverviewLabel(note,source.Choice==ReflectionChoice.SetAside
                        ? BiographyText("Kept my view, gave it less weight.","Сохранил позицию, спор стал менее важен.")
                        : BiographyText("Reconsidered after our shared shift.","Пересмотрел позицию после общей смены."),17,Ink);
                }
                if(held.InstructBallot)
                    OverviewLabel(note,BiographyText("Instruction for eligible group ballots","Поручение для голосований группы"),17,Burgundy);
                PrintLine(note,BiographyText("Importance","Важность"),levels[(int)held.Salience]);
                PrintLine(note,BiographyText("Confidence","Уверенность"),levels[(int)held.Confidence]);
            }
            Link("personal-profile","Current profile","Текущий профиль");
        }
        else if (entry.Event?.Type==CareerPortrait.Evidence &&
            career.Portraits?.Find(p=>p.Entry(career).Id==entry.Id) is { } recorded)
        {
            PrintLine(note,LongDate(recorded.Day),PortraitCaption(recorded.Number));
            if (recorded.Number!=0) HistoricPlate(note,recorded.Number);
            Link("personal-profile","Profile","Профиль");
        }
        else if (entry.Event?.Type == Nameplate.Evidence &&
            career.Names?.Find(x => x.Entry(career).Id == entry.Id) is { } card)
        {
            PrintLine(note,BiographyText("Signature","Подпись"),SignatureText(card));
            PrintLine(note,BiographyText("Source","Основание"),NameOriginText(card.Origin));
            if (card.Origin is NameOrigin.Stand or NameOrigin.OnTheRoad or NameOrigin.Archivist)
                Link("travel-book","Passport","Паспорт");
            if (card.Origin == NameOrigin.Reporter) Link("reporting","Reporting","Репортажи");
        }
        else if (entry.Event?.Type == CareerAimEntry.Evidence
            && career.Aims?.Find(a => a.Record == entry.Id) is { } aim)
        {
            if (aim.Aim != CareerAim.None)
            {
                BoldLabel(note,BiographyText("FROM TODAY'S RECORDS","ПО ЗАПИСЯМ НА СЕГОДНЯ"),17,Burgundy);
                OverviewLabel(note,PersonalDirection(career,aim.Aim),18,Ink);
            }
            if (aim.Aim is CareerAim.Grounds or CareerAim.Archive)
                Link("travel-book","Passport","Паспорт");
            else if (aim.Aim is CareerAim.Mentor or CareerAim.Return or CareerAim.Artwork)
                Link("membership","Group and people","Группа и люди");
            else if (aim.Aim is CareerAim.Press or CareerAim.Specialist && _careerMode.FindChild("career-duties",true,false) != null)
                Link("duties","Group duties","Поручения");
            else Link("day","Work and match","Работа и матч");
        }
        else if (entry.Event?.Type == RoomLease.Evidence && career.Leases?.Find(l => l.Record == entry.Id) is { } lease)
        {
            var signed = RoomLease.Price(lease.Kind);
            PrintLine(note,BiographyText("Weekly difference","Разница за неделю"),(signed > 0 ? "+" : "") + Money(signed));
            PrintLine(note,BiographyText("Free time per workday","Свободное время в день смены"),
                (signed > 0 ? "+1" : "−1") + BiographyText(" h"," ч"));
            PrintLine(note,BiographyText("Agreed term","Срок договора"),MatchDate(lease.First) + " — " + MatchDate(lease.End.AddDays(-1)));
            Link("day","Work and match","Работа и матч");
            Link("personal-money","Personal cashbook","Личная касса");
        }
        else if (entry.Event?.Type==HouseholdMove.Evidence && career.Moves?.Find(m=>m.Record==entry.Id) is { } relocation)
        {
            var leaseSource=career.Leases.Single(l=>l.Record==relocation.Lease);
            var coast=relocation.Overseas();
            var arrival=relocation.To==(coast?PrintResidency.Port:DepotPlacement.Destination);
            var trigger=_world.History.First(e=>e.Id==relocation.Reason);
            PrintLine(note,arrival && coast ? BiographyText("Northport away game","Выезд в Нортпорт") :
                arrival ? BiographyText("Home match","Домашний матч") : BiographyText("Family visit","Встреча с близкими"),MatchDate(trigger.Date));
            PrintLine(note,coast ? BiographyText("Shared room","Комната с соседями") :
                BiographyText("Room near work","Жильё рядом с работой"),MatchDate(leaseSource.First)+" — "+MatchDate(leaseSource.End.AddDays(-1)));
            RoomLink(links,BiographyText("Rental agreement","Договор аренды"),()=>OpenLifeSource(relocation.Lease)).Name="move-lease";
            if (coast && arrival && career.Trips.FirstOrDefault(t=>t.Id==_world.PassportStamps
                .First(s=>s.HistoryId==relocation.Reason && s.CharacterId==career.CharacterId).PersonalTripId) is {} ride)
                RoomLink(links,BiographyText("Away ticket","Билет на выезд"),()=>OpenLifeSource(ride.BookedId,StoryKind.Matches)).Name="move-ticket";
            if (relocation.Previous is { } previous)
                RoomLink(links,BiographyText("Previous move","Предыдущий переезд"),()=>OpenLifeSource(previous)).Name="move-previous";
            Link("city-life","In town","В городе");
        }
        else if (entry.Event?.Type==ReaderResponse.Evidence && career.Responses?.Find(r=>r.Record==entry.Id) is { } answer)
        {
            var dispatch=career.Press.Reports.Single(r=>r.Post?.Id==answer.Post);
            PrintLine(note,PaperName(dispatch.Desk),dispatch.Post.Reply.Byline);
            OverviewLabel(note,dispatch.Citation,17,Ink);
            OverviewLabel(note,answer.Reaction is { } mark ? ReactionText(mark) : answer.Copy ?? BiographyText("Compared our accounts in person. No public reply.",
                "Сверили впечатления лично. На доске ответа нет."),19,Burgundy).Name="board-memory";
            RoomLink(links,BiographyText("Original column","К статье"),()=>
            {
                _pressFixture=dispatch.Fixture;
                VisitStorySource("reporting");
            }).Name="board-source";
            if (answer.Meeting is { } meet)
                RoomLink(links,BiographyText("Appointment","Запись о встрече"),()=>OpenLifeSource(meet,StoryKind.Groups)).Name="board-appointment";
        }
        else if (career.National is { } side && side.Note==entry.Id)
        {
            var friendly=_world.Fixtures.Single(f=>f.Id==side.Fixture);
            BoldLabel(note,NationalTitle(side),19,Burgundy).Name="national-proof";
            OverviewLabel(note,MatchDate(friendly.Date)+"   /   "+FixtureLabel(friendly),18,Ink);
            if (career.Trips.Find(t=>t.FixtureId==friendly.Id) is { } fare)
                RoomLink(links,BiographyText("Personal ticket","Личный билет"),
                    ()=>OpenLifeSource(fare.BookedId,StoryKind.Matches)).Name="national-fare";
        }
        else if (entry.Event?.Type==LeavingContact.Evidence && career.Farewells?.Find(f=>f.Entry(career).Id==entry.Id) is { } leaving)
        {
            var detailText=leaving.ThankGroup ? BiographyText("The former group received the workshop acknowledgment. Your messages stayed private.",
                "Прежняя группа получила благодарность за работу в мастерской. Переписка осталась личной.") :
                BiographyText("You kept the conversation between the two of you.","О разговоре знаете только вы двое.");
            OverviewLabel(note,detailText,18,Ink).Name="leaving-proof";
            SeasonLink(links,OrganizationName(leaving.Former),"leaving-exit",()=>OpenLifeSource(leaving.Exit,StoryKind.Groups));
            if(leaving.Declaration is { } declaration)
                SeasonLink(links,BiographyText("Club change","Смена клуба"),"leaving-club",()=>OpenLifeSource(declaration));
            if(leaving.ThankGroup && leaving.Service is { } work)
                SeasonLink(links,BiographyText("Workshop shift","Смена в мастерской"),"leaving-shift",()=>OpenLifeSource(work,StoryKind.Groups));
        }
        else if (career.Port is { } port && (entry.Id==port.Memory || entry.Id==port.Change?.Record))
            PortDecisionStory(note,links,port,entry.Id);
        else if (career.Continuity is { } opinion && entry.Id==opinion.Record)
            ContinuityStory(note,links,career,opinion);
        else if (career.Origin is { } origin && entry.Id == origin.Record)
            OriginStory(note,links,career,origin);
        else if (entry.Event?.Type is ClubLetter.Posted or ClubLetter.Answered &&
            career.ClubLetters?.Find(m=>m.Record==entry.Id || m.Cutting?.Record==entry.Id) is {} mail)
            LetterDetails(note,links,mail,mail.Record!=entry.Id);
        else if (conversation != null)
            ConversationStory(note,links,career,conversation);
        else if (following != null)
            ClubStory(note,links,career,following);
        else if (entry.Event?.Type is MemberReservation.Held or MemberReservation.Reversed &&
            _world.GoodsRuns.FirstOrDefault(g=>g.Reservation?.Record==entry.Id || g.Reservation?.Refund?.Record==entry.Id) is { } reserved)
        {
            PrintLine(note,BiographyText("Order","Заказ"),GoodsLabel(reserved));
            PrintLine(note,BiographyText("From","Группа"),OrganizationName(reserved.Owner));
            if (reserved.Limited) PrintLine(note,BiographyText("Limited run","Без допечатки"),reserved.Quantity.ToString());
            Button see=null;
            see=RoomLink(links,BiographyText("View this order","Открыть заказ"),()=>OpenGoods(see,true,reserved.Id));
            see.Name="story-member-order";
        }
        else if (entry.Id == career.StartedId)
        {
            var member = _world.Characters[career.CharacterId];
            var club = _world.Clubs[member.ClubAffinity];
            var badge = Columns(note);
            ClubPrint(badge, club, 68);
            var team = ColumnBody(badge);
            EditorialLabel(team, ClubTableName(club.Id), 26, Ink);
            var firstTown=career.Moves?.FirstOrDefault() is { } firstMove
                ? _world.Cities[firstMove.From].Name : member.Locality ?? club.City;
            OverviewLabel(team, AtlasCityLabel(firstTown), 18, MutedInk);
            PrintLine(note, BiographyText("Opening savings", "Начальные сбережения"), Money(PersonalCareer.SavingsFor(career.Opening ?? CareerOpening.Regular)));
            PrintLine(note, BiographyText("Starting circumstances", "На старте"), OpeningTitle(career.Opening ?? CareerOpening.Regular));
            if(career.StartAs is { } start)
            {
                BoldLabel(note,StartTitle(start.Route),20,Burgundy).Name="story-start-route";
                PrintLine(note,BiographyText("Contacts then","Знакомых тогда"),start.Known.ToString(UiCulture));
                if(start.Group is { } firstGroup)
                    PrintLine(note,OrganizationName(firstGroup),MembershipStatusLabel(start.Status.Value));
            }
            Link("personal-profile", "Profile", "Профиль");
        }
        else Link("personal-log", "Diary", "Дневник");
        var hours = entry.Activity?.Hours ?? entry.Commitment?.Hours ?? entry.Duty?.Hours ?? print?.Hours ?? conversation?.Hours();
        var sale = entry.Event?.Type==ShirtTransfer.Evidence ? career.ShirtTransfers?.Find(s=>s.Receipt==entry.Id) : null;
        var shirtSlip = entry.Event?.Type is ShirtSlip.Checked or ShirtSlip.Bought
            ? career.ShirtSlips?.Find(s => s.Record == entry.Id) : null;
        var paperMove=entry.Event?.Type==ProgrammeMove.Evidence ? career.Programmes?.Find(p=>p.Record==entry.Id) : null;
        if (entry.Event?.Type is StubAuction.Opened or TicketGift.Given or KitReport.Evidence || paperMove!=null || shirtSlip != null || sale != null || entry.Event?.Type == SupporterTrust.PrivatePledge) hours = 1;
        if (entry.Sport?.Record == entry.Id) hours = entry.Sport.ReservedHours();
        if (entry.Event?.Type==NationalFollowing.Evidence) hours=NationalFollowing.Hours;
        if (entry.Event?.Type==GuestRegistration.Evidence) hours=GuestRegistration.Hours;
        if (entry.Event?.Type==GuestTicket.Resolved && career.GuestTickets?.Exists(t=>
            t.Result?.Record==entry.Id && t.Result.Entry==GuestEntry.Present)==true) hours=GuestTicket.Hours;
        if (entry.Event?.Type==ClubLetter.Posted) hours=ClubLetter.Hours;
        if (entry.Event?.Type==PortLoyalty.Remembered) hours=PortLoyalty.MeetingHours;
        if (entry.Event?.Type==PortLoyalty.Declared) hours=PortLoyalty.ChoiceHours;
        if (entry.Event?.Type == ClubOrigin.Evidence) hours=1;
        if (entry.Event?.Type==ReaderResponse.Evidence && career.Responses?.Any(r=>r.Record==entry.Id && r.Copy!=null)==true) hours=1;
        if (entry.Event?.Type==ClubContinuity.Evidence && career.Continuity?.Ticket==null)
            hours=ClubContinuity.ArchiveHours;
        var moveReceipt=career.Moves?.Find(m=>m.Record==entry.Id);
        if (moveReceipt!=null) hours=HouseholdMove.Hours;
        if (followUpHours is { } extra)
        {
            var line = PrintLine(note, BiographyText("Meeting + follow-up", "Встреча и занятие"),
                CareerUi("hours-short", CityVisit.Hours) + " + " + CareerUi("hours-short", extra));
            line.Name = "city-hours";
            line.SetMeta("total", CityVisit.Hours + extra);
        }
        else if (hours > 0) PrintLine(note, BiographyText("Time spent", "Затрачено времени"), CareerUi("hours-short", hours));
        var trustPayment = entry.Event?.Type switch
        {
            SupporterTrust.PrivatePledge => _world.ClubTrust?.Subscription?.Debit,
            SupporterTrust.PrivateRefund => _world.ClubTrust?.Ruling?.ReturnToDonor,
            _ => null
        };
        Guid? reservationPayment=null;
        if (entry.Event?.Type is MemberReservation.Held or MemberReservation.Reversed)
            foreach (var run in _world.GoodsRuns)
            {
                if (run.Reservation?.Record==entry.Id) reservationPayment=run.Reservation.Debit;
                if (run.Reservation?.Refund?.Record==entry.Id) reservationPayment=run.Reservation.Refund.Credit;
            }
        var transaction = visit?.Payment ?? reservationPayment ?? paperMove?.Debit ?? moveReceipt?.Payment ?? trustPayment ?? sale?.Credit ?? shirtSlip?.Debit ?? entry.Activity?.TransactionId ?? entry.Trip?.TransactionId ?? print?.Payment(career)?.Id;
        if (entry.Sport?.Record == entry.Id) transaction = entry.Sport.Charge;
        if (entry.Hall != null && entry.Contact == null) transaction = entry.Hall.Payment;
        if(entry.Trip?.Morning is {} roomCharge && roomCharge.Entry==entry.Id) transaction=roomCharge.Payment;
        if (entry.AwayDay is { } settledDay && settledDay.Outcome == entry.Id)
        {
            transaction = settledDay.Wage;
            if (settledDay.ReservedHours() > 0)
                PrintLine(note, BiographyText("Time spent", "Затрачено времени"), CareerUi("hours-short", settledDay.Journey?.TotalHours() ?? settledDay.ReservedHours()));
        }
        if (transaction is { } uid && payments.FirstOrDefault(item => item.Id == uid) is { } payment)
        {
            Rule(note, RuleInk, 1);
            PrintLine(note, BiographyText("Personal account", "Личный счёт") + "   ·   " + LongDate(payment.Date),
                Money(payment.Amount)).Name = "career-path-amount";
            Link("personal-money", "Find payment", "Найти платёж", () => _showStoryPayment?.Invoke(payment.Id));
        }
        note.AddChild(links);
    }

    private void VisitStorySource(string key)
    {
        var desk = _journalDesk;
        ReadPaper(desk, key);
        if (_reading != desk || _readingKey != key) return;
        var back = RoomLink(desk.Index, BiographyText("← Entry", "← К записи"), () =>
        {
            ReadPaper(desk, "career-path");
            FocusCareer("career-path-events");
        }, arrow: false);
        back.Name = "career-source-return";
        StyleIndexEntry(back, true);
        desk.Index.MoveChild(back, 1);
        _putBack.Push(() =>
        {
            desk.Index.RemoveChild(back);
            back.QueueFree();
        });
    }
}
