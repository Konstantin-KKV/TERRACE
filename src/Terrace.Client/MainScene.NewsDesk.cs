using Godot;
using Terrace.Core;
using Terrace.Application;
using Terrace.Simulation;
using System;
using System.Linq;

public partial class MainScene
{
    private FoldableContainer _newsFold;
    private VBoxContainer _newsColumns;
    private EventId? _newsPinned;

    private void ShowInNewsDesk(EventId id)
    {
        if (_simulator.PublishedNewsItem(GetSelectedOrganization().Id, id) is null) return;
        if (_readingKey == "archive") CloseReading();
        _newsPinned = id;
        ReadPaper(_accounts, "newspaper");
        RevealNewsArticle();
    }

    private void RevealNewsArticle()
    {
        if (_newsColumns.FindChild("news-record-*", false, false) is not Button headline) return;
        headline.GrabFocus();
        _campaignScroll.ScrollVertical = 0;
    }

    private void BuildNewsDesk(VBoxContainer records)
    {
        _newsFold = new FoldableContainer
        {
            Name = "news-desk", Folded = true,
            Title = _russian ? "Газета трибуны" : "The terrace paper"
        };
        records.AddChild(_newsFold);
        _newsColumns = new VBoxContainer { Name = "news-edition" };
        _newsFold.AddChild(_newsColumns);
        _newsFold.FoldingChanged += folded => { if (!folded) RefreshNewsDesk(); };
    }

    private void RefreshWireNotice()
    {
        if (_accounts == null || !_accounts.Pages.TryGetValue("newspaper",out var page)) return;
        var date = _world.CurrentDate;
        var copies = _world.Wire?.Feed().Where(i => i.Published.Month == date.Month && i.Published.Year == date.Year)
            .Select(i => WireTitle(i.Scope)).ToArray() ?? [];
        var name = BiographyText("Terrace paper","Газета трибуны");
        page.Button.Text = copies.Length > 0 ? $"{name}   ·   {copies.Length}" : name;
        page.Button.TooltipText = copies.Length > 0
            ? BiographyText("This month","За этот месяц") + "\n" + string.Join("\n",copies)
            : name;
    }

    private VBoxContainer _newsRail;

    private void PrintLocalPaper(VBoxContainer parent,OrganizationId observer)
    {
        if (LeaguePaper.Read(_world,observer) is not { } paper) return;
        var title = _russian ? paper.Title.Russian : paper.Title.English;
        var heading = EditorialLabel(parent,title,34,Ink);
        heading.Name = "league-paper-title";
        heading.SetMeta("publication",paper.Id.ToString("N"));
        var credit = paper.League + "   /   " + BiographyText("Founding editor","Первый редактор") +
            "   ·   " + paper.FoundingEditor;
        BoldLabel(parent,credit,18,Burgundy).Name = "league-paper-editor";
        if (paper.Editions.Count == 0)
        {
            OverviewLabel(parent,BiographyText("The first issue needs two recorded results in one round.",
                "Первый выпуск выйдет, когда будут известны оба результата тура."),18,MutedInk).Name="league-paper-pending";
            return;
        }
        var picker = new OptionButton { Name = "league-paper-issues", FitToLongestItem = false };
        foreach (var edition in paper.Editions)
            picker.AddItem(MatchDate(edition.Published) + "   /   " +
                BiographyText($"Round {edition.Round}",$"Тур {edition.Round}"));
        parent.AddChild(picker);
        var page = ColumnBody(parent);
        void Score(LocalScore item,bool lead)
        {
            var match = item.Match;
            var result = match.Result.Value;
            var title = ClubTableName(match.HomeClubId) + "    " + result.HomeGoals + "–" +
                result.AwayGoals + "    " + ClubTableName(match.AwayClubId);
            var button = SeasonLink(page,title,lead ? "league-paper-lead" : "league-paper-other",
                () => OpenArchiveRecord(item.Record));
            button.SetMeta("source",item.Record.Value.ToString("N"));
            button.SetMeta("match",match.Id.Value.ToString("N"));
            button.Alignment = HorizontalAlignment.Left;
            button.AddThemeFontSizeOverride("font_size",lead ? 24 : 19);
        }
        void Show(int i)
        {
            ClearChildren(page);
            var issue = paper.Editions[i];
            Score(issue.Lead,true);
            Score(issue.Other,false);
        }
        picker.ItemSelected += i => Show((int)i);
        Show(0);
        Rule(parent,Ink,2);
    }

