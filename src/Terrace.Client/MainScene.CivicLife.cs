using System;
using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private CountryId? _civicNation;
    private EventId? _civicEdition;

    private string CivicTitle(PublicChange change) => change switch
    {
        PublicChange.Opening => BiographyText("Government at the start","Правительство на старте"),
        PublicChange.NewTerm => BiographyText("Change of cabinet","Новый состав правительства"),
        PublicChange.Caretaker => BiographyText("Interim administration","Временная администрация"),
        PublicChange.Renewed => BiographyText("Cabinet confirmed","Полномочия продлены"),
        PublicChange.OpeningUp => BiographyText("Wider consultation","Обсуждения станут шире"),
        PublicChange.Tightening => BiographyText("Closer oversight","Больше контроля"),
        _ => BiographyText("Priorities unchanged","Прежний курс")
    };

    private VBoxContainer _civicDesk;

    private string CivicPlace(CountryId id)
    {
        if (id == Terrace.Simulation.PilotWorldGeography.DomesticCountry)
            return BiographyText("Domestic pilot","Страна пилотной лиги");
        if (_russian && _world.Circuits.SelectMany(r => r.Regions).FirstOrDefault(r => r.Country == id.Value) is {} area)
            return area.CountryRu;
        return PassportCountry(_world.Countries[id].Name);
    }

    private bool CivicCalendarOnly(CountryId id) => _world.CircuitOrigin != null &&
        !_world.ClubTransitions.Any(t=>t.CountryId==id);

    private string CivicAgenda(NationalInstitutionalProfile paper) => CivicCalendarOnly(paper.Country)
        ? paper.Priority() switch
        {
            PublicPriority.Interim => BiographyText("An interim cabinet handles public bookings.",
                "Заявки на открытые встречи рассматривает временная администрация."),
            PublicPriority.Consultation => BiographyText("Local organisers have a voice in public consultations.",
                "Городские организаторы участвуют в открытых обсуждениях."),
            PublicPriority.Oversight => BiographyText("Open events face closer review.",
                "Заявки на открытые мероприятия проверяют тщательнее."),
            _ => BiographyText("Organisers follow the ordinary filing timetable.",
                "Действует обычный порядок подачи заявок.")
        }
        : paper.Priority() switch
    {
        PublicPriority.Interim => BiographyText("An interim cabinet favours keeping existing terms until its mandate is settled.",
            "Временная администрация предпочитает сохранить прежний порядок до решения о полномочиях."),
        PublicPriority.Consultation => BiographyText("The cabinet favours broader consultation. Attendance shortfalls and supporter submissions carry more weight.",
            "Правительство расширяет обсуждения. Ассоциация внимательнее отнесётся к недопускам и обращениям групп."),
        PublicPriority.Oversight => BiographyText("The cabinet favours oversight. Wider registration is more likely to reach the association's agenda.",
            "Правительство усиливает надзор. Ассоциация с большей вероятностью расширит перечень матчей с регистрацией."),
        _ => BiographyText("The cabinet gives priority to continuity. Existing procedures carry more weight at review.",
            "Для правительства важна преемственность. При пересмотре у действующих правил больше шансов сохраниться.")
    };

    private string ReadingNotice(NationalInstitutionalProfile paper)
    {
        int local=Terrace.Simulation.CommunityEventCatalog.Find(CommunityEventKind.Culture).LeadDays;
        int days=Terrace.Simulation.CommunityEventCatalog.OpenReadingDays(paper);
        return BiographyText($"Apply in advance · open reading {days} days, local {local}. Paid dates stand.",
            $"Подать заявку заранее · открытый вечер за {days} дн., местный за {local}. Оплаченные даты в силе.");
    }

    private string CivicArchive(NationalInstitutionalProfile report) =>
        BiographyText("Fictional chronicle","Вымышленная хроника") + "   /   " + CivicPlace(report.Country) +
        "   ·   " + CivicTitle(report.Change) + "\n" + CivicAgenda(report) + "\n" +
        BiographyText("Only a separate association ruling can change stadium access.",
            "Условия входа на стадион меняет только отдельное решение ассоциации.");

    private void SeeCivicPaper(NationalInstitutionalProfile paper)
    {
        if (!_workspaces[Workspace.World].Visible) ShowWorkspace(Workspace.World);
        _coastView = false;
        _civicNation = paper.Country;
        _civicEdition = paper.Record;
        RefreshCivicDesk();
        OpenWorldPage(6);
    }

    private void RefreshCivicDesk()
    {
        ClearChildren(_civicDesk);
        bool enabled = _world.CivicLife.Count != 0;
        _worldLinks[6].Visible = enabled;
        _worldPapers.SetTabHidden(6,!enabled);
        if (!enabled)
        {
            _civicNation = null;
            _civicEdition = null;
            return;
        }
        if (_world.CoastAgreements.Count == 0) _coastView = false;
        var countries = _world.CivicLife.Select(c => c.Country).Distinct().ToArray();
        var local = _world.CircuitOrigin != null ? _world.CountryOf(GetSelectedOrganization().ClubId)?.Id : null;
        var country = _civicNation is { } chosen && countries.Contains(chosen) ? chosen : local ?? countries[0];
        var copies = _world.CivicLife.Where(c => c.Country == country).Reverse().ToArray();
        var paper = copies.FirstOrDefault(e => e.Record == _civicEdition) ?? copies[0];
        var prior = copies.FirstOrDefault(e => e.Record == paper.Previous);
        var index = new HFlowContainer { Name = "civic-chronicle" };
        _civicDesk.AddChild(index);
        foreach (var id in countries)
        {
            var button = RoomLink(index,CivicPlace(id),() =>
            {
                _coastView = false;
                _civicNation = id;
                _civicEdition = null;
                RefreshCivicDesk();
                FocusIntakeTarget(_civicDesk.FindChild("civic-year",true,false) as Control);
            },false);
            button.Name = "civic-country-" + Array.IndexOf(countries,id);
            StyleIndexEntry(button,!_coastView && id == country);
        }
        if (_world.CoastAgreements.Count > 0)
        {
            var agreement = RoomLink(index,BiographyText("Two Coasts","Два берега"),ShowCoastChronicle,false);
            agreement.Name = "civic-coasts";
            StyleIndexEntry(agreement,_coastView);
        }
        var date = new OptionButton { Name = "civic-year", AccessibilityName = BiographyText("Edition","Выпуск") };
        index.AddChild(date);
        foreach (var edition in copies) date.AddItem(MatchDate(edition.On));
        date.Select(Array.IndexOf(copies,paper));
        date.ItemSelected += choice =>
        {
            _civicEdition = choice == 0 ? null : copies[(int)choice].Record;
            RefreshCivicDesk();
            FocusIntakeTarget(_civicDesk.FindChild("civic-year",true,false) as Control);
        };
        if (_coastView)
        {
            BuildCoastPaper(_world.CoastAgreements.First(a => a.Issued == paper.On));
            return;
        }
        var observer=GetSelectedOrganization().Id;
        var period=_simulator.ReadCivicPeriod(observer,paper.Record);
        if(period?.PreviousCabinet is {} former)
            RoomLink(index,BiographyText("← Previous cabinet","← Прошлый состав"),
                ()=>SeeCivicPaper(former),false).Name="civic-previous-cabinet";
        if(period?.NextCabinet is {} next)
            RoomLink(index,BiographyText("Next cabinet →","Следующий состав →"),
                ()=>SeeCivicPaper(next),false).Name="civic-next-cabinet";
        var spread = Columns(_civicDesk,10);
        var print = WorldPhotograph(spread,"civic-front","world_station_hall",.86f,432,
            BiographyText("FICTIONAL WORLD CHRONICLE","ХРОНИКА ВЫМЫШЛЕННОГО МИРА") + "   /   " + MatchDate(paper.On),
            CivicTitle(paper.Change));
        print.Name = "civic-publication";
        print.SetMeta("source",paper.Record.Value.ToString());
        OverviewLabel(print,CivicPlace(country) + BiographyText($"   ·   Cabinet {paper.Cabinet} since {MatchDate(paper.Since)}",
            $"   ·   Состав № {paper.Cabinet} с {MatchDate(paper.Since)}"),18,Sheet);
        var desk = DocumentSurface(spread,"document",Sheet,1.14f,22,18);
        EditorialLabel(desk,CivicCalendarOnly(country) ? BiographyText("Public events","Открытые встречи")
            : BiographyText("Mandate and stadium access","Курс и правила входа"),27,Burgundy);
        OverviewLabel(desk,CivicAgenda(paper),19,Ink).Name = "civic-direction";
        if(paper.Change!=PublicChange.Opening)
            OverviewLabel(desk,ReadingNotice(paper),18,Ink).Name="civic-reading-notice";
        if(paper.Charter.Custom())
        {
            string T(string en,string ru)=>BiographyText(en,ru);
            string Rate(CivicRate rate)=>rate switch
            {
                CivicRate.Low=>T("low","низкая"), CivicRate.Standard=>T("standard","средняя"),
                CivicRate.High=>T("high","высокая"), _=>T("preset","авто")
            };
            var review=T("Reform frequency · ","Частота реформ · ")+Rate(paper.Charter.Reviews);
            var swings=T("Volatility · ","Изменчивость · ")+Rate(paper.Charter.Swings);
            OverviewLabel(desk,review+"   /   "+swings,17,Ink).Name="civic-settings";
        }
        var policy = _world.ClubTransitions.FirstOrDefault(c => c.CountryId == country);
        var hearing = policy?.AccessReviews?.LastOrDefault(r => _world.CivicOn(country,r.OpenedOn)?.Record == paper.Record);
        if (hearing != null)
        {
            string note = hearing.Decision is { } ruling ? RulingText(policy,ruling) :
                BiographyText("The association will decide on ","Ассоциация примет решение ") + MatchDate(hearing.DecisionOn);
            OverviewLabel(desk,BiographyText("Association follow-up · ","Рассмотрение ассоциацией · ")+note,18,Burgundy).Name = "civic-response";
            var files=new HFlowContainer();
            desk.AddChild(files);
            var source=hearing.Decision?.Record ?? hearing.Record;
            var day=hearing.Decision?.AdoptedOn ?? hearing.OpenedOn;
            SeasonLink(files,BiographyText("Source · ","Документ · ")+MatchDate(day),
                "civic-hearing-record",()=>OpenArchiveRecord(source));
            SeasonLink(files,BiographyText("Current club rules","Правила клуба сейчас"),
                "civic-access",() => OpenWorldPage(2));
        }
        else
        {
            OverviewLabel(desk,CivicCalendarOnly(country)
                ? BiographyText("The association sets stadium admission rules separately.",
                    "Правила входа на стадион устанавливает футбольная ассоциация отдельно.")
                : BiographyText("This edition has not been used in a hearing. It does not change stadium rules.",
                    "Этот выпуск ещё не рассматривали на слушаниях. Сам по себе он не меняет правила входа."),17,MutedInk);
            if (policy?.AccessReviews?.LastOrDefault(r => r.OpenedOn < paper.On) is { } earlier &&
                _world.CivicOn(country,earlier.OpenedOn) is { } basis)
                SeasonLink(desk,BiographyText("Earlier hearing · ","Предыдущие слушания · ") + MatchDate(earlier.OpenedOn),
                    "civic-prior-hearing",() => SeeCivicPaper(basis));
        }
        Rule(desk,Ink,2);
        BoldLabel(desk,BiographyText("PUBLIC MOOD   /   GAME INDICES OUT OF 100",
            "НАСТРОЕНИЯ   /   ИГРОВЫЕ ИНДЕКСЫ ИЗ 100"),17,Ink);
        string Trend(int value,int? previous) => previous is { } last ? $"{value}   ({value-last:+0;-0;0})" : value.ToString();
        PrintLine(desk,BiographyText("Trust in institutions","Доверие к институтам"),Trend(paper.Mood.Trust,prior?.Mood.Trust));
        PrintLine(desk,BiographyText("Interest in culture","Интерес к культуре"),Trend(paper.Mood.Culture,prior?.Mood.Culture));
        PrintLine(desk,BiographyText("Civic participation","Гражданское участие"),Trend(paper.Mood.Voice,prior?.Mood.Voice));
        PrintLine(desk,BiographyText("Institutional stability","Устойчивость институтов"),Trend(paper.Stability,prior?.Stability));
        var evidence = paper.Signals;
        var context = new System.Collections.Generic.List<string>();
        if (evidence.DisruptedDays > 0) context.Add(BiographyText($"transport disruption · {evidence.DisruptedDays} days",
            $"перебои с транспортом · {evidence.DisruptedDays} дн."));
        if (evidence.Culture > 0) context.Add(BiographyText("cultural events and issues · ","культурные встречи и выпуски · ")+evidence.Culture);
        if (evidence.Meetings > 0) context.Add(BiographyText("meetings held · ","встречи · ")+evidence.Meetings);
        if (evidence.Understaffed > 0) context.Add(BiographyText("short of volunteers · ","не хватило добровольцев · ")+evidence.Understaffed);
        if (evidence.Admissions > 0) context.Add(BiographyText("admissions · ","прошли на стадион · ")+evidence.Admissions);
        if (evidence.Unserved > 0) context.Add(BiographyText("unserved · ","остались за воротами · ")+evidence.Unserved);
        var summary = prior == null ? BiographyText("Starting conditions for this campaign.","Начальные условия кампании.") :
            context.Count > 0 ? BiographyText("Since the previous edition · ","После прошлого выпуска · ") + string.Join(", ",context) :
            BiographyText("No new local pressure recorded this year.","Новых местных потрясений в этом году не зафиксировано.");
        OverviewLabel(desk,summary,17,MutedInk).Name = "civic-factors";
        if(period!=null) CivicSources(desk,period);
        SeasonLink(desk,BiographyText("Read in the archive","Открыть в архиве"),"civic-record",() => OpenArchiveRecord(paper.Record));
    }

    private void CivicSources(VBoxContainer desk,Terrace.Simulation.CivicPeriod period)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var links=new HFlowContainer();
        desk.AddChild(links);
        void Receipt(EventId source,DateOnly date,string caption,string key)
        {
            if(_simulator.HistoryTextFor(source,period.Observer)==null) return;
            SeasonLink(links,caption+" · "+MatchDate(date),key,()=>OpenArchiveRecord(source));
        }
        if(period.Meeting?.Outcome is {} room)
            Receipt(room.HistoryId,room.Date,T("Our meeting","Наша встреча"),"civic-our-room");
        if(period.Issue is {} issue)
            Receipt(issue.HistoryId,issue.PublishedOn,T("Our issue","Наш выпуск"),"civic-our-issue");
        if(period.Match?.Outcome is {} plan)
            Receipt(plan.HistoryId,plan.ResolvedOn,T("Our attendance","Наша явка"),"civic-our-gate");
        links.Visible=links.GetChildCount()>0;
        if(period.Offer is not {} draft) return;
        var day=MatchDate(draft.Preview.Date);
        var cost=Money(draft.Preview.Cost);
        var source=draft.Funding.FundId==null ? T("group cash","касса") : T("community fund","целевой фонд");
        OverviewLabel(desk,T(
            "The October edition counts evenings held by September 30. A booking alone has no effect on the survey.",
            "В октябрьский выпуск попадут встречи, прошедшие до конца сентября. Сама оплата на опрос не влияет."),17,Ink);
        SeasonLink(desk,T("Book a story evening · ","Назначить вечер историй · ")+day+"   /   "+cost+" · "+source,
            "civic-book-evening",()=>RunCultureAction(()=>
            {
                _simulator.BookCivicEvening(period);
                return T("Evening booked · ","Вечер назначен · ")+day;
            }));
    }
}
