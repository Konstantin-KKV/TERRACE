using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private string PassageText(string reason) => reason switch
    {
        CoastAgreement.Frozen => BiographyText(reason,"Ассоциации приостановили новые клубные обмены."),
        CoastAgreement.Closed => BiographyText(reason,"Новые поездки по обмену пока не разрешены."),
        CoastAgreement.Notice => BiographyText(reason,"К дате поездки приём заявок на въезд уже будет закрыт."),
        CoastAgreement.TooLate => BiographyText(reason,"Для разрешения на въезд нужно подать заявку за пять дней до матча."),
        _ => reason
    };

    private bool _coastView;

    private string GovernmentContact(CoastAgreement report) => report.Contact switch
    {
        DiplomaticContact.Cooperative => BiographyText("Cooperation","Сотрудничество"),
        DiplomaticContact.Strained => BiographyText("Strained relations","Напряжённые отношения"),
        _ => BiographyText("Regular contact","Обычные контакты")
    };

    private string Passage(VisitorRule rule) => rule switch
    {
        VisitorRule.Closed => BiographyText("New visits paused","Приём заявок закрыт"),
        VisitorRule.Permit => BiographyText("Permit · 5 days","Виза · 5 дней"),
        _ => BiographyText("Standard booking","Без визового сбора")
    };

    private string ClubAccord(CoastAgreement report) => report.ClubAccord
        ? BiographyText("In force","Действует") : BiographyText("Suspended","Приостановлено");

    private string CoastArchive(CoastAgreement report) =>
        BiographyText("Fictional agreement with Norhaven · ","Вымышленное соглашение с Норхейвеном · ") +
        MatchDate(report.Issued) + "\n" + GovernmentContact(report) + "   /   " + Passage(report.Entry) +
        BiographyText("\nClub exchange agreement · ","\nСоглашение о клубных обменах · ") + ClubAccord(report) +
        BiographyText("   /   From ","   /   С ") + MatchDate(report.Effective) + "\n" +
        BiographyText("Earlier travel bookings remain valid. A separate federation licence may still be required.",
            "Прежняя бронь транспорта сохраняется. Клубу по-прежнему может потребоваться лицензия федерации.");

    private void ShowCoastChronicle()
    {
        _coastView = true;
        _civicEdition = null;
        RefreshCivicDesk();
        OpenWorldPage(6);
    }

    private void BuildCoastPaper(CoastAgreement report)
    {
        var spread = Columns(_civicDesk,10);
        var print = WorldPhotograph(spread,"coast-print","world_station_platform",.87f,436,
            BiographyText("FICTIONAL AGREEMENT   /   TWO COASTS","ВЫМЫШЛЕННОЕ СОГЛАШЕНИЕ   /   ДВА БЕРЕГА"),
            GovernmentContact(report));
        print.Name = "coast-governments";
        print.SetMeta("source",report.Record.Value.ToString());
        var pending = report.Effective > _world.CurrentDate;
        OverviewLabel(print,BiographyText("Domestic pilot   /   Norhaven","Страна пилотной лиги   /   Норхейвен"),19,Sheet);
        OverviewLabel(print,BiographyText("Published · ","Объявлено · ") + MatchDate(report.Issued),18,Sheet);
        var desk = DocumentSurface(spread,"document",Sheet,1.13f,20,16);
        EditorialLabel(desk,(pending ? BiographyText("Notice · from ","Объявлено на ") :
            BiographyText("Terms from ","Условия с ")) + MatchDate(report.Effective),26,Burgundy).Name = "coast-date";
        if (pending && _world.CoastOn(_world.CurrentDate) is { } current)
            OverviewLabel(desk,BiographyText("Still in force · ","Пока действует · ") + Passage(current.Entry) +
                "   /   " + ClubAccord(current),17,MutedInk).Name = "coast-pending";
        PrintLine(desk,BiographyText("Visitor entry","Въезд болельщиков"),Passage(report.Entry));
        PrintLine(desk,BiographyText("Club exchange agreement","Соглашение ассоциаций"),ClubAccord(report));
        if (report.Entry == VisitorRule.Permit)
            OverviewLabel(desk,BiographyText("One fee per exchange · 18 to visit or 12 to host. Travellers must book at least five days ahead.",
                "Сбор за весь обмен · 18 за выезд или 12 за приём. Транспорт нужно оформить минимум за пять дней."),17,Ink);
        OverviewLabel(desk,BiographyText("Earlier bookings stand. The federation licence and the national match have separate rules.",
            "Прежняя бронь сохраняется. У лицензии федерации и матча сборных свои правила."),17,Ink);
        Rule(desk,Ink,2);
        BoldLabel(desk,BiographyText("SUPPORTER CONTACTS","КОНТАКТЫ БОЛЕЛЬЩИКОВ"),17,Burgundy);
        var owner = GetSelectedOrganization().Id;
        var attended = _simulator.InternationalProgramsOf(owner).Where(p => p.OrganizerId == owner &&
            p.Kind != InternationalProgramKind.NationalMatch && p.Outcome is { Participants.Count: >0 } trip &&
            trip.On < report.Issued).ToArray();
        OverviewLabel(desk,BiographyText($"Before publication · our group attended {attended.Length} exchanges. Friendships depend on shared experience.",
            $"К дате выпуска группа участвовала в обменах · {attended.Length}. Дружба зависит от совместного опыта."),17,Ink);
        var links = new HFlowContainer();
        desk.AddChild(links);
        RoomLink(links,BiographyText("Current offers","Предложения сейчас"),() => OpenWorldPage(1)).Name = "coast-offers";
        RoomLink(links,BiographyText("Archive","Архив"),() => OpenArchiveRecord(report.Record)).Name = "coast-archive";
        foreach (var source in new[]{report.OriginMandate,report.PartnerMandate})
        {
            var country = _world.CivicLife.Single(r => r.Record == source);
            RoomLink(links,CivicPlace(country.Country),() => SeeCivicPaper(country))
                .Name = country.Country == report.Origin ? "coast-local" : "coast-partner";
        }
    }

    private string PrintStayTitle(string kind) => kind switch
    {
        PrintResidency.Stayed=>BiographyText("A second home for the printmaker","Новый дом для печатника"),
        PrintResidency.Left=>BiographyText("Back to Northport","Возвращение в Нортпорт"),
        _=>BiographyText("A printmaker from Northport","Печатник из Нортпорта")
    };

    private string PrintStayNote(string kind)
    {
        var stay=_world.PrintStay;
        var artist=CharacterName(PrintResidency.Guest);
        var club=_world.Clubs[PrintResidency.Athletic].Name;
        if (kind==PrintResidency.Began)
            return BiographyText($"{artist} · {club}. The group paid {Money(PrintResidency.Cost)} for lodging in Moscow until {MatchDate(stay.ReviewOn())}.",
                $"{artist} · {club}. Группа оплатила жильё в Москве до {MatchDate(stay.ReviewOn())}. Расход — {Money(PrintResidency.Cost)}.");
        var dates=stay.Work(_world).Where(e=>e.EventDate<stay.ReviewOn()).Select(e=>MatchDate(e.EventDate)).ToArray();
        var result=kind==PrintResidency.Stayed
            ? BiographyText($"{artist} stayed in Moscow and still supports {club}. One further evening per year until 65.",
                $"{artist} остался в Москве и продолжает болеть за {club}. До 65 лет он может вести ещё один вечер в год.")
            : BiographyText($"{artist} returned to Northport. The lodging payment is final.",
                $"{artist} вернулся в Нортпорт. Оплата жилья не возвращается.");
        return result+"\n"+BiographyText("Joint evenings","Совместные вечера")+$"   {dates.Length} / 2   "+string.Join(" · ",dates);
    }

    private void PrintTableInvitation(Organization owner)
    {
        var agreed=_world.PrintStay;
        if (agreed==null)
        {
            var offer=_simulator.PrintStayOffer(owner.Id);
            if (offer==null)
            {
                var visit=_world.InternationalPrograms.LastOrDefault(p=>p.OrganizerId==owner.Id && p.PartnerId==PrintResidency.Assembly &&
                    p.Kind==InternationalProgramKind.VisitAbroad && p.Outcome is {Participants.Count:>=2});
                if (visit!=null && owner.ClubId==DepotPlacement.Club &&
                    _world.CurrentDate.DayNumber-visit.Outcome.On.DayNumber<=60 && visit.Outcome.On.DayNumber<=System.DateOnly.MaxValue.DayNumber-60)
                    OverviewLabel(_exchangeLead,BiographyText(
                        $"Print table · {MatchDate(visit.Outcome.On.AddDays(7))} — {MatchDate(visit.Outcome.On.AddDays(60))}. Requires a visitor agreement without fees and a returning host.",
                        $"Мастерская · {MatchDate(visit.Outcome.On.AddDays(7))} — {MatchDate(visit.Outcome.On.AddDays(60))}. Нужны безвизовый обмен и участник той поездки."),17,MutedInk);
                return;
            }
            BoldLabel(_exchangeLead,PrintStayTitle(PrintResidency.Began),20,Burgundy).Name="guest-grant";
            var artist=CharacterName(PrintResidency.Guest);
            OverviewLabel(_exchangeLead,BiographyText(
                $"{artist} offers to work in Moscow. Six weeks of lodging cost 90. Two local evenings cost 35 each. Hold them at least a week apart with someone from your trip. Without both, the guest goes home. No refund.",
                $"{artist} готов поработать в Москве. Жильё на шесть недель стоит 90. Два вечера по 35 нужно провести с участником выезда с интервалом от недели. Если не успеете, гость уедет. Деньги за жильё не вернутся."),18,Ink);
            var hire=RoomLink(_exchangeLead,BiographyText("Pay for lodging","Оплатить жильё")+"   /   "+Money(PrintResidency.Cost),
                ()=>RunCultureAction(()=>
                {
                    _simulator.HostPrintGuest(offer);
                    return PrintStayTitle(PrintResidency.Began);
                }));
            hire.Name="guest-house";
            hire.Disabled=owner.Cash<PrintResidency.Cost;
            return;
        }
        if (agreed.Host!=owner.Id) return;
        var kind=agreed.Decision==null ? PrintResidency.Began : agreed.Settled ? PrintResidency.Stayed : PrintResidency.Left;
        BoldLabel(_exchangeLead,PrintStayTitle(kind),20,Burgundy).Name="guest-grant";
        OverviewLabel(_exchangeLead,PrintStayNote(kind),18,Ink).Name="guest-outcome";
        var joined=agreed.Work(_world);
        if (agreed.Decision==null)
            BoldLabel(_exchangeLead,BiographyText("Joint evenings","Совместные вечера")+$"   {joined.Length} / 2",18,Ink).Name="guest-count";
        var links=new HFlowContainer();
        _exchangeLead.AddChild(links);
        RoomLink(links,BiographyText("Lodging","Жильё"),()=>OpenArchiveRecord(agreed.Opening)).Name="guest-opening";
        if (agreed.Decision is { } verdict)
            RoomLink(links,BiographyText("Decision","Решение"),()=>OpenArchiveRecord(verdict)).Name="guest-decision";
        if (joined.LastOrDefault()?.Outcome is { } recent)
            RoomLink(links,BiographyText("Last evening","Последний вечер"),()=>OpenArchiveRecord(recent.HistoryId)).Name="guest-evening";
        if (agreed.Decision!=null && !agreed.Settled) return;
        if (agreed.Settled) PrintSchool(owner);
        if (_simulator.NextSharedEvening(owner.Id) is { } proposal)
        {
            var quote=PrintQuote(proposal);
            var pay=RoomLink(_exchangeLead,BiographyText("Book story evening","Оплатить вечер историй")+"   /   "+quote,
                ()=>RunCultureAction(()=>
                {
                    _simulator.ScheduleCommunityEvent(owner.Id,CommunityEventKind.Culture,CommunityEventScale.Local,proposal.Date,null);
                    return quote;
                }));
            pay.Name="guest-session";
            pay.Disabled=proposal.Funding.First(f=>f.FundId==null).UnavailableReason!=null;
        }
        else if (_world.CommunityEvents.FirstOrDefault(e=>e.OrganizationId==owner.Id && e.Kind==CommunityEventKind.Culture && e.Outcome==null) is { } pending)
            OverviewLabel(_exchangeLead,BiographyText("Next story evening","Ближайший вечер историй")+"   /   "+MatchDate(pending.EventDate),17,Burgundy).Name="guest-pending";
    }

    private string PrintQuote(CommunityEventPreview night) =>
        MatchDate(night.Date)+"   /   "+Money(night.Cost)+BiographyText(
            $"   ·   People {night.ExpectedParticipants}   /   Stories {night.EstimatedImpact}",
            $"   ·   Участников {night.ExpectedParticipants}   /   Историй {night.EstimatedImpact}");

    private string PrintInterest(bool parallel) => parallel
        ? BiographyText("I want to learn the language of Norhaven for parallel captions. I follow Northport Athletic as well as Red Stars.",
            "Хочу учить язык Норхейвена и делать подписи на двух языках. Кроме Red Stars, теперь слежу за Northport Athletic.")
        : BiographyText("I want to print our own oral history using Northport blocks. I only support Red Stars.",
            "Хочу печатать наши рассказы с нортпортских клише. Болею только за Red Stars.");

    private string PrintCredit(PrintLesson edition) =>
        MatchDate(edition.On)+"   /   "+CharacterName(edition.Teacher)+"  →  "+CharacterName(edition.Pupil)+
        "\n«"+PrintInterest(edition.Captions)+"»\n"+BiographyText("Skills · Cultural work","Навык · Культурная работа");

    private void PrintSchool(Organization owner)
    {
        if (_world.PrintLessons.LastOrDefault() is { } latest)
        {
            OverviewLabel(_exchangeLead,PrintCredit(latest),17,Ink).Name="guest-editor";
            var papers=new HFlowContainer();
            _exchangeLead.AddChild(papers);
            foreach (var item in _world.PrintLessons)
                RoomLink(papers,BiographyText("Programme","Программка")+"   /   "+item.On.Year,()=>OpenArchiveRecord(item.Credit))
                    .Name="guest-credit-"+item.On.Year;
            OverviewLabel(_exchangeLead,BiographyText(
                "After a week the editor can cover one evening a year if the mentor is unavailable. A later intake can learn from the editor.",
                "Через неделю редактор может заменить наставника на одном вечере в год. Со временем сможет обучить следующее поколение."),16,MutedInk);
        }
        if (_simulator.NextOpenPrintEvening(owner.Id) is not { } open) return;
        var preview=open.Preview;
        var learner=CharacterName(open.Pupil);
        var teacher=CharacterName(open.Teacher);
        BoldLabel(_exchangeLead,BiographyText("Open edition","Открытый выпуск")+"   /   "+teacher+" → "+learner,18,Burgundy).Name="guest-proposal";
        OverviewLabel(_exchangeLead,BiographyText(
            $"{learner} wants to join the workshop. Four people must attend, including both editors. A local evening with the same mentor will postpone this edition.",
            $"{learner} хочет участвовать в выпуске. Нужны четверо, включая обоих редакторов. Если провести обычный вечер с тем же наставником, новый выпуск придётся отложить."),17,Ink);
        OverviewLabel(_exchangeLead,open.Captions
            ? BiographyText("Proposal · Captions in two languages","Замысел · Подписи на двух языках")
            : BiographyText("Proposal · Local stories in Northport prints","Замысел · Местные истории в нортпортских оттисках"),17,Burgundy);
        var quote=PrintQuote(preview);
        var book=RoomLink(_exchangeLead,BiographyText("Fund open evening","Оплатить открытый вечер")+"   /   "+quote,
            ()=>RunCultureAction(()=>
            {
                _simulator.ScheduleCommunityEvent(owner.Id,CommunityEventKind.Culture,CommunityEventScale.Open,preview.Date,null);
                return quote;
            }));
        book.Name="guest-teach";
        book.Disabled=preview.Funding.First(f=>f.FundId==null).UnavailableReason!=null;
    }

    private void ShowPassageQuote(Organization owner)
    {
        if (_world.CoastOn(_world.CurrentDate) is not { } current) return;
        var next = _world.CoastAgreements.Last();
        PrintTableInvitation(owner);
        string Terms(CoastAgreement p) => Passage(p.Entry) + BiographyText(" · Club agreement · "," · Договор клубов · ") + ClubAccord(p);
        SeasonLink(_exchangeLead,BiographyText("Two Coasts · ","Два берега · ") + Terms(current),
            "exchange-coasts",ShowCoastChronicle);
        if (next.Effective > _world.CurrentDate)
            OverviewLabel(_exchangeLead,MatchDate(next.Effective) + "   /   " + Terms(next),18,Burgundy).Name = "coast-notice";
        if (current.Entry == VisitorRule.Permit && current.ClubAccord)
            OverviewLabel(_exchangeLead,BiographyText("Visitor fee included · 18 for a visit, 12 for hosting. Travel is separate.",
                "Сбор включён · 18 за выезд, 12 за приём. Транспорт оплачивается отдельно."),17,Ink);
        foreach (var project in _simulator.InternationalProgramsOf(owner.Id).Where(p => p.Outcome == null &&
            p.OrganizerId == owner.Id && p.Kind == InternationalProgramKind.VisitAbroad))
        {
            var game = _world.Fixtures.Single(f => f.Id == project.FixtureId);
            if (_world.CoastTravelBlock(owner.ClubId,game,_world.CurrentDate) is not { } block ||
                _simulator.CancelledMatchdayPlanFor(owner.Id,game.Id) != null) continue;
            if (_simulator.MatchdayPlanFor(owner.Id,game.Id) is { } plan)
            {
                var quote = _simulator.PreviewAwayTravelCancellation(owner.Id,game.Id);
                var amount = Money(plan.Cost);
                var refund = Money(quote.Refund);
                OverviewLabel(_exchangeLead,BiographyText($"Your paid crossing ({amount}) remains valid. A voluntary withdrawal today returns {refund}.",
                    $"Оплаченная поездка ({amount}) остаётся в силе. При добровольной отмене сегодня вернут {refund}."),18,Ink)
                    .Name = "coast-honoured";
            }
            else OverviewLabel(_exchangeLead,PassageText(block) +
                BiographyText(" The fixture stands. The exchange fee covers no travel.",
                    " Матч состоится. Оплата обмена не включает проезд."),18,Burgundy).Name = "coast-unconfirmed";
            SeasonLink(_exchangeLead,FixtureLabel(game),"coast-visit-plan",() => OpenMatchday(game.Id));
        }
    }
}