    private void RefreshNewsDesk()
    {
        RefreshWireNotice();
        if (_newsFold is null || _newsFold.Folded) return;
        ClearChildren(_newsColumns);
        if (_newsRail != null) ClearChildren(_newsRail);
        var observer = GetSelectedOrganization().Id;
        var clipping = _newsPinned is { } id ? _simulator.PublishedNewsItem(observer, id) : null;
        var mast = new HBoxContainer { Name = "news-masthead" };
        _newsColumns.AddChild(mast);
        PressName(mast, _russian ? "С ТРИБУН" : "FROM THE STANDS", _russian ? 74 : 52);
        var dispatch = new VBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        mast.AddChild(dispatch);
        var runningTitle = BoldLabel(dispatch, clipping is null
            ? BiographyText("TERRACE   /   CHRONICLE", "TERRACE   /   ХРОНИКА")
            : BiographyText("ARCHIVE   /   CLIPPING", "АРХИВ   /   ВЫРЕЗКА"), 18, Ink);
        runningTitle.AutowrapMode = TextServer.AutowrapMode.Off;
        runningTitle.AddThemeFontOverride("font", _figureFont);
        Rule(dispatch, Ink, 2);
        var dateLine = OverviewLabel(dispatch, MatchDate(clipping?.Date ?? _world.CurrentDate), 18, Burgundy);
        dateLine.HorizontalAlignment = HorizontalAlignment.Right;
        dateLine.Name = "news-date";
        dateLine.AutowrapMode = TextServer.AutowrapMode.Off;
        dateLine.AddThemeFontOverride("font", _figureFont);
        dateLine.VerticalAlignment = VerticalAlignment.Center;
        Rule(_newsColumns, Ink, 6);
        Rule(_newsColumns, Ink, 1);
        // An archived article has its own date and cannot acquire later quotes,
        // fixtures or today's headline just because it was opened from history.
        var news = clipping is null ? _simulator.PublicNews(observer).ToArray() : new[] { clipping };
        if (clipping != null)
        {
            var recent = RoomLink(mast, BiographyText("Latest edition", "Свежий выпуск"), () =>
            {
                _newsPinned = null;
                ReadPaper(_accounts, "newspaper");
                RevealNewsArticle();
            });
            recent.Name = "news-return-to-current";
            recent.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        }
        if (clipping == null && _world.Sandbox != null) PrintLocalPaper(_newsColumns,observer);
        // Illustrate only the already-published lead. The same issue keeps its plate
        // until another story leads, regardless of which observer has opened the desk.
        var photo = PressPrint(_newsColumns, "news-terrace-print", 225);
        var leadType = news.FirstOrDefault()?.Type;
        photo.Texture = (leadType switch
        {
            "FixtureResult" or WorldState.SeasonCompletedHistoryType => TerraceKitArt.Photo("world_ground_gate"),
            "LeadershipSuccession" or "ClubOwnershipChanged" or "OpenMeetingHeld"
                => PhaseSixArt.Environment("meeting-room"),
            "InternationalProgramAgreed" or "InternationalProgramResolved" or "DepotServiceDisrupted"
                => TerraceKitArt.Photo("world_station_hall"),
            "BranchFounded" or "OrganizationSplit" => PhaseSixArt.Environment("01-basement"),
            "CommunityEventResolved" or "CommunityTraditionEstablished" => PhaseSixArt.Environment("gallery"),
            _ => null
        }) ?? photo.Texture;
        EventId? selected = null;
        if (clipping == null)
        {
            PrintGroundRetrospective(_newsColumns,observer);
            EventId? reprinted = null;
            Action<EventId?> sync = null;
            PrintWire(observer,post => { reprinted = post; sync?.Invoke(post); });
            selected = PrintOfficialDesk(_newsColumns,observer);
            sync = PrintSharedReports(_newsColumns);
            sync?.Invoke(reprinted);
        }
        OfficialPressFile editorial = null;
        if (news.Length == 0)
            OverviewLabel(_newsColumns, _russian ? "Публичных сообщений пока нет." : "No public dispatches yet.", 19, MutedInk);
        bool lead = true;
        foreach (var article in news)
        {
            var date = MatchDate(article.Date);
            if (clipping!=null && article.Type=="FixtureResult")
                PortMasthead(_newsColumns,_world.PortOn(PortResult(article.Id)),"press-issuer",false);
            var rubrik = BoldLabel(_newsColumns, date + "   /   " + ArchiveKind(article.Type).ToUpper(UiCulture), 17, Burgundy);
            rubrik.AddThemeFontOverride("font", _figureFont);
            if (article.Id != selected && article.Type is "ChoreographyOutcome" or "ChantPerformance" or "CommunityEventResolved"
                && (editorial ??= new OfficialPressFile(_world)).Find(article.Id) is { Question: true } shortage)
                EditorialLabel(_newsColumns, BiographyText("Opinion   /   ", "Мнение   /   ") + QuestionFromPaper(shortage), 20, Ink);
            if (article.Type=="ChoreographyOutcome" && _simulator.EditionInPaper(observer,article.Id) is {} edition)
            {
                var group=OrganizationName(edition.Owner);
                var text=edition.Appeal
                    ? BiographyText($"{group} carried a public appeal in the stand.",
                        $"Группа {group} выступила с обращением на трибуне.")
                    : BiographyText($"{group} displayed the work again without the appeal.",
                        $"Группа {group} снова показала работу, на этот раз без обращения.");
                var caption=OverviewLabel(_newsColumns,text,18,Burgundy);
                caption.Name="published-edition-"+article.Id.Value.ToString("N");
                caption.SetMeta("appeal",edition.Appeal);
                if (edition.Earlier is {} earlier && edition.Then is {} prior)
                    SeasonLink(_newsColumns,BiographyText("Earlier display · ","Ранее на трибуне · ")+LongDate(prior),
                        "published-prior-"+article.Id.Value.ToString("N"),()=>OpenArchiveRecord(earlier));
            }
            if(GateEditorial(article) is {} note)
                OverviewLabel(_newsColumns,BiographyText("Editorial comment · ","Мнение редакции · ")+note,18,Ink)
                    .Name="gate-editorial-"+article.Id.Value.ToString("N");
            var letter = PrintedLetter(article);
            var title = letter is null ? NewspaperText(observer,article) : OfficialHeading(letter);
            var headline = RoomLink(_newsColumns, title, () => OpenArchiveRecord(article.Id));
            headline.AddThemeFontOverride("font", _editorialFont);
            headline.AddThemeFontSizeOverride("font_size", lead ? 32 : 22);
            foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" })
            {
                var rest = state == "normal";
                var style = PaperStyle(rest ? Colors.Transparent : new Color("e1d3b8"), Burgundy, 8, 6);
                style.SetBorderWidthAll(0);
                if (!rest) style.BorderWidthLeft = 4;
                TerracePresentation.UseStyle(headline, state, style);
                headline.AddThemeColorOverride(rest ? "font_color" : "font_" + state + "_color", rest ? Ink : Burgundy);
            }
            headline.AddThemeColorOverride("font_focus_color", Burgundy);
            headline.Name = $"news-record-{article.Id.Value:N}";
            headline.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            headline.Alignment = HorizontalAlignment.Left;
            headline.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            if (clipping != null && article.Type=="FixtureResult" &&
                _simulator.PublishedScoreSeason(observer,article.Id) is {} season)
            {
                var table = RoomLink(_newsColumns, BiographyText("League table   /   ","Таблица   /   ") +
                    LeagueEdition(season), () =>
                {
                    ShowWorkspace(Workspace.World);
                    OpenFiledTable(season);
                });
                table.Name = "news-score-season";
                table.SetMeta("season",season.Id.Value.ToString("N"));
            }
            if (letter != null) OverviewLabel(_newsColumns, OfficialDetails(letter), 19, Ink);
            Rule(_newsColumns, TerracePresentation.Rule, 1);
            if (lead && clipping == null) PrintOtherStands();
            lead = false;
        }
        if (news.Length == 0) PrintOtherStands();
    }

