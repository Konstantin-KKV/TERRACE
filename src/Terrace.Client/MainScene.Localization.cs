using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    internal const string LanguageSettingsPath = "user://interface.cfg";
    private static readonly CultureInfo RussianCulture = CultureInfo.GetCultureInfo("ru-RU");
    private bool _russian;
    private CultureInfo UiCulture => _russian ? RussianCulture : CultureInfo.InvariantCulture;

    private void ReadLanguage()
    {
        using var settings = new ConfigFile();
        if (settings.Load(LanguageSettingsPath) == Error.Ok)
            _russian = settings.GetValue("interface", "language", "en").AsString() == "ru";

        foreach (var argument in OS.GetCmdlineUserArgs())
        {
            if (argument == "--language=ru") _russian = true;
            if (argument == "--language=en") _russian = false;
        }
    }

    private void AddLanguageSelector(Container header)
    {
        var language = new OptionButton { Name = "interface-language", TooltipText = "Language / Язык" };
        language.AddItem("EN");
        language.AddItem("RU");
        language.Select(_russian ? 1 : 0);
        language.ItemSelected += index => Callable.From(() => ChangeLanguage(index == 1)).CallDeferred();
        header.AddChild(language);
    }

    private void ChangeLanguage(bool russian)
    {
        if (_russian == russian) return;
        var workspace = Workspace.Overview;
        foreach (var entry in _workspaces)
            if (entry.Value.Visible) workspace = entry.Key;

        var search = _archiveSearch.Text;
        var expense = _spendingAmount.Value;
        var purpose = _spendingPurpose.Text;
        var workshopTab = _workshopTabs.CurrentTab;
        var designName = _designName.Text;
        var author = DraftAuthor()?.Value;
        var sector = DraftField(_designSector);
        var zineTitle = _fanzineTitle.Text;
        var zineText = _fanzineText.Text;
        var printRun = _fanzineCopies.GetSelectedId();
        var handout = HandoutChoice(_issueHandout);
        _russian = russian;

        CloseReading();
        ResetWorldPages();
        ClearChildren(this);
        _workspaces.Clear();
        _navigationButtons.Clear();
        _relationshipScale.Clear();
        BuildInterface();
        // Layers and marks are retained across the rebuild. Bind them back to
        // their original name and geometry before issuing the next quote.
        if (_world.SelectedOrganizationId is { } group) FillDraftAuthors(_world.Organizations[group],author);
        _designName.Text = designName;
        _designName.Editable = _editedDesign == null;
        SetDraftField(_designSector,sector);
        if (HasSelectedLayer) ReadLayer(_selectedLayer);
        RefreshAll();
        ShowWorkspace(workspace);
        _archiveSearch.Text = search;
        if (workspace == Workspace.Records) ApplyArchiveFilter();
        _spendingAmount.Value = expense;
        if (_expenseEdit != null) _spendingAmount.GetLineEdit().Text = _expenseEdit;
        PreviewExpense();
        _spendingPurpose.Text = purpose;
        _workshopTabs.CurrentTab = workshopTab;
        _fanzineTitle.Text = zineTitle;
        _fanzineText.Text = zineText;
        _fanzineCopies.Select(Math.Max(0, _fanzineCopies.GetItemIndex(printRun)));
        for (var index = 0; index < _issueHandout.ItemCount; index++)
            if (_issueHandout.GetItemMetadata(index).AsString() == handout?.Value.ToString()) _issueHandout.Select(index);
        ShowFanzineQuote();

        using var settings = new ConfigFile();
        settings.Load(LanguageSettingsPath);
        settings.SetValue("interface", "language", russian ? "ru" : "en");
        var error = DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath("user://"));
        if (error == Error.Ok) error = settings.Save(LanguageSettingsPath);
        _statusLabel.Text = error == Error.Ok ? Ui("language-changed") : Ui("language-failed");
        if (FindChild("interface-language", true, false) is Control selector) selector.GrabFocus();
    }

    private string LocalText(IReadOnlyDictionary<string, (string English, string Russian)> catalog, string key, params object[] args)
    {
        if (!catalog.TryGetValue(key, out var entry))
        {
            GD.PushError($"Missing interface key: {key}");
            return key;
        }

        var template = _russian && !string.IsNullOrEmpty(entry.Russian) ? entry.Russian : entry.English;
        return args.Length == 0 ? template : string.Format(UiCulture, template, args);
    }

    private string Ui(string key, params object[] args) => LocalText(InterfaceText, key, args);

    private string LocalizedSkill(CharacterSkill skill) => Ui($"profile-skill-{skill}");

    private string MatchDate(DateOnly date) => date.ToString("d MMMM yyyy", UiCulture);

    private string LayoutName(string id, string label) => id switch
    {
        ChoreographyCatalog.CoordinatedFlags => Ui("flags"),
        ChoreographyCatalog.CardStripes => Ui("cards"),
        _ when _russian && StandDesignCatalog.TryParseLayoutId(id, out var designId, out var revision)
            && _world.StandDesigns.FirstOrDefault(item => item.Id == designId) is { } design => Ui("matchday-design-revision", design.Name, revision),
        _ => label
    };

    private static readonly IReadOnlyDictionary<string, (string English, string Russian)> InterfaceText =
        new Dictionary<string, (string English, string Russian)>(StringComparer.Ordinal)
        {
            ["display-settings"] = ("Display and sound", "Экран и звук"),
            ["organization"] = ("Organization", "Группа"),
            ["career"] = ("Personal career", "Личная карьера"),
            ["organization-mode"] = ("Organization mode", "Режим группы"),
            ["one-day"] = ("+1 day", "+1 день"),
            ["one-week"] = ("+7 days", "+7 дней"),
            ["next-fixture"] = ("To next fixture", "К матчу"),
            ["save"] = ("Save", "Сохранить"),
            ["load"] = ("Load", "Загрузить"),
            ["nav-room"] = ("Group Room", "Штаб"),
            ["nav-assembly"] = ("Assembly", "Собрание"),
            ["assembly-title"] = ("Assembly and people", "Собрание и люди"),
            ["assembly-constitution"] = ("Group constitution", "Устав группы"),
            ["assembly-governance"] = ("Governance decision", "Порядок управления"),
            ["assembly-adopt-governance"] = ("Adopt governance", "Изменить порядок управления"),
            ["assembly-members"] = ("Members", "Состав"),
            ["assembly-recruitment"] = ("Recruitment", "Приём в группу"),
            ["assembly-authority"] = ("Authority and factions", "Влияние и позиции"),
            ["assembly-leadership"] = ("Leadership decision", "Кто ведёт группу"),
            ["assembly-branches"] = ("Regional branches", "Региональные отделения"),
            ["assembly-agenda"] = ("On the agenda", "На повестке"),
            ["assembly-group-details"] = ("{0}\n{1} · {2}\nMembers: {3} · {4}", "{0}\n{1} · {2}\nУчастников: {3} · {4}"),
            ["assembly-single-leader"] = ("Single leader", "Единоличное руководство"),
            ["assembly-collective-council"] = ("Collective council", "Совет группы"),
            ["assembly-democratic"] = ("Democratic", "Голосование участников"),
            ["assembly-bid-help"] = ("Select a supporter to review what the group knows and which routes could qualify their bid.",
                "Выберите болельщика, чтобы узнать, что о нём известно и как он может вступить в группу."),
            ["assembly-no-bids"] = ("No unaffiliated supporters of this club and no open bids.", "Свободных болельщиков и открытых заявок пока нет."),
            ["assembly-statements"] = ("Members’ statements", "Мнения участников"),
            ["assembly-who-has-a-say"] = ("Who has a say", "Кто имеет право голоса"),
            ["assembly-no-dispute"] = ("No policy question is open.", "Открытых споров пока нет."),
            ["assembly-club-materials"] = ("Should we accept the club's offer to pay for stand materials?", "Принять предложение клуба оплатить материалы для трибуны?"),
            ["assembly-open-admission"] = ("Should match-going supporters be admitted without a member's word?", "Принимать постоянных зрителей без рекомендации участника?"),
            ["assembly-raise"] = ("Raise: {0}", "Вынести на обсуждение: {0}"),
            ["assembly-consult"] = ("Consult members", "Спросить участников"),
            ["assembly-raised"] = ("Raised {0}", "Внесено {0}"),
            ["assembly-bloc"] = ("{0}\nAuthority weight {1}", "{0}\nВес голосов: {1}"),
            ["assembly-accept-funding"] = ("Accept club funding", "Принять помощь клуба"),
            ["assembly-self-funded"] = ("Stay self-funded", "Оставить самофинансирование"),
            ["assembly-open-doors"] = ("Open the doors", "Принимать без рекомендации"),
            ["assembly-member-word"] = ("Keep to a member’s word", "Сохранить рекомендацию участника"),
            ["assembly-settled"] = ("{0} · {1}\nDecision: {2}.", "{0} · {1}\nРешение: {2}."),
            ["assembly-settled-opposition"] = ("On record for the other position: {0}.", "Другую позицию открыто поддерживали: {0}."),
            ["assembly-settled-promoted"] = ("{0} became an organizer as part of the agreement.", "{0} получает роль организатора по этому соглашению."),
            ["assembly-funding-cash"] = ("This decision sets the group’s policy. Any separate payment appears in the ledger.", "Решение закрепляет позицию группы. Отдельная оплата будет видна в кассе."),
            ["assembly-open-minutes"] = ("Read the decision in the archive", "Открыть решение в архиве"),
            ["archive-policy-settled"] = ("Assembly decision", "Решение собрания"),
            ["relationship-internal-policy"] = ("Positions inside the group", "Позиции внутри группы"),
            ["relationship-policy-member-stance"] = ("{0} said: {1}.", "{0} · заявленная позиция: {1}."),
            ["relationship-policy-current-trust"] = ("{0} → {1} · current trust {2:+0;-0;0}", "{0} → {1} · доверие сейчас {2:+0;-0;0}"),
            ["relationship-policy-no-statements"] = ("No member had put a position on record.", "Участники не заявили свою позицию."),
            ["assembly-open-review"] = ("Open a leadership review", "Обсудить руководство"),
            ["assembly-negotiate"] = ("Put this settlement to those who decide", "Вынести условия соглашения на решение"),
            ["assembly-agreement-accepted"] = ("The settlement was accepted and entered in the minutes.", "Соглашение принято и внесено в протокол."),
            ["assembly-agreement-refused"] = ("The proposal was refused. Change the terms or put the leadership to a vote.", "Предложение отклонено. Измените условия или проведите голосование за руководителя."),
            ["assembly-office"] = ("Led by {0}; leadership confidence {1}.", "Руководитель — {0}. Доверие к руководству — {1}."),
            ["assembly-vacant"] = ("The leadership is vacant.", "Место руководителя свободно."),
            ["assembly-who-decides"] = ("Who decides: {0}", "Кто принимает решение: {0}"),
            ["assembly-decider-leader"] = ("The leader decides alone or seeks consent weighted by authority.", "Действующий руководитель решает сам или запрашивает согласие с учётом влияния участников."),
            ["assembly-decider-vacant"] = ("Senior members decide, weighted by authority.", "Организаторы, ветераны и активные участники решают с учётом своего влияния."),
            ["assembly-decider-council"] = ("The council needs two thirds of its seats.", "Решает совет. У каждого места один голос. Для согласия нужны две трети голосов. Если мест меньше двух, в совет входят активные участники."),
            ["assembly-decider-democratic"] = ("A settlement needs more than half of the voting members.", "У каждого голосующего один голос. Для согласия нужно больше половины голосов."),
            ["assembly-no-leadership-decision"] = ("No leadership decision is open.", "Вопрос о руководстве пока не открыт."),
            ["archive-start-kind"] = ("Campaign started", "Начало кампании"),
            ["archive-start-record"] = ("A new campaign began with fictional pilot organizations, characters, and clubs.", "Началась новая кампания с вымышленными группами, персонажами и клубами."),
            ["budget-balances"] = ("Ordinary cash {0:0.00} · restricted funds {1:0.00} · total {2:0.00}",
                "Свободно в кассе {0:0.00} · целевые средства {1:0.00} · всего {2:0.00}"),
            ["profile-search"] = ("Find by name", "Поиск по имени"),
            ["profile-all-roles"] = ("All member roles", "Все роли"),
            ["profile-no-match"] = ("No members match these filters.", "По этим условиям никого не найдено."),
            ["profile-leads-group"] = ("Leads {0}.", "Руководит группой «{0}»."),
            ["profile-skills"] = ("Experience: {0}", "Опыт: {0}"),
            ["profile-skill-CulturalWork"] = ("cultural work", "культурная работа"),
            ["profile-skill-Logistics"] = ("logistics", "логистика"),
            ["profile-skill-Finance"] = ("finance", "финансы"),
            ["profile-skill-CommunityWork"] = ("community work", "общественная работа"),
            ["profile-skill-Strategy"] = ("strategy", "стратегия"),
            ["profile-skill-Mentorship"] = ("mentorship", "наставничество"),
            ["profile-select-member"] = ("Select a member to inspect their profile.", "Выберите участника, чтобы открыть его профиль."),
            ["profile-earned-role"] = ("Last matchday role earned on {0}.", "Последняя роль за работу на матчах получена {0}."),
            ["profile-status"] = ("Member status: {0}", "Роль в группе: {0}"),
            ["profile-prospect"] = ("Prospective member", "Может вступить в группу"),
            ["profile-identity"] = ("{0}  |  age {1}\nClub affinity: {2}\n{3}", "{0}  |  возраст: {1}\nБолеет за «{2}»\n{3}"),
            ["profile-stepped-back"] = ("Stepped back from office on {0}.", "Передал должность {0}."),
            ["member-candidate"] = ("Candidate", "Кандидат"),
            ["member-new"] = ("New member", "Новый участник"),
            ["member-regular"] = ("Regular member", "Участник"),
            ["member-active"] = ("Active member", "Активный участник"),
            ["member-organizer"] = ("Organizer", "Организатор"),
            ["member-veteran"] = ("Veteran", "Ветеран"),
            ["member-inactive"] = ("Inactive member", "Не участвует"),
            ["member-former"] = ("Former member", "Бывший участник"),
            ["member-expelled"] = ("Expelled", "Исключён"),
            ["nav-matchday"] = ("Matchday", "День матча"),
            ["nav-relationships"] = ("Relationships", "Отношения"),
            ["iceberg-no-other-group"] = ("No other organization to assess.", "Других групп пока нет."),
            ["iceberg-if-claims-hold"] = ("If open claims hold · {0}", "Если сведения подтвердятся · {0}"),
            ["iceberg-insufficient"] = ("Known evidence: {0}. At least {1} records are needed for a tier.", "Известных сведений: {0}. Для оценки нужно хотя бы {1}."),
            ["iceberg-confidence"] = ("Confidence: {0}. Known evidence: {1}.", "Уверенность: {0}. Известных сведений: {1}."),
            ["iceberg-confidence-low"] = ("low", "низкая"),
            ["iceberg-confidence-moderate"] = ("moderate", "средняя"),
            ["iceberg-confidence-high"] = ("high", "высокая"),
            ["iceberg-no-public-records"] = ("Nothing public is known yet.", "Публичных сведений пока нет."),
            ["iceberg-no-own-records"] = ("No dealings, obligations, or grievances of our own are recorded.", "Общих дел, обязательств и претензий в наших записях пока нет."),
            ["iceberg-no-claims"] = ("No claims yet. Discreet inquiries may surface something.", "Сведений для проверки пока нет. Можно навести справки."),
            ["iceberg-unconfirmed"] = ("Unconfirmed", "Не проверено"),
            ["iceberg-credible"] = ("Credible", "Подкреплено"),
            ["iceberg-confirmed"] = ("Confirmed", "Подтверждено"),
            ["iceberg-disputed"] = ("Disputed", "Оспорено"),
            ["iceberg-outdated"] = ("Outdated", "Устарело"),
            ["iceberg-one-source"] = ("Only one source has spoken.", "Сведение получено из одного источника. До проверки оно не влияет на оценку отношений."),
            ["iceberg-independent-source"] = ("An independent source agreed.", "Второй независимый источник подтвердил то же самое. Сведение учитывается в оценке отношений."),
            ["iceberg-direct-confirmation"] = ("The other group confirmed it.", "Другая группа подтвердила это сама."),
            ["iceberg-contradiction"] = ("A check contradicted the claim.", "Проверка дала противоречащие сведения. Запись сохраняется в истории."),
            ["iceberg-no-longer-applies"] = ("A check found the claim no longer applies.", "По результатам проверки это уже не так."),
            ["iceberg-second-source"] = ("Check with a second source ({0} units)", "Проверить у второго источника ({0})"),
            ["iceberg-direct-question"] = ("Ask them directly (free)", "Спросить напрямую (бесплатно)"),
            ["iceberg-direct-caution"] = ("They may evade the question and resent being asked.", "Собеседник может уйти от ответа и счесть вопрос неуместным."),
            ["iceberg-pilot-finances"] = ("", "Railway Terrace негласно направила резерв на защиту своего участника. Денег у группы меньше, чем она говорит."),
            ["iceberg-pilot-merger"] = ("", "Павел Морозов хочет объединить обе группы под своим руководством."),
            ["iceberg-pilot-stand"] = ("", "North Stand Collective собирается перестать делить домашнюю трибуну с другими группами."),
            ["iceberg-inquiry-recorded"] = ("Inquiries paid ({0:0.00} units, kept private). New unconfirmed claim: \"{1}\"",
                "Оплачены закрытые справки ({0:0.00}). Новое непроверенное сведение: «{1}»"),
            ["iceberg-meeting-request"] = (" They made a request: see Pending decisions.", " Их просьба доступна в повестке собрания."),
            ["iceberg-meeting-recorded"] = ("Open meeting held with {0} ({1:0.00} units, public).{2}", "Прошла открытая встреча с группой «{0}» ({1:0.00}).{2}"),
            ["iceberg-claim-checked"] = ("Claim checked: {0}. {1}", "Сведение проверено. Статус: {0}. {1}"),
            ["iceberg-action-failed"] = ("Not done: {0}", "Действие недоступно. {0}"),
            ["iceberg-no-payment"] = ("Action rejected. No funds were spent and nothing was recorded.", "Действие отклонено. Расходов и новых записей нет."),
            ["matchday-open-stand-workshop"] = ("Open stand design workshop", "Открыть мастерскую оформления"),
            ["workshop-return-fixture"] = ("Back to bookings for {0}", "К брони на {0}"),
            ["nav-workshop"] = ("Terrace Workshop", "Мастерская"),
            ["nav-museum"] = ("Museum", "Музей"),
            ["table-latest"] = ("Latest table", "Последняя таблица"),
            ["table-final"] = ("FINAL RESULT ({0})", "ИТОГ СЕЗОНА ({0})"),
            ["table-completed"] = ("{0} completed. Title · {1}", "{0} завершён. Титул · {1}"),
            ["table-upcoming-season"] = ("Season complete. Next: {0} begins {1}.", "Следующий сезон · {0}, начало {1}."),
            ["table-no-exchange"] = ("No change of division · shared place at a promotion or relegation boundary.",
                "Состав дивизионов прежний · на границе повышения или вылета команды поделили место."),
            ["table-exchange"] = ("Leaving the division · {0}  |  Joining · {1}", "Покидает дивизион · {0}  |  Входит · {1}"),
            ["table-progress"] = ("{0} ({1}): {2} of {3} rounds played, {4} of {5} fixtures.\nNext round: {6}  |  Final round: {7}\nRanking: points (3 win, 1 draw), goal difference, goals scored, then head-to-head among level clubs.",
                "{0} ({1}) · Туры {2} из {3}, матчи {4} из {5}.\nСледующий тур · {6}  |  Последний тур · {7}\nПорядок мест · очки (3 за победу, 1 за ничью), разница мячей, голы, затем личные встречи."),
            ["table-provenance-Fictional"] = ("fictional", "вымышленный"),
            ["table-provenance-Simulated"] = ("simulated", "смоделированный"),
            ["table-provenance-Verified"] = ("verified", "проверенный"),
            ["table-provenance-Unverified"] = ("unverified", "непроверенный"),
            ["table-row"] = ("{0} {1}{2}  |  P{3} W{4} D{5} L{6}  |  {7}-{8} ({9:+0;-0;0})  |  {10} pts",
                "{0} {1}{2}  |  И{3} В{4} Н{5} П{6}  |  {7}-{8} ({9:+0;-0;0})  |  {10} очк."),
            ["table-champion"] = ("Champion", "Чемпион"),
            ["table-shared-title"] = ("Co-champion", "Разделил титул"),
            ["table-your-club"] = ("your club", "ваш клуб"),
            ["nav-world"] = ("World & calendar", "Мир и календарь"),
            ["nav-ledger"] = ("Ledger & archive", "Касса и архив"),
            ["language-changed"] = ("Interface language changed.", "Язык интерфейса изменён."),
            ["language-failed"] = ("The interface language changed for this session. The preference could not be saved.", "Язык изменён для текущего сеанса. Не удалось сохранить настройку."),
            ["saved"] = ("Campaign saved.", "Кампания сохранена."),
            ["replace-save-title"] = ("Replace saved campaign", "Замена сохранения"),
            ["replace-save-question"] = ("Replace the saved campaign with this one?", "Заменить сохранённую кампанию текущей?"),
            ["replace-save-accept"] = ("Replace", "Заменить"),
            ["replace-save-cancel"] = ("Cancel", "Отмена"),
            ["campaign-current-slot"] = ("Campaign save slot {0}", "Ячейка сохранения {0}"),
            ["main-menu"] = ("Main menu", "Главное меню"),
            ["leave-campaign-question"] = ("Return to the main menu? Unsaved progress will be lost.", "Вернуться в главное меню? Несохранённый прогресс будет потерян."),
            ["leave-campaign-accept"] = ("Return to menu", "Выйти в меню"),
            ["menu-open-failed"] = ("The main menu could not be opened.", "Не удалось открыть главное меню."),
            ["loading-campaign"] = ("Loading campaign…", "Загружается кампания…"),
            ["load-missing"] = ("This slot is empty. Save the current campaign to use it.",
                "Эта ячейка пуста. Сохраните в неё текущую кампанию."),
            ["load-failed"] = ("Could not load this save. The current campaign is still active.",
                "Не удалось загрузить сохранение. Текущая кампания остаётся открытой."),
            ["loaded"] = ("Campaign loaded.", "Кампания загружена."),
            ["loaded-with-exchange-warning"] = ("Campaign loaded. The new exchange route is unavailable in this save.",
                "Кампания загружена. Новый маршрут обмена недоступен в этом сохранении."),
            ["expense-purpose"] = ("Spending purpose", "Назначение расхода"),
            ["spend"] = ("Spend", "Оплатить"),
            ["expense-recorded"] = ("Recorded expense for {0}.", "Расход группы {0} внесён в кассу."),
            ["flags"] = ("Coordinated flags", "Флаги по секторам"),
            ["cards"] = ("Card stripes", "Полосы из карточек"),
            ["banner"] = ("Banner and stand materials", "Баннер и материалы для трибуны"),
            ["rail"] = ("Group rail tickets", "Групповые билеты на поезд"),
            ["coach"] = ("Chartered coach", "Заказной автобус"),
            ["foreign-rail"] = ("Cross-border rail", "Международный поезд"),
            ["foreign-coach"] = ("Cross-border charter", "Международный автобус"),
            ["national"] = ("National supporters' allocation", "Места для болельщиков сборной"),
            ["display-complete"] = ("complete display", "полное оформление"),
            ["display-partial"] = ("incomplete display", "неполное оформление"),
            ["display-missed"] = ("not shown", "оформление не состоялось"),
            ["v"] = ("{0} v {1}", "{0} — {1}"),
            ["ground-empty"] = ("Empty", "Пусто"),
            ["ground-missing"] = ("Missing", "Не хватило"),
            ["group-selected"] = ("Selected {0}. Decisions waiting: {1}. Other organizations' pending events are decided automatically on the next advance.",
                "Группа {0}. Открытые решения: {1}. Другие группы ответят на свои события, когда время пойдёт дальше."),
            ["no-next-fixture"] = ("No unplayed fixtures remain in the calendar. Use +1 day or +7 days to continue.",
                "Несыгранных матчей в календаре нет. Чтобы продолжить, нажмите «+1 день» или «+7 дней»."),
            ["advance"] = ("Days elapsed: {0}   ·   Matches: {1}   ·   ", "Прошло дней: {0}   ·   Матчи: {1}   ·   "),
            ["advance-personal"] = ("Personal funds: {0:0.00} units.", "Личные средства: {0:0.00}."),
            ["advance-group"] = ("Dues received: {0:0.##}   ·   Pending decisions: {1}", "Взносы: {0:0.##}   ·   Открытые решения: {1}"),
            ["advance-matchday"] = ("   ·   Match reports: {0}", "   ·   Отчёты о матчах: {0}"),
            ["advance-display"] = ("   ·   Stand displays recorded: {0}", "   ·   Отчёты о перформансах: {0}"),
            ["advance-relations"] = ("   ·   Relations changed.", "   ·   Изменились отношения с другой группой."),
            ["advance-season"] = (" The league season is complete: see League season for the final result.", " Сезон завершён. Итоги открываются в календаре."),
            ["matchday-no-calendar"] = ("The club has no fixtures in the calendar.", "В календаре клуба нет матчей."),
            ["matchday-outline"] = (" The outline shows the planned pattern.", " Контур показывает задуманный рисунок."),
            ["matchday-holders-unknown"] = ("No projection is available for these terms today. Who takes part is settled on matchday.", "Пока неизвестно, сколько мест займут. Состав уточнится в день матча."),
            ["matchday-no-limit"] = ("No seat limit.", "Без ограничения мест."),
            ["matchday-no-display"] = ("No choreography was prepared for this match.", "На этот матч хореографию не готовили."),
            ["matchday-no-booking"] = ("Nothing was booked for this match.", "К этому матчу ничего не бронировали."),
            ["matchday-no-attendance"] = ("The group had nothing committed, so no attendance was recorded for it.", "Группа ничего не бронировала, поэтому явка не учитывалась."),
            ["home"] = ("home", "дома"),
            ["away"] = ("away", "в гостях"),
            ["matchday-members"] = ("Members", "Состав группы"),
            ["matchday-no-members"] = ("No current members.", "В группе пока никого нет."),
            ["matchday-access"] = ("Access", "Допуск"),
            ["matchday-fan-id"] = ("Fan ID is required at this ground. ", "На этот стадион нужен Fan ID. "),
            ["matchday-id-held"] = ("Every member holds one.", "Он есть у всех в группе."),
            ["matchday-unpaid"] = ("Nothing paid for this day", "Оплат по этому матчу нет"),
            ["matchday-paid"] = ("Paid so far", "Уже оплачено"),
            ["matchday-net-paid"] = ("Paid after refund", "Расходы после возврата"),
            ["matchday-withdrawal-date"] = ("Away travel cancelled on {0}", "Выезд отменён {0}"),
            ["matchday-withdrawal-upcoming"] = ("The group has no seats booked for this trip.", "Группа сняла бронь мест на этот выезд."),
            ["matchday-withdrawal-played"] = ("Nobody travelled on this booking.", "По этой брони никто не выехал."),
            ["matchday-compare"] = ("Compare options in the Group Room", "Сравнить варианты в штабе"),
            ["matchday-plan-link"] = ("Open this matchday plan", "Открыть план этого матча"),
            ["matchday-partner-link"] = ("Standing with {0}", "Отношения с группой «{0}»"),
            ["matchday-exchange-arrangement"] = ("Exchange arrangement", "Организация обмена"),
            ["matchday-booking-actual"] = ("{0}: {1} of {2} members attended.", "{0}: на матче были {1} из {2} участников группы."),
            ["matchday-trial-spot"] = ("A home booking with actual attendance opens one trial place for a candidate.",
                "Бронь на домашний матч даёт одно место на пробу кандидату, если группа придёт."),
            ["matchday-booking-confirmed"] = ("{0}, confirmed {1}. Attendance is recorded on matchday.",
                "{0}, бронь от {1}. Явка будет известна после матча."),
            ["matchday-display"] = ("Stand choreography", "Хореография сектора"),
            ["matchday-allocation"] = ("Allocation", "Квота мест"),
            ["matchday-home-banner"] = ("Banner and stand materials", "Баннер и материалы для трибуны"),
            ["matchday-travel-closed"] = ("Travel booking closed after {0}. No fare paid.", "Бронь проезда закрылась после {0}. Оплаты за проезд не было."),
            ["matchday-travel"] = ("Travel", "Выезд"),
            ["matchday-not-booked"] = ("Nothing was booked.", "Брони не было."),
            ["matchday-not-served"] = ("No option serves this match.", "На этот матч вариантов нет."),
            ["matchday-book-dated"] = ("Pay {0} · {1} · {2}", "Оплатить {0} · {1} · {2}"),
            ["matchday-played-picker"] = ("played", "сыгран"),
            ["matchday-played-lock"] = ("The match on {0} has been played. Choose an upcoming fixture to make a booking.",
                "Матч {0} уже сыгран. Для брони выберите предстоящую встречу."),
            ["matchday-booking-binding"] = ("Payment is final. Check the fixture date before confirming.",
                "Оплата окончательная. Проверьте дату матча перед подтверждением."),
            ["matchday-booking-inline-terms"] = ("Book by {0}. Cash after payment {1}. Payment is final.",
                "Бронь до {0} включительно. После оплаты в кассе останется {1}. Оплата окончательная."),
            ["matchday-choreography"] = ("Home-stand display", "Оформление домашней трибуны"),
            ["matchday-layout"] = ("Layout", "Схема"),
            ["matchday-prepared-with"] = ("Prepare with", "С кем готовим"),
            ["matchday-display-shares"] = ("{0} paid {1} and {2} paid {3}.", "Группа «{0}» внесла {1}, группа «{2}» внесла {3}."),
            ["matchday-display-self-paid"] = ("Our group paid {0}.", "Группа внесла {0}."),
            ["matchday-display-receipt"] = ("{0} · confirmed {1}. At least {2} participants. {3}", "«{0}» · подтверждено {1}. Нужно участников: {2}. {3}"),
            ["matchday-display-solo"] = ("On our own", "Своими силами"),
            ["matchday-display-joint"] = ("With {0}", "Вместе с «{0}»"),
            ["matchday-display-unavailable"] = ("The selected display is unavailable.", "Выбранное оформление недоступно."),
            ["matchday-display-preview"] = ("{0} · {1}. Payment is final. Attendance is recorded on matchday.",
                "«{0}» · {1}. Оплата окончательная. Явка будет известна после матча."),
            ["matchday-display-joint-quote"] = ("With {0} · our share {1} · their share {2} · {3} of ours and {4} of theirs.",
                "С группой «{0}» · наш взнос {1} · их взнос {2} · наших участников {3}, их участников {4}."),
            ["matchday-display-solo-quote"] = ("On our own · {0}.", "Своими силами · {0}."),
            ["matchday-display-estimate"] = ("Expected {0} of {1} needed · {2} · cash after payment {3}.",
                "Ожидается {0} из {1} необходимых · {2} · после оплаты останется {3}."),
            ["matchday-display-quality"] = ("Estimated quality {0}/100.", "Ожидаемое качество {0}/100."),
            ["matchday-display-partner-policy"] = ("Ask at least {0} days before the fixture. The partner needs available members, an open slot and at least {1} left after its payment. A refusal is recorded and costs nothing.",
                "Предложите минимум за {0} дн. до матча. Партнёру нужны свободные участники и место в плане матча. После оплаты у него должно остаться хотя бы {1}. Отказ попадёт в историю и ничего не стоит."),
            ["matchday-display-propose"] = ("Offer to {0} · {1} · our share {2}", "Предложить группе «{0}» · {1} · наш взнос {2}"),
            ["matchday-display-record-empty"] = ("No confirmed displays or proposals yet.", "Подтверждённых оформлений и предложений пока нет."),
            ["matchday-display-record-title"] = ("Display record", "История оформления трибуны"),
            ["matchday-booking-estimate"] = ("{0} · {1} · {2} Expected {3} of {4}. Cash after payment {5}. Book by {6}.",
                "{0} · {1} · {2} Ожидается {3} из {4}. В кассе останется {5}. Бронь до {6} включительно."),
            ["matchday-record-empty"] = ("No confirmed bookings yet.", "Подтверждённых броней пока нет."),
            ["matchday-record-title"] = ("Booking record", "История бронирований"),
            ["matchday-record-awaiting"] = ("awaiting matchday", "матч впереди"),
            ["matchday-record-attendance"] = ("{0} of {1} attended", "Пришли {0} из {1}"),
            ["matchday-booked-status"] = ("{0} booked {1}. The payment is in the cashbook.", "Группа «{0}» оплатила «{1}». Расход внесён в кассовую книгу."),
            ["matchday-booking-rejected"] = ("Booking unavailable. {0}", "Бронь недоступна. {0}"),
            ["matchday-booking-too-late"] = ("Booking closes before matchday.", "Бронь закрывается до дня матча."),
            ["matchday-booking-short"] = ("Short by {2}. Cost {0}, available {1}.", "Не хватает {2}. Цена {0}, в кассе {1}."),
            ["matchday-booking-access-block"] = ("Fan ID restrictions or the boycott keep every available member out.",
                "Никто из доступных участников не сможет пройти из-за Fan ID или бойкота."),
            ["matchday-booking-licence"] = ("The federation has suspended the club's international licence.", "Федерация приостановила международную лицензию клуба."),
            ["matchday-open-paid"] = ("Open paid plan · {0}", "Открыть оплаченный план · {0}"),
            ["matchday-bookings-link"] = ("Bookings, partners and designs for any fixture", "Бронь, партнёры и эскизы по матчам"),
            ["matchday-bookings-tip"] = ("Cross-border and national options, joint proposals, saved stand designs, and the full matchday record.", "Международные матчи, матчи сборных, совместные предложения, эскизы и полная история."),
            ["matchday-no-preparation"] = ("No choreography was prepared.", "Хореографию не готовили."),
            ["matchday-pending"] = ("No choreography ordered yet.", "Хореографию пока не заказали."),
            ["matchday-no-participants"] = ("Nobody took part.", "Никто не участвовал."),
            ["matchday-nobody"] = ("nobody", "никто"),
            ["matchday-bookings-title"] = ("Bookings, partners and designs", "Бронь, партнёры и эскизы"),
            ["matchday-back"] = ("Back to the plan", "Назад к схеме"),
            ["ledger-title"] = ("Ledger and archive", "Касса и архив"),
            ["ledger-cashbook"] = ("Cashbook", "Кассовая книга"),
            ["ledger-available"] = ("available to spend", "свободно в кассе"),
            ["ledger-no-transactions"] = ("No transactions recorded yet.", "Операций пока нет."),
            ["ledger-display"] = ("Choreography", "Оформление трибуны"),
            ["ledger-travel"] = ("Away travel", "Выезд"),
            ["ledger-preparation"] = ("Matchday preparation", "Подготовка к матчу"),
            ["ledger-group-expense"] = ("Organizational expense", "Расход группы"),
            ["ledger-operations"] = ("Group operating costs", "Текущие расходы группы"),
            ["ledger-operations-recurring"] = ("Monthly running costs", "Ежемесячное содержание группы"),
            ["budget-recurring-breakdown"] = (
                "Monthly at current membership and rates · dues {0:0.00} · operating costs {1:0.00} · retained {2:0.00}",
                "За месяц при текущем составе и ставках · взносы {0:0.00} · текущие расходы {1:0.00} · в кассу {2:0.00}"),
            ["budget-operations-policy"] = (
                "The first eight paying members' dues stay with the group. Running costs use 90% of the additional dues.",
                "Взносы первых восьми плательщиков остаются в кассе. Из дополнительных взносов 90% уходит на содержание группы."),
            ["calendar"] = ("Football calendar", "Календарь матчей"),
            ["calendar-matchday"] = ("Open matchday →", "Открыть день матча →"),
            ["calendar-rules"] = ("Read club rules →", "Условия допуска →"),
            ["calendar-empty"] = ("No fixtures on the calendar", "В календаре нет матчей"),
            ["calendar-no-scheduled"] = ("No scheduled fixtures.", "Матчи пока не назначены."),
            ["calendar-fan-id"] = ("Fan ID required at the ground", "На стадионе нужен Fan ID"),
            ["calendar-registration"] = ("Registration opens {0}", "Регистрация откроется {0}"),
            ["calendar-result"] = ("Result {0}–{1}", "Счёт {0}–{1}"),
            ["calendar-round"] = ("{0} R{1}  |  ", "{0} · тур {1}  |  "),
            ["calendar-national"] = ("  |  National friendly in {0}", "  |  Матч сборных · {0}"),
            ["calendar-exchange"] = ("  |  Club exchange in {0}", "  |  Международная встреча клубов · {0}"),
            ["calendar-table"] = ("League table", "Турнирная таблица"),
            ["calendar-supporter-exchange"] = ("Supporter exchange", "Встречи болельщиков"),
            ["calendar-club-rules"] = ("Club rules", "Правила клуба"),
            ["calendar-regional-economy"] = ("Regional economy", "Экономика региона"),
            ["budget"] = ("Budget & oversight", "Бюджет и ревизия"),
            ["budget-rules"] = ("Restricted money is held apart from ordinary cash and may only be spent on its purpose. Donated money is bound to its purpose; money allocated by headquarters can be redirected only by a self-governing branch, on its own responsibility.",
                "Целевые средства хранятся отдельно и расходуются по назначению. Пожертвования сохраняют своё назначение. Перенаправить средства штаба может только самостоятельное отделение под свою ответственность."),
            ["matchday-quote"] = ("Not booked. Quoted today: {0}.", "Брони нет. Сегодня предлагают: {0}."),
            ["matchday-travel-paid"] = ("{0}, paid. {1}", "{0}. Оплачено. {1}"),
            ["matchday-seats"] = ("{0} seats.", "Мест: {0}."),
            ["matchday-travel-unknown"] = ("Who goes is settled on matchday.", "Состав выезда определится в день матча."),
            ["matchday-home-projected"] = ("Expected in the home end · {0} of {1}. Attendance is recorded on matchday.", "На домашней трибуне ожидаются {0} из {1}. Явку отметят в день матча."),
            ["matchday-travel-projected"] = ("Projection from today's members: {0} of {1} go. Who goes is settled on matchday.", "По текущему составу поедут {0} из {1}. Выездной состав уточнится в день матча."),
            ["matchday-display-open"] = ("Choreography for {0} is undecided.", "Хореография на {0} ещё не утверждена."),
            ["matchday-travel-open"] = ("No travel is booked for {0}.", "Выезд на {0} пока не забронирован."),
            ["matchday-projected-one"] = ("{0} member projected to be available today.", "По текущему составу свободен {0} участник."),
            ["matchday-projected-many"] = ("{0} members projected to be available today.", "По текущему составу свободно участников: {0}."),
            ["ledger-fixture"] = ("Open the paid fixture", "Открыть оплаченный матч"),
            ["ledger-fixture-date"] = ("Open paid fixture · {0}", "Открыть оплаченный матч · {0}"),
            ["archive-booking-kind"] = ("Booking confirmed", "Бронь оплачена"),
            ["archive-booking-record"] = ("{0} paid {4} for {1}. Match: {2} · {3}.", "Группа «{0}» оплатила «{1}» за {4}. Матч: {2} · {3}."),
            ["archive-title"] = ("Campaign archive", "Архив кампании"),
            ["archive-year-tip"] = ("Show one calendar year", "Записи за один календарный год"),
            ["archive-search"] = ("Text or YYYY-MM-DD", "Текст или ГГГГ-ММ-ДД"),
            ["archive-fixture"] = ("Open the fixture record", "Открыть запись матча"),
            ["ledger-expense"] = ("Record an expense", "Внести расход"),
            ["archive-all-years"] = ("All years", "Все годы"),
            ["archive-empty"] = ("No records yet.", "Записей пока нет."),
            ["archive-no-match"] = ("No records match.", "Ничего не найдено."),
            ["matchday-participated"] = ("{0} took part · minimum {1}", "Участвовали {0} · минимум {1}"),
            ["matchday-display-paid"] = ("{0}, paid. {1} places needed.", "{0}. Оплачено. Нужно участников: {1}."),
            ["matchday-holders"] = ("Projection from today's members: {0} of {1} places held. Who takes part is settled on matchday.", "По текущему составу занято {0} мест из {1}. Участие уточнится в день матча."),
            ["matchday-went"] = ("{0}: {1} of {2} members went.", "{0}. Поехали {1} из {2}."),
            ["matchday-names-went"] = ("Went: {0}.", "Поехали: {0}."),
            ["matchday-left"] = (" Did not go: {0}.", " Остались: {0}."),
            ["matchday-ground"] = ("{0}, {1}. {2}, {3}.", "{0} · {1}. {2}, {3}."),
            ["matchday-score"] = ("Result: {0} {1}–{2} {3}", "Счёт: {0} {1}–{2} {3}"),
            ["matchday-bal"] = ("The group holds {0} now.", "Сейчас в кассе {0}."),
            ["matchday-stamp"] = ("Paid {0}, {1}", "Оплачено {0} · {1}"),
            ["matchday-display-status"] = ("{0}: {1}. {2} took part, with {3} needed.", "{0}: {1}. Участвовали {2}, требовалось {3}."),
            ["matchday-design-revision"] = ("{0} (revision {1})", "{0} (версия {1})"),
            ["matchday-display-result-quality"] = (" Scored {0} of 100.", " Качество: {0} из 100."),
            ["matchday-display-on"] = ("{0}, confirmed {1}. Needs {2}.{3}", "{0}. Подтверждено {1}. Нужно участников: {2}.{3}"),
            ["matchday-participants"] = ("Took part: {0}.", "Участвовали: {0}."),
            ["archive-previous"] = ("Newer", "Новее"),
            ["archive-next"] = ("Older", "Старее"),
            ["archive-range"] = ("Records {0}–{1} of {2}", "Записи {0}–{1} из {2}"),
            ["archive-count"] = ("{0} records", "Всего записей: {0}"),
            ["archive-filtered-count"] = ("Showing {0} of {1} records", "Найдено: {0} из {1}"),
            ["archive-display-confirmed"] = ("Choreography confirmed", "Оформление подтверждено"),
            ["archive-division-decision"] = ("Promotion and relegation", "Повышение и вылет"),
            ["archive-exhibition-opened"] = ("Exhibition opened", "Выставка открыта"),
            ["archive-exhibition-closed"] = ("Exhibition closed", "Выставка закрыта"),
            ["archive-display-record"] = ("{0} confirmed {1} for {2} on {3}. Paid {4}. Participants needed: {5}.", "{0}: подтверждено оформление «{1}» на матч {2}, {3}. Оплачено {4}. Нужно участников: {5}.")
        };
}