    private string WireTitle(WireScope scope) => scope switch
    {
        WireScope.National => BiographyText("Final Whistle   /   National", "Финальный свисток   /   Страна"),
        WireScope.Regional => BiographyText("Two Capitals   /   Region", "Две столицы   /   Регион"),
        WireScope.City => BiographyText("Under the Arches   /   Moscow", "Под арками   /   Москва"),
        WireScope.Club => BiographyText("Red Stars Dispatch   /   Club", "Вестник Red Stars   /   Клуб"),
        _ => BiographyText("Turnstile No. 8   /   Independent", "Турникет № 8   /   Фанзин")
    };

    private string WireComment(WireIssue issue)
    {
        string T(string en, string ru) => BiographyText(en,ru);
        if (issue.Fixture is not { } id)
            return issue.Scope == WireScope.City
                ? T("A gathering like this deserves a place in the city calendar.",
                    "Такую встречу стоит занести в городской календарь.")
                : T("The next issue should give the organisers the floor.",
                    "В следующем номере стоит дать слово организаторам.");
        var game = _world.Fixtures.First(f => f.Id == id);
        if (game.Result is not { } result) return T("Result pending.","Результат ожидается.");
        var goals = result.HomeGoals + result.AwayGoals;
        var margin = Math.Abs(result.HomeGoals - result.AwayGoals);
        var away = ClubTableName(game.AwayClubId);
        return issue.Scope switch
        {
            WireScope.National => goals == 0
                ? T("A goalless lead for the results page. We would start with the defences.",
                    "На первой полосе нули. Мы бы начали разбор с игры в защите.")
                : T($"{goals} goals. Our pick for the national results page.",
                    $"Всего голов — {goals}. Наш выбор для главной полосы."),
            WireScope.Regional => margin < 2
                ? T("One more goal could have changed the outcome. Our pick for a rematch.",
                    "Ещё один гол мог изменить исход игры. Мы бы сходили и на ответную встречу.")
                : T($"A gap of {margin}. Closing it should be the priority in the return leg.",
                    $"Разница в счёте — {margin}. На ответную встречу есть над чем поработать."),
            WireScope.City => issue.Context == null
                ? T("Our pick for the Moscow stadium diary.", "Наш выбор для хроники московских стадионов.")
                : T("The stand deserves a column of its own in the city pages.",
                    "Эта трибуна заслуживает отдельной колонки в городской хронике."),
            WireScope.Club => game.AwayClubId == DepotPlacement.Club
                ? T($"We would ask the {away} travelling support for their account.",
                    $"Мы бы спросили о матче тех, кто ездил за {away}.")
                : T($"We would give the home end the last word on the visit of {away}.",
                    $"Последнее слово о приезде {away} мы бы оставили хозяйской трибуне."),
            _ => issue.Context != null
                ? T("We would lead with the work on the terraces.", "Мы бы открыли номер работой на секторе.")
                : T("The score leaves one question open. How did it feel in the away end?",
                    "По счёту не понять, каким этот матч запомнился гостевому сектору.")
        };
    }

    private void PrintChallenge(Container page,WireStanding rating)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        if (rating?.Current is { } question)
        {
            var evidence=question.Evidence;
            var focus=question.Focus==WitnessFocus.Pattern
                ? T("Was the whole pattern visible?","С трибуны был виден весь рисунок?")
                : T("How many took part?","Сколько человек участвовало?");
            BoldLabel(page,MatchDate(question.Raised)+"   /   "+question.Byline+"   /   "+focus,18,Burgundy)
                .Name="wire-question";
            var status = question.Addressed is { } day
                ? T($"Clarification linked on {MatchDate(day)}.",$"Уточнение со ссылкой на запись от {MatchDate(day)}.")
                : T("Unanswered at press time. The account remains disputed.",
                    "К сдаче номера ответа нет. Свидетельство оспаривается.");
            OverviewLabel(page,status,18,Ink).Name="wire-dispute";
            var label = T($"Verified participation   /   {evidence.Participants} of {evidence.Needed}",
                $"Участие подтверждено   /   {evidence.Participants} из {evidence.Needed}");
            var cite=RoomLink(page,label,()=>OpenArchiveRecord(evidence.Source));
            cite.Name="wire-proof";
            cite.SetMeta("citation",evidence.Source.Value.ToString("N"));
            if (question.Focus == WitnessFocus.Pattern)
                OverviewLabel(page,T("Unverified   /   the attendance record cannot show how the pattern looked from every row.",
                    "Не подтверждено   /   по числу участников нельзя судить о видимости рисунка с каждого ряда."),17,MutedInk)
                    .Name="wire-unknown";
        }
        if (rating is { Adjustment: not 0 })
        {
            var trust=OverviewLabel(page,T($"Trust on this stand {rating.Trust}   ·   reader evidence over 12 months {rating.Adjustment:+0;-0;0}",
                $"Доверие на этой трибуне {rating.Trust}   ·   письма за год {rating.Adjustment:+0;-0;0}"),17,Burgundy);
            trust.Name="wire-trust";
            trust.SetMeta("points",rating.Adjustment);
        }
    }

    private void PrintInquiry(Container page, PressInquiry file)
    {
        string T(string en,string ru) => BiographyText(en,ru);
        var club = ClubTableName(file.Club);
        var body = new VBoxContainer { Name = "inquiry-evidence", Visible = false };
        var show = RoomLink(page, T("Investigation   /   Who sets the entry rules at ","Расследование   /   Кто решает, как попасть на стадион ") +
            club + "?", () => body.Visible = !body.Visible, false);
        show.Name = "wire-inquiry";
        show.ToggleMode = true;
        show.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        show.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        show.Alignment = HorizontalAlignment.Left;
        page.AddChild(body);
        Rule(body,Burgundy,2);
        BoldLabel(body,T("ON RECORD THROUGH   /   ","ДОКУМЕНТЫ НА   /   ") + MatchDate(file.AsOf),18,Burgundy);
        void Citation(string id,string title,EventId record)
        {
            var link = RoomLink(body,title,()=>OpenArchiveRecord(record));
            link.Name = "inquiry-" + id;
            link.SetMeta("citation",record.Value.ToString("N"));
            link.Alignment = HorizontalAlignment.Left;
            link.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            link.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        }
        Citation("announcement",MatchDate(file.AnnouncedOn) + T($"   /   Proposed transfer to {file.IncomingOwner}",
            $"   /   Объявлен переход к {file.IncomingOwner}"),file.Announcement);
        if (file.Transfer is { } sale)
            Citation("transfer",MatchDate(file.Due) + T("   /   Transfer complete. Fan ID trial begins.",
                "   /   Клуб сменил владельца. Начался пробный режим Fan ID."),sale);
        else OverviewLabel(body,T($"Transfer due {MatchDate(file.Due)}. Completion unconfirmed.",
            $"Передачу назначили на {MatchDate(file.Due)}. Подтверждения пока нет."),18,MutedInk);
        if (file.Consultation is { } hearing)
            Citation("hearing",T("Association consultation on admission","Обсуждение правил входа в ассоциации"),hearing);
        if (file.Ruling is { } ruling)
        {
            var policy = _world.ClubTransitions.Single(p => p.Id == file.Policy);
            var change = AccessRulingLabel(file.Change.Value);
            var terms = AccessScopeLabel(file.Terms.Value,policy);
            Citation("ruling",MatchDate(file.Adopted.Value) + "   /   " + change + "   ·   " + terms,ruling);
            if (file.Enacted is { } enactment)
                Citation("enforced",MatchDate(file.Effective.Value) + T("   /   Rules in force","   /   Правила вступили в силу"),enactment);
            else OverviewLabel(body,T($"Due {MatchDate(file.Effective.Value)}. Implementation unconfirmed.",
                $"Назначено на {MatchDate(file.Effective.Value)}. Вступление в силу пока не подтверждено."),18,MutedInk)
                    .Name = "inquiry-pending";
        }
        else OverviewLabel(body,T("No verified ruling on file.","Подтверждённого решения пока нет."),18,MutedInk)
            .Name = "inquiry-pending";
        if (file.Clearance is { } licence)
            Citation("licence",MatchDate(file.Cleared.Value)+T("   /   International club licence restored",
                "   /   Федерация восстановила международный допуск клуба"),licence);
        var conclusion = file.Ruling != null
            ? T("The association sets entry terms. Its stadium ruling alone cannot confirm international eligibility.",
                "Условия входа определяет ассоциация. Её решение о стадионе само по себе не подтверждает международный допуск клуба.")
            : T("The ownership announcement alone cannot confirm the association’s final rules.",
                "Из объявления о смене владельца нельзя узнать итоговые правила ассоциации.");
        OverviewLabel(body,T("FINDING   /   ","ВЫВОД   /   ")+conclusion,18,Ink).Name="inquiry-finding";
        if (file.Clearance == null)
            OverviewLabel(body,T("No public clearance letter from the federation on file.","В открытых документах нет решения федерации о допуске."),17,MutedInk)
                .Name="inquiry-unconfirmed";
    }

    private string NewspaperText(OrganizationId observer, VisibleHistoryEntry article)
    {
        if (_russian && article.Type == "FixtureResult" &&
            _simulator.PublishedScore(observer,article.Id) is { Result: { } score } match &&
            _world.Clubs.TryGetValue(match.HomeClubId,out var home) && _world.Clubs.TryGetValue(match.AwayClubId,out var away))
            return $"{ClubTableName(home.Id)} — {ClubTableName(away.Id)}   {score.HomeGoals}–{score.AwayGoals}";
        return ArchiveText(article);
    }

    private void PrintWireStaff(Container parent, WireIssue issue, WireCredits staff, SignedReport original)
    {
        string T(string en,string ru) => BiographyText(en,ru);
        if (staff.Letter is { } letter)
        {
            Rule(parent,Burgundy,1);
            BoldLabel(parent,T("EYEWITNESS","ОЧЕВИДЕЦ") + $"   /   {letter.Byline}   /   {MatchDate(letter.Shared)}",18,Burgundy)
                .Name = "wire-byline";
            EditorialLabel(parent,letter.Copy,21,Ink).Name = "wire-letter";
            if (letter.Updated is { } day)
            {
                BoldLabel(parent,T("CLARIFICATION","УТОЧНЕНИЕ") + "   /   " + MatchDate(day),17,Burgundy);
                OverviewLabel(parent,letter.Clarification,19,Ink).Name = "wire-clarification";
            }
        }
        Rule(parent,Ink,1);
        var beat = staff.Editor.Beat switch
        {
            WireBeat.Results => T("Goals","Голы"),
            WireBeat.CloseGames => T("Close games","Упорные матчи"),
            _ => T("Terraces","Трибуны")
        };
        string Credit(string role, WireMember member) => (role + " " + member.Name).Replace(' ', '\u00a0');
        var editor = Credit(T("Editor","Редактор"),staff.Editor);
        var reporter = Credit(T("Reporter","Корреспондент"),staff.Reporter);
        var photo = Credit(T("Photo","Фото"),staff.Photographer);
        var desk = $"{editor} / {beat}   ·   {reporter}   ·   {photo}";
        var credits = OverviewLabel(parent,desk,17,Ink);
        credits.Name = "wire-credits";
        if (original != null) PrintCorrespondence(parent,original);
        var staffIndex = new[] { staff.Editor, staff.Reporter, staff.Photographer };
        var past = _world.Wire.Issues.Where(i => i.Scope == issue.Scope && i.Number <= issue.Number && i.Credits != null).ToArray();
        credits.TooltipText = string.Join("\n",staffIndex.Select(person =>
        {
            int count = past.Count(i => i.Credits.Editor.Id == person.Id || i.Credits.Reporter.Id == person.Id ||
                i.Credits.Photographer.Id == person.Id);
            return $"{person.Name}   ·   " + T($"Joined {MatchDate(person.Joined)}   ·   Issues {count}",
                $"В штате с {MatchDate(person.Joined)}   ·   Выпусков {count}");
        }));
    }

    private void PrintWire(OrganizationId observer, Action<EventId?> viewing)
    {
        string T(string en, string ru) => BiographyText(en,ru);
        if (_world.Wire is not { } wire)
        {
            if (_simulator.CanStartWire)
                RoomLink(_newsColumns,T("Follow five monthly papers from today", "Подписаться на пять ежемесячных изданий с сегодняшнего дня"),
                    () => RunCultureAction(() =>
                    {
                        _simulator.StartWire();
                        return T("First editions due next month.", "Первые номера выйдут в следующем месяце.");
                    })).Name = "wire-start";
            return;
        }

        string Edition(WireIssue copy) => $"№ {copy.Number}   /   {MatchDate(copy.Published)}";
        if (wire.Staffed == null)
        {
            var agreement = RoomLink(_newsColumns,T("Open the desks to public contributions",
                "Открыть редакции для публичных заметок"), () => RunCultureAction(() =>
                {
                    _simulator.OpenNewsrooms();
                    return T("Only new public posts will be considered.","Редакции примут только новые открытые публикации.");
                }));
            agreement.Name = "wire-staff";
            agreement.TooltipText = T("From tomorrow, public match reports can run under the original byline. No extra fee. Group copies stay private.",
                "С завтрашнего дня газеты смогут перепечатать открытый репортаж с подписью автора. Без второго гонорара. Заметки для группы останутся в группе.");
            agreement.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            agreement.Alignment = HorizontalAlignment.Left;
            agreement.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        }
        var feed = new VBoxContainer { Name = "wire-feed" };
        var rail = _newsRail == null ? _newsColumns : DocumentSurface(_newsRail,"document",Sheet,1,21,14);
        rail.AddChild(feed);
        var alternate = new VBoxContainer { Name = "wire-alternatives" };
        rail.AddChild(alternate);
        var row = Columns(_newsColumns, 12);
        var titles = Enum.GetValues<WireScope>();
        var desk = StudyOptions(row, "wire-scope", T("All papers","Все издания"), titles.Select(WireTitle).ToArray());
        var issues = StudyOptions(row, "wire-issue", T("Archived issues","Подшивка"));
        var follow = new CheckButton { Name = "wire-follow", Text = T("In my feed","В моей ленте") };
        row.AddChild(follow);
        var body = new VBoxContainer();
        _newsColumns.AddChild(body);
        Rule(_newsColumns,Ink,2);

        WireIssue[] archive = [];
        void Read(int index)
        {
            ClearChildren(body);
            ClearChildren(alternate);
            if (index < 0)
            {
                viewing(null);
                OverviewLabel(body, T("No issue yet. The paper goes to press on the first with news from the previous month.",
                    "Номеров пока нет. Редакция выходит первого числа с новостями за прошлый месяц."),18,MutedInk);
                return;
            }
            var issue = archive[index];
            if (_simulator.PublishedNewsItem(observer,issue.Source) is not { } source)
            {
                viewing(null);
                return;
            }
            var original = _simulator.ReportBehindIssue(observer,issue);
            viewing(original?.Post.Id);
            var related = _simulator.ParallelEditions(observer,issue);
            if (related.Count > 0)
            {
                Rule(alternate,Ink,2);
                BoldLabel(alternate,T("SAME STORY","ОБ ЭТОМ ЖЕ") + "   /   " + MatchDate(issue.Published),18,Burgundy);
                foreach (var other in related)
                {
                    var link = RoomLink(alternate,WireTitle(other.Scope),() =>
                    {
                        Browse(other.Scope,other);
                        desk.GrabFocus();
                    });
                    link.Name = "wire-compare-" + (int)other.Scope;
                    link.SetMeta("source",other.Source.Value.ToString("N"));
                    link.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                    link.Alignment = HorizontalAlignment.Left;
                    link.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                    EditorialLabel(alternate,WireComment(other),19,Ink);
                }
            }
            var text = EditorialLabel(body, MatchDate(source.Date) + "   /   " + NewspaperText(observer,source), 24, Ink);
            text.Name = "wire-report";
            text.SetMeta("source",issue.Source.Value.ToString("N"));
            if (issue.Context is { } id && _simulator.PublishedNewsItem(observer,id) is { } stand)
            {
                var testimony = RoomLink(body,ArchiveText(stand),()=>OpenArchiveRecord(id));
                testimony.Name = "wire-context";
                if(_simulator.PublishedArtwork(observer,id) is {} credit)
                {
                    var line=OverviewLabel(body,credit.Title+"   /   r1   ·   "+DisplaySignature(credit),19,Ink);
                    line.Name="wire-art-credit";
                    line.SetMeta("source",credit.Report.Value.ToString("N"));
                }
                testimony.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                testimony.Alignment = HorizontalAlignment.Left;
                testimony.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            }
            OverviewLabel(body,T("OPINION   /   ","МНЕНИЕ   /   ")+WireComment(issue),19,Burgundy).Name = "wire-opinion";
            if (issue.Credits is { } staff) PrintWireStaff(body,issue,staff,original);
            PrintChallenge(body,_simulator.AssessPaper(observer,issue));
            var proof = Columns(body,16);
            var metrics = ColumnBody(proof);
            var audience = T($"Readers {issue.Readers}   ·   Trust {issue.Credibility}   ·   Reputation {issue.Reputation}   ·   Independence {issue.Independence}",
                $"Читателей {issue.Readers}   ·   Доверие {issue.Credibility}   ·   Репутация {issue.Reputation}   ·   Независимость {issue.Independence}");
            OverviewLabel(metrics,audience,17,Ink);
            OverviewLabel(metrics,T($"Print −{Money(issue.Cost)}   ·   Sales +{Money(issue.Receipts)}   ·   Desk balance {Money(issue.Budget)}",
                $"Печать −{Money(issue.Cost)}   ·   Продажи +{Money(issue.Receipts)}   ·   В редакции {Money(issue.Budget)}"),17,MutedInk);
            RoomLink(proof,T("Check source","К источнику"),()=>OpenArchiveRecord(issue.Source)).Name = "wire-source";
            if (_simulator.ReadPressInquiry(observer,issue) is { } file) PrintInquiry(body,file);
        }
        void Browse(WireScope scope, WireIssue target = null)
        {
            desk.Select((int)scope);
            follow.SetPressedNoSignal(!wire.Muted.Contains(scope));
            archive = wire.Issues.Where(i => i.Scope == scope).Reverse().ToArray();
            issues.Clear();
            foreach (var copy in archive) issues.AddItem(Edition(copy));
            issues.Disabled = archive.Length == 0;
            if (issues.Disabled) issues.AddItem("—");
            int index = target == null ? 0 : Array.IndexOf(archive,target);
            if (index >= 0 && !issues.Disabled) issues.Select(index);
            Read(issues.Disabled ? -1 : index);
        }
        void Digest()
        {
            ClearChildren(feed);
            var latest = _simulator.RecommendedPapers(observer).ToArray();
            var heading = BoldLabel(feed,T("SUBSCRIPTIONS","ПОДПИСКИ"),18,Burgundy);
            var rack = Columns(feed,8);
            heading.Name = "wire-heading";
            heading.AutowrapMode = TextServer.AutowrapMode.Off;
            heading.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            heading.VerticalAlignment = VerticalAlignment.Center;
            if (latest.Length == 0)
            {
                OverviewLabel(rack, T("No current editions in your feed.", "В ленте пока нет выпусков."),18,MutedInk);
                return;
            }
            var papers = StudyOptions(rack,"wire-digest",T("Latest issues","Свежие выпуски"),
                latest.Select(i => WireTitle(i.Scope).Split('/')[0].TrimEnd()+"   № "+i.Number).ToArray());
            void Identify() => papers.TooltipText = WireTitle(latest[papers.Selected].Scope)+"   /   "+Edition(latest[papers.Selected]);
            Identify();
            papers.ItemSelected += _ => Identify();
            RoomLink(rack,T("Read","Читать"),() =>
            {
                var copy = latest[papers.Selected];
                Browse(copy.Scope,copy);
                desk.GrabFocus();
            }).Name = "wire-read";
        }
        desk.ItemSelected += i => Browse((WireScope)i);
        issues.ItemSelected += i => Read((int)i);
        follow.Toggled += yes =>
        {
            _simulator.SetWireSubscription((WireScope)desk.Selected,yes);
            RefreshWireNotice();
            Digest();
        };
        Digest();
        Browse(_simulator.RecommendedPapers(observer).FirstOrDefault()?.Scope ?? titles.FirstOrDefault(s => !wire.Muted.Contains(s)));
        BoldLabel(_newsColumns,T("TODAY’S NEWS   /   ","ЛЕНТА НА   /   ") + MatchDate(_world.CurrentDate),
            17,Burgundy).Name = "wire-today";
    }

    // Keep an attributed public quote separate from the dated news feed. In particular,
    // a group's statement about money is its statement, never a peek at its actual books.
    private void PrintOtherStands()
    {
        var ours = GetSelectedOrganization();
        var next = _simulator.UpcomingMatchdays(ours.Id)
            .FirstOrDefault(f => f.HomeClubId == ours.ClubId || f.AwayClubId == ours.ClubId);
        var opponent = next == null ? null : next.HomeClubId == ours.ClubId
            ? _world.Clubs[next.AwayClubId] : _world.Clubs[next.HomeClubId];
        var subjects = _world.Organizations.Values.Where(g => g.Id != ours.Id
                && (g.ClubId == ours.ClubId || g.ClubId == opponent?.Id))
            .OrderBy(g => g.ClubId == ours.ClubId ? 0 : 1).ThenBy(g => g.Name, System.StringComparer.Ordinal)
            .DistinctBy(g => g.ClubId)
            .Select(g => (Group: g, Note: PublicCityNote(g)))
            .Where(item => item.Note != null).ToArray();
        if (subjects.Length == 0) return;
        var row = Columns(_newsColumns, 24);
        row.Name = "news-other-stands";
        foreach (var (group, note) in subjects)
        {
            var column = ColumnBody(row);
            var shared = group.ClubId == ours.ClubId;
            var title = shared ? BiographyText("ON OUR STAND", "НА НАШЕЙ ТРИБУНЕ")
                : BiographyText("NEXT OPPONENT", "У СОПЕРНИКА") + "   /   " + OverviewDate(next.Date);
            BoldLabel(column, title, 17, Burgundy).AddThemeFontOverride("font", _figureFont);
            var link = RoomLink(column, OrganizationName(group.Id), () => OpenRelationshipsFor(group.Id));
            link.Name = "news-dossier-" + group.Id.Value.ToString("N");
            link.Icon = ClubBadge(group.ClubId);
            link.AddThemeConstantOverride("icon_max_width", 26);
            link.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            link.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            link.Alignment = HorizontalAlignment.Left;
            var source = IcebergEvidenceBasis(note) + (note.Date is { } date ? "   /   " + MatchDate(date) : "");
            OverviewLabel(column, source, 17, MutedInk);
            var statement = IcebergEvidenceWording(note);
            var prefix = _russian ? OrganizationName(group.Id) + ". " : group.Name + ": ";
            if (statement.StartsWith(prefix, System.StringComparison.Ordinal)) statement = statement[prefix.Length..];
            EditorialLabel(column, statement, 21, Ink);
        }
        Rule(_newsColumns, Ink, 2);
    }


    private void PrintDirectory(VBoxContainer page, Action back)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var directory=new PaperDirectory(_world,GetSelectedOrganization().Id);
        var spread=Columns(page,12);
        var register=DocumentSurface(spread,"document",Newsprint,1,18,14);
        var paper=DocumentSurface(spread,"fanzine",Sheet,2,24,16);
        string Title(PaperAccount account)=>account.Key.Desk is { } desk ? PaperName(desk) : account.Title;
        string Kind(AccountKind kind)=>kind switch
        {
            AccountKind.Author=>T("Reporter","Автор"),
            AccountKind.Reader=>T("Letters","Письма"),
            AccountKind.Portfolio=>T("Artist portfolio","Портфолио художника"),
            AccountKind.Group=>T("Group statements","Слово группы"),
            AccountKind.Club=>T("Club results","Матчи клуба"),
            _=>T("Newspaper","Редакция")
        };
        SeasonLink(register,T("Latest edition","Свежий выпуск"),"directory-return",back);
        Rule(register,Ink,3);
        BoldLabel(register,T("PUBLIC RECORD","ПУБЛИЧНЫЕ ЗАПИСИ"),17,Burgundy);
        if (directory.Accounts.Count==0)
        {
            EditorialLabel(paper,T("The first result, signed statement or shared report will open the index.",
                "Здесь появятся первые результаты, заявления групп и заметки с доски."),23,Ink);
            return;
        }

        var shelf=new VBoxContainer{Name="profile-year-register"};
        void Read(PaperAccount account,int pageNo,PaperYear year=null)
        {
            ClearChildren(paper);
            ClearChildren(shelf);
            var years=directory.Years(account.Key);
            shelf.Visible=years.Count>1;
            if (shelf.Visible)
            {
                Rule(shelf,Ink,2);
                BoldLabel(shelf,T("YEAR INDEX","ПО ГОДАМ")+"    /    "+Title(account),17,Burgundy);
                var closest=year==null ? 0 : Array.FindIndex(years.ToArray(),y=>y==year);
                int start=Math.Clamp(closest-1,0,Math.Max(0,years.Count-4));
                // Keep both ends within one click even for a century of results.
                foreach (var y in years.Take(1).Concat(years.Skip(start).Take(4)).Append(years[^1]).Distinct())
                {
                    var detail=account.Key.Kind==AccountKind.Club ?
                        T($"W {y.Won}   D {y.Drawn}   L {y.Lost}",$"В {y.Won}   Н {y.Drawn}   П {y.Lost}") :
                        T($"Entries {y.Count}",$"Записей {y.Count}");
                    var title=$"{y.Year}      /      {detail}";
                    if (y==year) BoldLabel(shelf,title,18,Ink);
                    else SeasonLink(shelf,title,"profile-open-year-"+y.Year,()=>Read(account,0,y))
                        .Alignment=HorizontalAlignment.Left;
                }
            }
            int pages=((year?.Count ?? account.Count)-1)/PaperDirectory.PageSize+1;
            var head=Columns(paper,10);
            BoldLabel(head,$"{Kind(account.Key.Kind).ToUpper(UiCulture)}   /   {pageNo+1} · {pages}",
                18,Burgundy).SizeFlagsHorizontal=SizeFlags.ExpandFill;
            if (years.Count>1)
            {
                var select=new OptionButton{Name="profile-year",FitToLongestItem=false,CustomMinimumSize=new Vector2(158,0)};
                head.AddChild(select);
                select.AddItem(T("All years","Все годы"),0);
                foreach (var y in years) select.AddItem($"{y.Year}   /   {y.Count}",y.Year);
                select.Select(year==null ? 0 : select.GetItemIndex(year.Year));
                select.ItemSelected+=index=>Read(account,0,index<=0 ? null : years[(int)index-1]);
            }
            if (pageNo>0)
                RoomLink(head,T("Newer","Новее"),()=>Read(account,pageNo-1,year),false).Name="profile-prev";
            if (pageNo+1<pages)
                RoomLink(head,T("Older","Раньше"),()=>Read(account,pageNo+1,year),false).Name="profile-next";
            EditorialLabel(paper,Title(account),34,Ink).Name="profile-title";
            Rule(paper,Ink,4);
            if (year!=null)
            {
                string run=account.Key.Kind==AccountKind.Club ?
                    T($"{year.Year}   /   W {year.Won}   D {year.Drawn}   L {year.Lost}   /   Goals {year.Scored}–{year.Conceded}",
                        $"{year.Year}   /   В {year.Won}   Н {year.Drawn}   П {year.Lost}   /   Мячи {year.Scored}–{year.Conceded}") :
                    T($"{year.Year}   /   Entries {year.Count}",$"{year.Year}   /   Записей {year.Count}");
                if (year.Questions>0) run+=T($"   ·   Queries {year.Questions}",$"   ·   Вопросов {year.Questions}");
                if (year.Corrections>0) run+=T($"   ·   Corrections {year.Corrections}",$"   ·   Уточнений {year.Corrections}");
                if (year.Answers>0) run+=T($"   ·   Replies {year.Answers}",$"   ·   Ответов {year.Answers}");
                BoldLabel(paper,run,17,Burgundy).Name="profile-totals";
            }
            var items=directory.Read(account.Key,pageNo,year?.Year);
            if (items[0].Cover==null && items[0].Photo==null && items[0].Match is {Result:{ } result} lead)
            {
                var photo=StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(_world.GroundIdOf(lead)?.Value));
                MemberPrint(paper,"profile-ground",photo,$"{LongDate(lead.Date)}   /   {GroundName(lead)}",
                    $"{FixtureLabel(lead)}    {result.HomeGoals}–{result.AwayGoals}",170,30);
            }
            foreach (var item in items)
            {
                var byline=LongDate(item.On)+(item.Byline==Title(account) ? "" : "   /   "+item.Byline);
                if (account.Key.Kind!=AccountKind.Club) BoldLabel(paper,byline,17,MutedInk);
                if (item.Featured)
                    BoldLabel(paper,T("Pinned by the author","Автор закрепил эту заметку"),17,Burgundy).Name="profile-pin";
                if (item.Cover is { } cover)
                {
                    string key="profile-art-"+cover.Performance.Value.ToString("N");
                    var client=OrganizationName(cover.Client);
                    var signature=cover.Artist+"  ×  "+CharacterName(cover.Partner);
                    var use=T("Display and print","Показ и печать");
                    DrawCoverProof(paper,cover.Design,cover.Performance,key,
                        $"{cover.Title}   /   № 1\n{signature}\n{use}   /   {client}",enlarged:true);
                    SeasonLink(paper,T("Original performance","Перформанс на трибуне"),key+"-source",
                        ()=>OpenArchiveRecord(cover.Performance));
                }
                if (item.Photo is { } image)
                {
                    if (item.Match is {Result:{ } played} match)
                        BoldLabel(paper,$"{FixtureLabel(match)}   {played.HomeGoals}–{played.AwayGoals}",18,Ink);
                    PrintExposure(paper,image,"profile-print-"+item.Source.Value.ToString("N"),true);
                }
                if (item.Statement is { } statement)
                    EditorialLabel(paper,OfficialCopy(statement),21,Ink);
                if (item.Question is { } question)
                    PrintWitnessQuestion(paper,question,item.Correction,false,"profile-question-"+question.Source.Source.Value.ToString("N"));
                else if (item.Voice is { } voice)
                    EditorialLabel(paper,ReaderLine(voice),22,Ink).Name="profile-letter";
                if (item.Copy!=null)
                    EditorialLabel(paper,T("Opinion · ","Мнение · ")+item.Copy,22,Ink);
                if (item.Correction!=null)
                    OverviewLabel(paper,PressAction(PressBook.Updated)+"   /   "+LongDate(item.Correction.Day)+"   ·   "+item.Correction.Copy,18,Burgundy);
                if (item.Answer!=null)
                    OverviewLabel(paper,T("Author’s reply · ","Ответ автора · ")+item.Answer.Byline+"   /   "+LongDate(item.Answer.On)+"   ·   "+PublicAnswer(item.Answer),18,Ink);
                var label=T("Read the signed statement","Открыть заявление с подписью");
                if (item.Match is {Result:{ } score} game)
                    label=item.Cover==null && ReferenceEquals(item,items[0]) ? T("Match record","Протокол матча") :
                        $"{MatchDate(game.Date)}   /   {FixtureLabel(game)}   {score.HomeGoals}–{score.AwayGoals}";
                var link=SeasonLink(paper,label,"profile-source-"+item.Source.Value.ToString("N"),
                    ()=>OpenArchiveRecord(item.Source));
                link.Alignment=HorizontalAlignment.Left;
                Rule(paper,RuleInk,1);
            }
        }
        foreach (var group in directory.Accounts.GroupBy(a=>a.Key.Kind))
        {
            var choices=group.OrderBy(Title,StringComparer.CurrentCulture).ToArray();
            var first=choices[0];
            var key="profile-"+group.Key;
            BoldLabel(register,Kind(group.Key),16,MutedInk);
            if (choices.Length==1)
            {
                var button=SeasonLink(register,$"{Title(first)}   /   {first.Count}",key,()=>Read(first,0));
                button.Alignment=HorizontalAlignment.Left;
            }
            else
            {
                var select=new OptionButton{Name=key,FitToLongestItem=false,SizeFlagsHorizontal=SizeFlags.ExpandFill};
                register.AddChild(select);
                select.AddItem(T("Select a name","Выбрать"));
                foreach (var account in choices) select.AddItem($"{Title(account)}   /   {account.Count}");
                select.ItemSelected+=index=>
                {
                    if (index>0) Read(choices[index-1],0);
                    select.Select(0);
                };
            }
        }
        register.AddChild(shelf);
        Read(directory.Accounts[0],0);
    }

    private void PrintStandCopies(VBoxContainer page,Action back)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var owner=GetSelectedOrganization();
        var copies=_simulator.StandCopies(owner.Id);
        var folder=DocumentSurface(page,"document",Newsprint,1,24,16);
        var bar=Columns(folder,12);
        BoldLabel(bar,T("GROUP COPIES","ТОЛЬКО ДЛЯ ГРУППЫ")+"   /   "+OrganizationName(owner.Id),19,Burgundy)
            .SizeFlagsHorizontal=SizeFlags.ExpandFill;
        RoomLink(bar,T("Latest edition","Свежий выпуск"),back).Name="circle-return";
        Rule(folder,Ink,3);
        if (copies.Count==0)
        {
            OverviewLabel(folder,T("No copies for this group.","Для этой группы нет заметок."),18,MutedInk);
            return;
        }
        var picker=new OptionButton{Name="circle-issue",FitToLongestItem=false,SizeFlagsHorizontal=SizeFlags.ExpandFill};
        folder.AddChild(picker);
        var detail=ColumnBody(folder);
        var ids=copies.Select(c=>c.Fixture).ToHashSet();
        var games=_world.Fixtures.Where(f=>ids.Contains(f.Id)).ToDictionary(f=>f.Id);
        foreach (var copy in copies)
        {
            var match=games[copy.Fixture];
            picker.AddItem(LongDate(copy.Day)+"   /   "+FixtureLabel(match));
        }
        void Read(int i)
        {
            ClearChildren(detail);
            var choice=copies[i];
            bool hidden=choice.Article==null;
            if (choice.Article is { } item)
            {
                var spread=Columns(detail,20);
                var story=ColumnBody(spread,1.4f);
                var proof=ColumnBody(spread);
                var match=games[choice.Fixture];
                var art=StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(_world.GroundIdOf(match)?.Value));
                var attendance=_world.MatchdayPlans.Single(p=>p.Outcome?.HistoryId==item.Attendance).Outcome;
                MemberPrint(proof,"circle-ground",art,LongDate(match.Date)+"   /   "+GroundName(match),
                    FixtureLabel(match),198,29);
                EditorialLabel(story,item.Byline,26,Ink);
                var line=EditorialLabel(story,T("Opinion · ","Мнение · ")+item.Copy,22,Ink);
                line.Name="circle-text";
                if (item.Updated is { } when)
                    OverviewLabel(story,PressAction(PressBook.Updated)+"   /   "+LongDate(when)+"   ·   "+item.Correction,
                        18,Burgundy).Name="circle-correction";
                var tally=T($"From our group · {attendance.Attendance} attended",$"От нашей группы · {attendance.Attendance} на трибуне");
                SeasonLink(proof,tally,"circle-attendance",()=>OpenArchiveRecord(item.Attendance));
                SeasonLink(story,item.Citation,"circle-source",()=>OpenArchiveRecord(item.Result));
            }
            else OverviewLabel(detail,T("Hidden in this group’s file.","Заметка скрыта в папке группы."),18,MutedInk);
            RoomLink(detail,hidden ? T("Show this copy","Показать заметку") : T("Hide this copy","Скрыть заметку"),()=>
            {
                _simulator.FileStandCopy(owner.Id,choice.Fixture,!hidden);
                copies=_simulator.StandCopies(owner.Id);
                Read(i);
            },false).Name="circle-file";
        }
        picker.ItemSelected+=index=>Read((int)index);
        Read(0);
    }
}
