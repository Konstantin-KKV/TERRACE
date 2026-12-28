using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private string PassageText(string reason) => reason switch
    {
        InterruptedSeason.Unavailable => BiographyText(reason,"Harbour Field закрыт. Поездки в Нортпорт и приём гостей оттуда пока невозможны."),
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
        if(report.Previous is {} prior && _world.CoastAgreements.SingleOrDefault(r=>r.Record==prior) is {} previous)
        {
            var start=MatchDate(previous.Issued);
            var visits=report.CompletedExchanges;
            var count=OverviewLabel(desk,BiographyText(
                $"Both countries since {start} · {visits} club exchanges with attendance. Visits support renewal. Entry terms are decided separately.",
                $"Обе страны с {start} · состоялось клубных обменов с участниками — {visits}. Встречи влияют на продление договора. Въезд решают отдельно."),17,Ink);
            count.Name="coast-count";
            count.SetMeta("visits",visits);
            var latest=_simulator.InternationalProgramsOf(owner).Where(p=>p.OrganizerId==owner &&
                p.Kind!=InternationalProgramKind.NationalMatch && p.Outcome is {} outcome &&
                outcome.On>=previous.Issued && outcome.On<report.Issued).MaxBy(p=>p.Outcome.On);
            if(latest?.Outcome is {} trip)
            {
                var note=trip.Participants.Count==0 ? BiographyText("No delegation","Никто не поехал")
                    : BiographyText("Attended · ","Участвовали · ")+trip.Participants.Count;
                SeasonLink(desk,BiographyText("Latest group report · ","Последний отчёт группы · ")+MatchDate(trip.On)+"   /   "+note,
                    "coast-group-report",()=>OpenArchiveRecord(trip.HistoryId));
            }
        }
        var attended = _simulator.InternationalProgramsOf(owner).Where(p => p.OrganizerId == owner &&
            p.Kind != InternationalProgramKind.NationalMatch && p.Outcome is { Participants.Count: >0 } trip &&
            trip.On < report.Issued).ToArray();
        OverviewLabel(desk,BiographyText($"Before publication · our group attended {attended.Length} exchanges. Friendships depend on shared experience.",
            $"К дате выпуска группа участвовала в обменах · {attended.Length}. Дружба зависит от совместного опыта."),17,Ink);
        ShowCoastLetters(desk,owner,report);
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

    private void ShowCoastLetters(VBoxContainer desk,OrganizationId owner,CoastAgreement report)
    {
        if(!_simulator.IsPlayerControlled(owner)) return;
        var partners=_simulator.EditionPartners(owner).Where(p=>_world.IsHarbourPartner(p)).ToArray();
        if(partners.Length==0) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        var peer=partners[0];
        var previous=_world.EditionsOf(owner,peer).Where(i=>i.On<report.Issued &&
            i.Result==ReadingResult.Exchanged).ToArray();
        var contacts=previous.Select(i=>i.Home.Group==owner ? (i.Home.Editor,i.Guest.Editor)
            : (i.Guest.Editor,i.Home.Editor)).Distinct().Count();
        var lines=OverviewLabel(desk,T(
            $"By publication · editor pairs {contacts}   /   successful readings {previous.Length}",
            $"К дате выпуска · пар редакторов {contacts}   /   удачных чтений {previous.Length}"),17,Ink);
        lines.Name="coast-correspondents";
        lines.SetMeta("pairs",contacts);
        lines.SetMeta("letters",previous.Length);
        if(previous.LastOrDefault() is {Receipt:{} receipt} issue)
            SeasonLink(desk,T("Last letter · ","Последнее письмо · ")+MatchDate(issue.On),
                "coast-last-letter",()=>OpenArchiveRecord(receipt));
        if(report.Record!=_world.CoastAgreements.Last().Record) return;
        var live=PressLink.From(_world.EditionsOf(owner,peer),_world.CurrentDate);
        var closed=_world.SeriesClosedBy(owner,peer)!=null;
        var bond=closed ? T("Series ended","Переписка завершена") :
            live.Friends ? T("Friends by post","Друзья по переписке") : T("Correspondence","Переписка");
        var name=_world.Organizations.TryGetValue(peer,out var group) ? group.Name : InternationalExchangeCatalogue.NorthportAssemblyName;
        var action=SeasonLink(desk,bond+T(" today · "," сейчас · ")+name,"coast-letters",()=>
        {
            _letterDesk=peer;
            _readingOpen=true;
            RefreshInternationalSection();
            OpenWorldPage(1);
            Callable.From(()=>
            {
                if(_readingOpen && _letterDesk==peer &&
                    _exchangeLead.FindChild("readings-open",true,false) is Button target && target.IsVisibleInTree())
                    FocusIntakeTarget(target);
            }).CallDeferred();
        });
        action.SetMeta("friends",live.Friends && !closed);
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

    private void ReopenedTable(PrintResidency invitation)
    {
        if(!invitation.Delayed(_world)) return;
        var trip=_world.InternationalPrograms.Single(p=>p.Id==invitation.Exchange);
        var paper=_world.CoastAgreements.Single(c=>c.Record==invitation.Accord);
        var visit=MatchDate(trip.Outcome.On);
        var from=MatchDate(paper.Effective);
        var end=MatchDate(PrintResidency.ReopenedUntil(_world,trip,paper).Value);
        var words=_world.PrintStay==null
            ? BiographyText($"The {visit} trip now counts. No visitor fee from {from}. Accept by {end}.",
                $"Засчитали поездку {visit}. С {from} въезд без сбора. Принять приглашение можно по {end}.")
            : BiographyText($"The visit on {visit} qualified when fees ended on {from}.",
                $"Поездка {visit} дала право на приглашение после отмены сбора {from}.");
        OverviewLabel(_exchangeLead,words,18,Burgundy).Name="guest-reopened";
        var links=new HFlowContainer();
        _exchangeLead.AddChild(links);
        RoomLink(links,BiographyText("Attendance","Итоги выезда"),()=>OpenArchiveRecord(invitation.Crossing)).Name="guest-trip";
        RoomLink(links,BiographyText("New terms","Новые условия"),()=>OpenArchiveRecord(invitation.Accord)).Name="guest-accord";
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
            ReopenedTable(offer);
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
        ReopenedTable(agreed);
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
        var exhibit=_world.GuestShows.LastOrDefault(s=>s.Offer.Host==owner.Id);
        if (exhibit!=null)
        {
            var record=exhibit.Outcome?.Record ?? exhibit.Permission;
            var kindOfPrint=exhibit.Outcome switch
            {
                null=>GuestShow.Permit, {Shown:true}=>GuestShow.Published, _=>GuestShow.Missed
            };
            RoomLink(links,GuestPrintTitle(kindOfPrint),()=>OpenArchiveRecord(record)).Name="guest-catalog";
        }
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
            if (!pay.Disabled) PrintExhibitChoice(owner);
        }
        else if (_world.CommunityEvents.FirstOrDefault(e=>e.OrganizationId==owner.Id && e.Kind==CommunityEventKind.Culture && e.Outcome==null) is { } pending)
            OverviewLabel(_exchangeLead,BiographyText("Next story evening","Ближайший вечер историй")+"   /   "+MatchDate(pending.EventDate),17,Burgundy).Name="guest-pending";
    }

    private string GuestPrintTitle(string kind) => kind switch
    {
        GuestShow.Permit=>BiographyText("One print for the evening","Разрешение на показ"),
        GuestShow.Published=>BiographyText("Exhibition catalogue","Каталог выставки"),
        _=>BiographyText("Print not shown","Показ не состоялся")
    };

    private string GuestPrintNote(GuestShow exhibit, string kind)
    {
        var offer=exhibit.Offer;
        var title=_simulator.GetStandDesign(offer.Design).Name+"  ·  r1";
        var author=CharacterName(offer.Designer);
        if (exhibit.Contributor(_world) is { } joint) author+=" & "+CharacterName(joint);
        var guest=CharacterName(PrintResidency.Guest);
        var credit=MatchDate(offer.Date)+"   /   "+title+"\n"+BiographyText("Drawing · ","Рисунок · ")+author;
        if (kind==GuestShow.Permit)
            return credit+"\n"+BiographyText($"Permission for one local print. The evening cost {Money(offer.Cost)}. No rights to other editions.",
                $"Разрешён один местный показ. Вечер обошёлся в {Money(offer.Cost)}. Другие версии в разрешение не входят.");
        if (kind==GuestShow.Missed)
            return credit+"\n"+BiographyText("No joint print was shown. No exhibition credit.","Совместного показа не было. Работа в каталог не вошла.");
        var crossed=MatchDate(_world.InternationalPrograms.First(p=>p.Id==_world.PrintStay.Exchange).Outcome.On);
        return credit+"\n"+BiographyText($"Caption · {guest}\nFrom Northport to Moscow · the exchange of {crossed}",
            $"Подпись к работе · {guest}\nИз Нортпорта в Москву · обмен {crossed}");
    }

    private void DrawExhibitionPrint(GridContainer grid, GuestPrintOffer print)
    {
        var drawing=_simulator.GetStandDesign(print.Design);
        var first=drawing.Revisions[0];
        var art=ReadRevisionProof(drawing,first);
        DrawCultureGrid(grid,art.Terms.Pattern,(r,c)=>art.Letters[r,c],Math.Min(18,Math.Min(320/first.Columns,152/first.Rows)));
        grid.SetMeta("edition",first.HistoryId.Value.ToString("N"));
        grid.AccessibilityName=drawing.Name+" r1";
    }

    private GridContainer _archivePrint;
    private void PrintExhibitChoice(Organization owner)
    {
        var choices=_simulator.GuestPrintOffers(owner.Id);
        if (choices.Count==0)
        {
            OverviewLabel(_exchangeLead,BiographyText(
                "For a joint show, save a new original signed by a member. One evening per design, first edition only.",
                "Для показа сохраните новый оригинал за подписью участника. Каждый рисунок выставляют один раз в первой версии."),17,MutedInk);
            return;
        }
        var guest=CharacterName(PrintResidency.Guest);
        OverviewLabel(_exchangeLead,BiographyText(
            $"Or add a print at the same price. Only a show with {guest} earns a joint catalogue entry.",
            $"Можно добавить выставку за ту же цену. Работа попадёт в каталог, только если в показе участвует {guest}."),17,Ink);
        string Edition(GuestPrintOffer offer)
        {
            var by=CharacterName(offer.Designer);
            if (_simulator.CommissionCredit(offer.Design,1)?.Contributor is { } joint) by+=" & "+CharacterName(joint);
            return _simulator.GetStandDesign(offer.Design).Name+"  r1   /   "+by;
        }
        var prints=StudyOptions(_exchangeLead,"guest-print",BiographyText("Original drawing","Оригинал рисунка"),
            choices.Select(Edition).ToArray());
        var proof=new GridContainer { Name="guest-print-proof", SizeFlagsHorizontal=Control.SizeFlags.ShrinkCenter };
        _exchangeLead.AddChild(proof);
        var share=new CheckButton { Name="guest-share", Text=BiographyText("Allow one local show of r1","Разрешить один показ r1") };
        _exchangeLead.AddChild(share);
        var reserve=RoomLink(_exchangeLead,BiographyText("Book evening with print","Оплатить вечер с показом")+"   /   "+
            MatchDate(choices[0].Date)+"   /   "+Money(choices[0].Cost),()=>RunCultureAction(()=>
            {
                _simulator.BookGuestPrint(choices[prints.Selected],share.ButtonPressed);
                return GuestPrintTitle(GuestShow.Permit);
            }));
        reserve.Name="guest-exhibit";
        void Preview()
        {
            share.SetPressedNoSignal(false);
            reserve.Disabled=true;
            DrawExhibitionPrint(proof,choices[prints.Selected]);
        }
        share.Toggled+=allowed=>reserve.Disabled=!allowed;
        prints.ItemSelected+=_=>Preview();
        Preview();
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

    private string InterruptionLine(string kind,InterruptedSeason notice)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        if (kind==InterruptedSeason.Halt)
        {
            var dates=MatchDate(notice.On.AddDays(9))+" / "+MatchDate(notice.On.AddDays(23));
            return T($"Conflict in fictional Norhaven has closed Harbour Field. Both dates are on hold · {dates}. The assembly moved to Millhaven. Room and relocation · {InterruptedSeason.Relocation}.",
                $"Из-за конфликта в вымышленном Норхейвене закрыли Harbour Field. Игры отложены · {dates}. Объединение переехало в Миллхейвен. Переезд и помещение · {InterruptedSeason.Relocation}.");
        }
        if (kind==InterruptedSeason.Backing)
            return T($"The group paid {InterruptedSeason.Rent} directly to Mill Yard. Two places reserved for the Northport assembly.",
                $"Группа перечислила {InterruptedSeason.Rent} за аренду Mill Yard. У объединения из Нортпорта два места.");
        var games=notice.Programme();
        return T("Northport Athletic v Ferrybank Town · group places at Mill Yard · ",
            "Northport Athletic — Ferrybank Town · мест для группы на Mill Yard · ")+notice.Places()+
            "\n"+MatchDate(games[0].Date)+"   /   Mill Yard     ·     "+MatchDate(games[1].Date)+"   /   Ferrybank Park"+
            T("\nHarbour Field remains closed.","\nHarbour Field по-прежнему закрыт.");
    }

    private string SaturdayLine(CupSlot offer,bool ticket)
    {
        if (ticket)
            return BiographyText($"Group rail tickets moved to {MatchDate(offer.To)} at the original fare.",
                $"Билеты на поезд перенесены на {MatchDate(offer.To)} без доплаты.");
        return BiographyText($"Harbour Cup · Ferrybank Park. The return leg moves from {MatchDate(offer.From)} to Saturday, {MatchDate(offer.To)}.",
            $"Кубок гавани · Ferrybank Park. Ответный матч перенесён с {MatchDate(offer.From)} на субботу, {MatchDate(offer.To)}.");
    }

    private void CupRailDesk(Organization owner,InterruptedSeason notice)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        if (notice.Saturday is { } filed)
        {
            var story=RoomLink(_exchangeLead,T("Date change","Перенос матча")+" · "+MatchDate(filed.Filed),
                ()=>OpenArchiveRecord(filed.Announcement().Id));
            story.Name="cup-switch";
            if (owner.Id==HarbourLease.Assembly && _world.Career?.IsPersonalMode!=true)
                RoomLink(_exchangeLead,T("Rail endorsement","Переоформление билетов"),
                    ()=>OpenArchiveRecord(filed.Endorsement().Id)).Name="cup-endorsement";
            return;
        }
        if (owner.Id!=HarbourLease.Assembly || !_simulator.IsPlayerControlled(owner.Id)) return;
        if (_simulator.SaturdayOffer() is not {} offer)
        {
            if (notice.Share==null && _world.CurrentDate<=notice.Printed()[1].Date.AddDays(-5) &&
                !_world.MatchdayPlans.Any(p=>p.FixtureId==InterruptedSeason.Second))
            {
                var text=T("Only a paid rail booking can move with the return leg. Check Saturday availability after the first match.",
                    "На субботу переносят только оплаченную поездку на поезде. Свободную дату проверят после первого матча.");
                OverviewLabel(_exchangeLead,text,17,Ink);
                RoomLink(_exchangeLead,T("Return leg · compare fares","Ответный матч · сравнить тарифы"),
                    ()=>OpenMatchday(InterruptedSeason.Second)).Name="cup-fares";
            }
            return;
        }
        var until=MatchDate(offer.From.AddDays(-5));
        var last=MatchDate(offer.To.AddDays(-MatchdayPlanCancellation.RefundNoticeDays));
        OverviewLabel(_exchangeLead,T(
            $"After the late restart both clubs can play on Saturday. Keep {MatchDate(offer.From)} or move the match and the paid train together. Answer by {until}. Half the fare remains refundable through {last} if you move.",
            $"После позднего старта оба клуба готовы сыграть в субботу. Можно оставить {MatchDate(offer.From)} или перенести игру вместе с поездом. Решите до {until} включительно. После переноса половину цены вернут по {last} включительно."),
            17,Ink).Name="cup-weekend-offer";
        RoomLink(_exchangeLead,T("Move match and train · ","Перенести матч и поезд · ")+MatchDate(offer.To),
            ()=>RunCultureAction(()=>
            {
                if (_simulator.SaturdayOffer()!=offer) return T("Check the date again.","Перепроверьте дату.");
                _simulator.TakeSaturday(offer);
                return SaturdayLine(offer,true);
            })).Name="cup-weekend";
    }

    private void CupPressDesk(Organization owner)
    {
        if (owner.Id != HarbourLease.Assembly || !_simulator.IsPlayerControlled(owner.Id) ||
            _world.Career?.IsPersonalMode == true) return;
        string T(string en, string ru) => BiographyText(en, ru);
        var issue = _world.FanzineIssues.FirstOrDefault(i =>
            i.Handout == InterruptedSeason.Second && i.OrganizationId == owner.Id);
        if (issue != null)
        {
            var game = _world.CirculationOf(issue).Fixture;
            var handout = OverviewLabel(_exchangeLead, issue.Title + "   /   " + ReadershipText(issue), 17, Ink);
            handout.Name = "cup-handout";
            handout.SetMeta("game", game.Id.Value.ToString("N"));
            handout.SetMeta("hour", StandConditions.For(_world,game).KickoffHour);
            handout.SetMeta("day", game.Date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
            var links = new HFlowContainer();
            _exchangeLead.AddChild(links);
            RoomLink(links, T("Printed issue","Печатный выпуск"), () => OpenPrintedFanzine(issue.Id)).Name = "cup-imprint";
            RoomLink(links, T("Return leg","Ответный матч"), () => OpenMatchday(game.Id)).Name = "cup-handout-match";
            return;
        }
        if (_simulator.CupPrintOffer() is not { } proof) return;
        var date = MatchDate(proof.Return.Date) + $" · {proof.Hour:00}:00";
        var first = proof.First.Result.Value;
        var note = T(
            $"Mill Yard {first.HomeGoals}–{first.AwayGoals} · Print the first-leg report for the return at {date}. If the game moves, the handout moves with it. The printed date stays. Next issue in seven days.",
            $"Mill Yard {first.HomeGoals}–{first.AwayGoals} · Отчёт о первой игре к ответному матчу {date}. При переносе раздадим тираж в новый день. На бумаге останется старая дата. Следующий выпуск через семь дней.");
        OverviewLabel(_exchangeLead, note, 17, Ink).Name = "cup-press-terms";
        var order = RoomLink(_exchangeLead,
            T($"Print {proof.Copies} copies · {Money(proof.Cost)}", $"Печатать {proof.Copies} экз. · {Money(proof.Cost)}"),
            () => RunCultureAction(() =>
            {
                if (_simulator.CupPrintOffer() != proof)
                    return T("Check the date and group fare again.", "Перепроверьте дату и заказ на поезд.");
                return _simulator.PrintCupReport(proof, _russian).Title;
            }));
        order.Name = "cup-print";
    }

    private void ShowCupNotice(Organization owner)
    {
        if (_world.Interruption is not { } notice) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        var released=notice.Reissued!=null;
        var title=BoldLabel(_exchangeLead,T("HARBOUR CUP    /    ","КУБОК ГАВАНИ    /    ")+
            (_world.Homecoming!=null ? "HARBOUR FIELD" :
                released ? T("MILLHAVEN","МИЛЛХЕЙВЕН") : T("SUSPENDED","ИГРЫ ОТЛОЖЕНЫ")),19,Burgundy);
        title.Name="cup-status";
        title.SetMeta("source",(notice.Reissued??notice.Notice).Value.ToString("N"));
        if (_world.Homecoming==null)
            OverviewLabel(_exchangeLead,InterruptionLine(released?InterruptedSeason.Return:InterruptedSeason.Halt,notice),
            17,Ink).Name="cup-notice";
        if (!released)
        {
            if (notice.Share!=null)
                OverviewLabel(_exchangeLead,InterruptionLine(InterruptedSeason.Backing,notice),17,Burgundy).Name="cup-paid";
            var fallback=MatchDate(notice.On.AddDays(63));
            var early=MatchDate(notice.Review().AddDays(7));
            var review=MatchDate(notice.Release());
            var detail=notice.Share!=null
                ? T($"Schedule due {review} · first game {early}.",$"Календарь выйдет {review} · первая игра {early}.")
                : T($"Town allocation · first game {fallback}, one group place. Schedule due {review}.",
                    $"По городской квоте первая игра {fallback}, одно место для группы. Календарь выйдет {review}.");
            OverviewLabel(_exchangeLead,detail,17,Ink).Name="cup-dates";
            if (_world.CurrentDate<notice.Review() && notice.Share==null && _simulator.IsPlayerControlled(owner.Id) &&
                _world.CountryOf(owner.ClubId)?.Id==PilotWorldGeography.DomesticCountry)
            {
                var until=MatchDate(notice.Review().AddDays(-1));
                var rent=InterruptedSeason.Rent;
                OverviewLabel(_exchangeLead,T($"Pay by {until} for two places on {early}. Group funds {owner.Cash} → {owner.Cash-rent}.",
                    $"При оплате по {until} включительно · два места на {early}. Касса {owner.Cash} → {owner.Cash-rent}."),17,Ink);
                var fund=RoomLink(_exchangeLead,T($"Reserve Mill Yard · {rent}",$"Оплатить аренду Mill Yard · {rent}"),()=>
                    RunCultureAction(()=>InterruptionLine(InterruptedSeason.Backing,_simulator.ShareYard(owner.Id,notice))));
                fund.Name="cup-share";
                fund.Disabled=!_simulator.CanShareYard(owner.Id,notice);
            }
        }
        if (released)
        {
            CupRailDesk(owner,notice);
            CupPressDesk(owner);
            ShowHomecoming(notice);
            var prior=_world.Homecoming==null;
            foreach (var game in _world.Fixtures.Where(f=>prior
                ? f.Id==InterruptedSeason.First || f.Id==InterruptedSeason.Second
                : f.Id==HarbourReturn.Home || f.Id==HarbourReturn.Away).OrderBy(f=>f.Date))
            {
                if (game.Result is not { } score) continue;
                var sourceGame=_world.History.First(e=>e.Type=="FixtureResult" && e.RelatedEntityIds.Contains(game.Id.Value));
                var label=$"{_world.Clubs[game.HomeClubId].Name}   {score.HomeGoals}–{score.AwayGoals}   {_world.Clubs[game.AwayClubId].Name}";
                var line=RoomLink(_exchangeLead,label,()=>OpenArchiveRecord(sourceGame.Id));
                line.Name=prior ? game.Id==InterruptedSeason.First ? "cup-first" : "cup-second"
                    : game.Id==HarbourReturn.Home ? "cup-home" : "cup-away";
                line.SetMeta("source",sourceGame.Id.Value.ToString("N"));
            }
        }
        var links=new HFlowContainer();
        _exchangeLead.AddChild(links);
        RoomLink(links,T("Original notice","Решение о переносе"),()=>OpenArchiveRecord(notice.Notice)).Name="cup-record";
        if (notice.Share is { } grant)
            RoomLink(links,T("Rent receipt","Квитанция"),()=>OpenArchiveRecord(grant.Record)).Name="cup-grant";
        if (notice.Reissued is { } source)
            RoomLink(links,T("New dates","Новые даты"),()=>OpenArchiveRecord(source)).Name="cup-programme";
        Rule(_exchangeLead,RuleInk,2);
    }

    private string ReturnLine(HarbourReturn signed)
    {
        var who=signed.ByCouncil ? BiographyText("Council decision","Решение совета") : BiographyText("Assembly decision","Решение объединения");
        return who+"   /   "+MatchDate(signed.Filed)+BiographyText(
            $"   ·   {HarbourReturn.Cost} paid for the ground. The assembly returns to Northport.",
            $"   ·   За поле внесли {HarbourReturn.Cost}. Объединение возвращается в Нортпорт.")+
            "\n"+MatchDate(signed.FirstMatch())+"   /   Harbour Field     ·     "+MatchDate(signed.Filed.AddDays(28))+"   /   Ferrybank Park";
    }

    private void ShowHomecoming(InterruptedSeason notice)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        if (_world.Homecoming is { } signed)
        {
            OverviewLabel(_exchangeLead,ReturnLine(signed),17,Ink).Name="cup-restored";
            var files=new HFlowContainer();
            _exchangeLead.AddChild(files);
            var letter=RoomLink(files,T("Ground agreement","Договор на поле"),()=>OpenArchiveRecord(signed.Record));
            letter.Name="cup-source";
            letter.SetMeta("source",signed.Record.Value.ToString("N"));
            RoomLink(files,T("Civic review","Решение властей"),()=>OpenArchiveRecord(signed.Mandate)).Name="cup-mandate";
            return;
        }
        var state=_simulator.HarbourBarrier();
        var mandate=_world.CivicOn(HarbourLease.Norhaven,_world.CurrentDate);
        var cash=_world.Organizations[HarbourLease.Assembly].Cash;
        var price=HarbourReturn.Cost;
        var first=MatchDate(HarbourReturn.Earliest(notice));
        var earliest=state==ReturnBarrier.Waiting;
        var status=state switch
        {
            ReturnBarrier.Waiting=>T($"Home review from {first}. The assembly must attend a rescheduled match.",
                $"Возврат на своё поле рассмотрят с {first}. Объединению нужно посетить перенесённый матч."),
            ReturnBarrier.NoTurnout=>T("No group attended for Northport. The ground remains closed.",
                "Группа из Нортпорта не посетила игры кубка. Стадион остаётся закрытым."),
            ReturnBarrier.UnderReview=>T($"Ground approval deferred. Stability {mandate.Stability}/{HarbourReturn.StabilityFloor}. A permanent cabinet must approve the return.",
                $"Решение отложено. Стабильность {mandate.Stability}/{HarbourReturn.StabilityFloor}. Нужен постоянный кабинет."),
            ReturnBarrier.Renting=>T("Settle the Millhaven tenancy first.","Сначала нужно завершить аренду в Миллхейвене."),
            ReturnBarrier.Funds=>T($"Ground cost {price}. The assembly has {cash}.",$"За поле нужно {price}. В кассе объединения {cash}."),
            ReturnBarrier.Council=>T($"The local council reviews on 15 October. Two supporters must have attended together. Cost {price} plus a month's dues in reserve.",
                $"Совет решает 15 октября. Нужен совместный визит двоих. Цена {price} и запас на месяц взносов."),
            _=>T($"Northport can move back. Group funds {cash} → {cash-price}. First match in two weeks.",
                $"Можно вернуться в Нортпорт. Касса {cash} → {cash-price}. Первый матч через две недели.")
        };
        OverviewLabel(_exchangeLead,status,17,earliest ? Ink : Burgundy).Name="cup-review";
        if (_simulator.HarbourOffer() is { } offer)
            RoomLink(_exchangeLead,T($"Reopen Harbour Field · {price}",$"Открыть Harbour Field · {price}"),()=>
                RunCultureAction(()=>ReturnLine(_simulator.ReopenHarbour(offer)))).Name="cup-sign";
    }

    private string MillhavenLine(MillhavenLetter reply)
    {
        var item=_world.CommunityEvents.Single(e=>e.Id==reply.Evening);
        return MatchDate(item.EventDate)+"    /    "+(reply.Reader==MillhavenLetter.Librarian
            ? BiographyText("Elin Lund asked Erik Vale for a programme for the reading room.",
                "Элин Лунд попросила у Эрика Вейла программку для читальни.")
            : BiographyText("Noa Vik brought Erik an old song from the stand.",
                "Ноа Вик поделился с Эриком старой песней с трибуны."));
    }

    private void ShowMillhaven()
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var parent=HarbourLease.Assembly;
        var branch=_world.RegionalBranches.FirstOrDefault(b=>b.SiteId==MillhavenLetter.Site);
        var forecast=_simulator.MillhavenEvening();
        var offer=_simulator.MillhavenOffer();
        var replies=_world.MillhavenLetters;
        var pending=_world.CommunityEvents.FirstOrDefault(e=>e.OrganizationId==parent && e.Outcome==null &&
            e.Kind==CommunityEventKind.Culture && e.Locality==InterruptedSeason.Town.Name);
        if (replies.Count==0 && offer==null && pending==null && forecast==null) return;
        BoldLabel(_exchangeLead,T("MILLHAVEN READING ROOM","ЧИТАЛЬНЯ МИЛЛХЕЙВЕНА"),18,Burgundy).Name="mill-desk";
        foreach (var reply in replies)
        {
            var line=RoomLink(_exchangeLead,MillhavenLine(reply),()=>OpenArchiveRecord(reply.Record));
            line.Name=reply.Reader==MillhavenLetter.Librarian ? "mill-library" : "mill-song";
            line.SetMeta("source",reply.Record.Value.ToString("N"));
        }
        if (branch!=null)
        {
            var group=_world.Organizations[branch.BranchOrganizationId];
            var rate=branch.IsAffiliated ? BranchPolicy.RemittancePercent(branch.Autonomy) : 0;
            var text=branch.IsAffiliated ? T($"Monthly share · {rate}% of dues",$"Ежемесячный перевод · {rate}% взносов")
                : T("Independent","Самостоятельное объединение");
            RoomLink(_exchangeLead,group.Name+"   /   "+text,()=>OpenArchiveRecord(branch.FoundingHistoryId)).Name="mill-charter";
        }
        else if (offer!=null)
        {
            var night=_world.CommunityEvents.Single(e=>e.Id==offer.Evening);
            var until=MatchDate(night.EventDate.AddDays(21));
            var reader=MillhavenLetter.Resident(offer.Reader).Name;
            RoomLink(_exchangeLead,T($"Share Erik’s programme with {reader} by {until}",$"Передать программку Эрика · {reader} · до {until}"),
                ()=>RunCultureAction(()=>MillhavenLine(_simulator.CirculateInMillhaven(offer)))).Name="mill-share";
        }
        else if (pending!=null)
            OverviewLabel(_exchangeLead,T("Next story evening · ","Ближайший вечер историй · ")+MatchDate(pending.EventDate),17,Ink).Name="mill-booked";
        else if (forecast!=null)
        {
            OverviewLabel(_exchangeLead,T(
                "Invite local readers through two different programmes. Erik needs to attend. Replies stay open for three weeks.",
                "Познакомьте Эрика с читателями через две разные программки. Он должен участвовать в обоих вечерах. На ответ есть три недели."),17,Ink);
            var when=MatchDate(forecast.Date);
            var pay=RoomLink(_exchangeLead,T($"Hold a story evening · {when} · {forecast.Cost}",$"Провести вечер историй · {when} · {forecast.Cost}"),
                ()=>RunCultureAction(()=>
                {
                    _simulator.ScheduleCommunityEvent(parent,CommunityEventKind.Culture,CommunityEventScale.Local,forecast.Date,null);
                    return T("Evening booked · ","Вечер назначен · ")+when;
                }));
            pay.Name="mill-hold";
            pay.Disabled=forecast.Funding.First(f=>f.FundId==null).UnavailableReason!=null;
        }
        else if (_simulator.CanProposeMillhaven())
        {
            OverviewLabel(_exchangeLead,T(
                "Erik would leave the parent roster to lead the readers. The three founders and the assembly must agree. Choose the monthly share of dues.",
                "Эрик выйдет из основного состава и возглавит читальню. Нужны три учредителя и согласие объединения. Выберите долю ежемесячных взносов."),17,Ink);
            var row=new HFlowContainer();
            _exchangeLead.AddChild(row);
            foreach (var autonomy in new[]{BranchAutonomy.Supervised,BranchAutonomy.SelfGoverning})
            {
                var close=autonomy==BranchAutonomy.Supervised;
                var caption=close ? T("Supervised","Под контролем") : T("Self-governing","Самоуправление");
                var choice=RoomLink(row,caption+" · "+BranchPolicy.RemittancePercent(autonomy)+"%",()=>RunCultureAction(()=>
                    _simulator.FoundBranch(parent,MillhavenLetter.Site,PrintResidency.Guest,autonomy)
                        ? T("The readers formed a branch.","Читатели открыли отделение.")
                        : T("The proposal did not carry.","Согласия не достигли.")));
                choice.Name=close ? "mill-supervised" : "mill-autonomy";
            }
        }
        else if (replies.Count==2 && _world.Homecoming==null)
            OverviewLabel(_exchangeLead,T("The readers can form a branch when the assembly goes home.",
                "После возвращения объединения в Нортпорт читатели смогут предложить отделение."),17,Ink);
        Rule(_exchangeLead,RuleInk,1);
    }

    private string MillhavenStory(MillhavenColumn column,bool privateNote)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        if (privateNote) return MillhavenDesk.Correspondent(column).Name+
            T(" applied to the reading room. The group paid 12 for printing."," · заявка в читальню. Группа заплатила за печать 12.");
        return column==MillhavenColumn.Illustrations
            ? T("Ferrybank Park in drawings","Ferrybank Park в рисунках")
            : T("Ferrybank Park through the eyes of the volunteers","Ferrybank Park глазами волонтёров");
    }

    private void ShowReadingDesk(Organization group)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        if (_world.ArchiveRequest?.Branch!=group.Id) return;
        if (_world.ReadingDesk is {} filed)
        {
            var night=_world.CommunityEvents.Single(e=>e.Id==filed.Evening);
            RoomLink(_exchangeLead,MillhavenStory(filed.Column,false),()=>OpenArchiveRecord(filed.Paper(night).Id)).Name="mill-copy";
            var applicant=MillhavenDesk.Correspondent(filed.Column);
            RoomLink(_exchangeLead,MillhavenStory(filed.Column,true),()=>OpenArchiveRecord(filed.Application().Id)).Name="mill-letter";
            if (!_simulator.IsPlayerControlled(group.Id)) return;
            if (_simulator.OpenCandidacy(group.Id,applicant.Id)!=null)
            {
                bool waiver=_simulator.AdmissionUnavailableReason(group.Id,applicant.Id)!=null;
                if (waiver)
                {
                    OverviewLabel(_exchangeLead,T("The council can seek a recommendation. A leader can make an exception.",
                        "Можно попросить поручительство в совете. Руководитель вправе сделать исключение."),17,Ink);
                    if (_simulator.WaiverUnavailableReason(group.Id,applicant.Id)!=null) return;
                }
                var verb=T("Admit ","Принять в отделение · ")+applicant.Name;
                if (waiver) verb+=T(" · leadership confidence −"," · доверие руководителю −")+GovernancePolicy.WaiverConfidenceCost;
                RoomLink(_exchangeLead,verb,()=>RunCultureAction(()=>
                {
                    if (waiver) _simulator.WaiveAdmissionRule(group.Id,applicant.Id);
                    _simulator.AdmitCandidate(group.Id,applicant.Id);
                    return applicant.Name+T(" joined the branch."," теперь в отделении.");
                })).Name="mill-admit";
            }
            if (filed.Filed.DayNumber<=DateOnly.MaxValue.DayNumber-10)
            {
                var day=filed.Filed.AddDays(10);
                var held=_world.CommunityEvents.FirstOrDefault(e=>e.OrganizationId==group.Id && e.EventDate==day &&
                    e.ScheduledOn>=filed.Filed && e.Scale==CommunityEventScale.Open && e.Kind!=CommunityEventKind.Tournament);
                if (held?.Outcome is {} result)
                {
                    var count=result.Result==CommunityEventResult.Completed
                        ? held.Kind==CommunityEventKind.Culture ? T("Stories · ","Историй · ") : T("Parcels · ","Наборов · ")
                        : T("Short of volunteers · ","Не хватило людей · ");
                    RoomLink(_exchangeLead,MatchDate(day)+" · "+count+result.Impact,
                        ()=>OpenArchiveRecord(result.HistoryId)).Name="mill-next-result";
                }
                else if (held!=null)
                    OverviewLabel(_exchangeLead,T("Booked · ","Назначено · ")+MatchDate(day),17,Ink).Name="mill-next-paid";
                else if (day>_world.CurrentDate)
                {
                    foreach (var kind in new[]{CommunityEventKind.Culture,CommunityEventKind.Charity})
                    {
                        var quote=_simulator.PreviewCommunityEvent(group.Id,kind,CommunityEventScale.Open,day);
                        if (quote.Funding.First(f=>f.FundId==null).UnavailableReason!=null) continue;
                        var heading=kind==CommunityEventKind.Culture ? T("Open evening","Открытый вечер") : T("Food drive","Сбор продуктов");
                        var price=Money(quote.Cost);
                        var unit=kind==CommunityEventKind.Culture ? T("stories","историй") : T("parcels","наборов");
                        var line=T($"{heading} · {MatchDate(day)} · {quote.ExpectedParticipants} volunteers · about {quote.EstimatedImpact} {unit} · {price}",
                            $"{heading} · {MatchDate(day)} · участвуют {quote.ExpectedParticipants} · {unit} ≈ {quote.EstimatedImpact} · {price}");
                        var action=RoomLink(_exchangeLead,line,()=>RunCultureAction(()=>
                        {
                            _simulator.ScheduleCommunityEvent(group.Id,kind,CommunityEventScale.Open,day,null);
                            return T("Booked · ","Назначено · ")+MatchDate(day);
                        }));
                        action.Name=kind==CommunityEventKind.Culture ? "mill-stories" : "mill-parcels";
                        action.SetMeta("volunteers",quote.ExpectedParticipants);
                        action.SetMeta("impact",quote.EstimatedImpact);
                    }
                }
            }
            return;
        }
        if (_simulator.MillhavenCopy(group.Id,MillhavenColumn.Illustrations)==null &&
            _simulator.MillhavenCopy(group.Id,MillhavenColumn.Community)==null)
        {
            if (_simulator.EditorsNight(group.Id) is {} plan)
            {
                OverviewLabel(_exchangeLead,T("Liv and an original reader can edit a new issue after a story evening. Printing a response costs another 12.",
                    "После вечера Лив и один из первых читателей смогут подготовить выпуск. На печать понадобится ещё 12."),17,Ink);
                var night=RoomLink(_exchangeLead,T("Ferrybank stories · ","Истории о Ferrybank · ")+MatchDate(plan.Date)+" · "+Money(plan.Cost),
                    ()=>RunCultureAction(()=>
                    {
                        _simulator.ScheduleCommunityEvent(group.Id,CommunityEventKind.Culture,CommunityEventScale.Local,plan.Date,null);
                        return T("Evening booked · ","Вечер назначен · ")+MatchDate(plan.Date);
                    }));
                night.Name="mill-night";
                night.Disabled=plan.Funding.First(f=>f.FundId==null).UnavailableReason!=null;
            }
            else if (_world.CommunityEvents.FirstOrDefault(e=>e.OrganizationId==group.Id && e.Kind==CommunityEventKind.Culture && e.Outcome==null) is {} scheduled)
                OverviewLabel(_exchangeLead,T("Story evening · ","Вечер историй · ")+MatchDate(scheduled.EventDate),17,Ink).Name="mill-booked";
            return;
        }
        var cost=MillhavenDesk.Cost;
        OverviewLabel(_exchangeLead,T("One edition. The local contributor will apply to the reading room. Admission is a separate decision.",
            "Печатаем один выпуск. Местный автор подаст заявку в читальню. Решение о приёме примете отдельно."),17,Ink);
        foreach (var column in Enum.GetValues<MillhavenColumn>())
        {
            if (_simulator.MillhavenCopy(group.Id,column) is not {} offer) continue;
            bool art=column==MillhavenColumn.Illustrations;
            var person=MillhavenDesk.Correspondent(column);
            var wording=art ? T("Siv draws the ground and wants an independent stand.","Сив рисует стадион и выступает за независимость трибуны.")
                : T("Jan helps neighbours and favours cooperation with the club.","Ян помогает соседям и поддерживает сотрудничество с клубом.");
            var date=_world.CommunityEvents.Single(e=>e.Id==offer.Evening).EventDate;
            var due=DateOnly.FromDayNumber(Math.Min(DateOnly.MaxValue.DayNumber,date.DayNumber+21));
            OverviewLabel(_exchangeLead,wording+T(" By "," До ")+MatchDate(due),17,Ink);
            var send=RoomLink(_exchangeLead,person.Name+" · "+MillhavenStory(column,false)+" · "+Money(cost),
                ()=>RunCultureAction(()=>MillhavenStory(_simulator.PrintMillhaven(offer).Column,true)));
            send.Name=art ? "mill-art" : "mill-volunteers";
            send.Disabled=group.Cash<cost;
        }
    }

    private void ShowReadingArchive(Organization group)
    {
        if (!_world.RegionalBranches.Any(b=>b.BranchOrganizationId==group.Id && b.SiteId==MillhavenLetter.Site)) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        var date=MillhavenArchive.Anniversary(_world);
        var student=MillhavenArchive.Applicant;
        var issue=_world.MillhavenLetters[0];
        BoldLabel(_exchangeLead,T("MILLHAVEN    /    THE FIRST PROGRAMME","МИЛЛХЕЙВЕН    /    ПЕРВАЯ ПРОГРАММКА"),18,Burgundy).Name="loan-title";
        var refs=new HFlowContainer();
        _exchangeLead.AddChild(refs);
        RoomLink(refs,T("The move","Переезд"),()=>OpenArchiveRecord(_world.Interruption.Notice)).Name="loan-move";
        RoomLink(refs,T("Letter from Elin","Письмо Элин"),()=>OpenArchiveRecord(issue.Record)).Name="loan-letter";
        RoomLink(refs,T("Return home","Возвращение"),()=>OpenArchiveRecord(_world.Homecoming.Record)).Name="loan-return";
        if (_world.ArchiveRequest is not { } entry)
        {
            if (_world.CurrentDate<date)
                OverviewLabel(_exchangeLead,T("25th anniversary · ","25 лет со дня письма · ")+MatchDate(date),17,Ink);
            if (!_simulator.CanInviteReader(group.Id)) return;
            OverviewLabel(_exchangeLead,T(
                "Liv Halm was born after the move. She wants to study the programme with Erik Vale. The original stays in Northport. She needs a place in the branch first.",
                "Лив Хальм родилась после переезда. Она хочет изучить программку вместе с Эриком Вейлом. Оригинал останется в Нортпорте. Сначала Лив нужно вступить в отделение."),17,Ink);
            RoomLink(_exchangeLead,T("Nominate Liv Halm","Предложить кандидатуру Лив"),()=>RunCultureAction(()=>
            {
                _simulator.InviteMillhavenReader(group.Id);
                return T("Nomination filed.","Кандидатура выдвинута.");
            })).Name="loan-invite";
            return;
        }
        RoomLink(refs,T("Application","Заявка"),()=>OpenArchiveRecord(entry.Record)).Name="loan-request";
        var custody=_world.TriggeredEvents.FirstOrDefault(e=>e.OrganizationId==group.Id && e.DefinitionId==ArchiveCustody.Key);
        if (custody!=null)
        {
            if (custody.ResolvedOn!=null)
            {
                var outcome=_world.History.FirstOrDefault(h=>h.Type is ArchiveCustody.Taught or ArchiveCustody.Lost &&
                    h.RelatedEntityIds.FirstOrDefault()==custody.Id.Value);
                if (outcome!=null)
                {
                    var taught=outcome.Type==ArchiveCustody.Taught;
                    var title=!taught ? T("Lesson missed","Занятие сорвалось")
                        : custody.SelectedChoiceId==ArchiveCustody.Copy ? T("Cultural work","Культурная работа") : T("Mentorship","Наставничество");
                    var line=RoomLink(_exchangeLead,CharacterName(custody.EligibleCharacters[1])+"   /   "+title,()=>OpenArchiveRecord(outcome.Id));
                    line.Name="loan-outcome";
                    if (taught) ShowReadingDesk(group);
                    if (taught && _world.Career==null && _simulator.CareerChoices().Any(c=>c.Id==student))
                    {
                        RoomLink(_exchangeLead,T("View Liv’s career application","Открыть анкету Лив"),()=>
                        {
                            if (_world.Career!=null) return;
                            _startRoute=null;
                            _careerCandidateClub=HarbourLease.Northport;
                            _careerCandidate=student;
                            _careerOpening=CareerOpening.Regular;
                            ToggleCareerMode();
                        }).Name="loan-career";
                    }
                    line.SetMeta("source",outcome.Id.Value.ToString("N"));
                }
                else
                    OverviewLabel(_exchangeLead,ArchiveCustody.Skill(custody.SelectedChoiceId)==null
                        ? T("The programme stayed in the archive.","Программка осталась в архиве.")
                        : T("Lesson due · ","Занятие · ")+MatchDate(custody.ResolvedOn.Value.AddDays(ArchiveCustody.Delay)),17,Ink).Name="loan-wait";
                return;
            }
            OverviewLabel(_exchangeLead,CustodyBrief(custody),17,Ink).Name="loan-terms";
            var row=new HFlowContainer();
            _exchangeLead.AddChild(row);
            foreach (var id in new[]{ArchiveCustody.Copy,ArchiveCustody.Oral,ArchiveCustody.Leave})
            {
                var action=RoomLink(row,CustodyLabel(id),()=>RunCultureAction(()=>
                {
                    _simulator.ResolveEvent(custody.Id,id);
                    return CustodyLabel(id);
                }));
                action.Name="loan-"+id;
                action.Disabled=_simulator.ChoiceUnavailableReason(custody.Id,id)!=null;
            }
            return;
        }
        if (!_simulator.IsPlayerControlled(group.Id)) return;
        if (_simulator.OpenCandidacy(group.Id,student)!=null)
        {
            var needsException=_simulator.AdmissionUnavailableReason(group.Id,student)!=null;
            if (needsException)
                OverviewLabel(_exchangeLead,T("Seek a recommendation in Council, or have the leader take responsibility.",
                    "Попросите поручительство в совете или предложите руководителю взять ответственность на себя."),17,Ink);
            if (needsException && _simulator.WaiverUnavailableReason(group.Id,student)!=null) return;
            var text=needsException ? T($"Waive the rule and admit Liv · confidence −{GovernancePolicy.WaiverConfidenceCost}",
                $"Принять Лив в порядке исключения · доверие −{GovernancePolicy.WaiverConfidenceCost}") : T("Admit Liv","Принять Лив");
            RoomLink(_exchangeLead,text,()=>RunCultureAction(()=>
            {
                if (needsException) _simulator.WaiveAdmissionRule(group.Id,student);
                _simulator.AdmitCandidate(group.Id,student);
                return T("Liv joined the reading room.","Лив вступила в отделение.");
            })).Name="loan-admit";
            return;
        }
        if (_simulator.MillhavenLesson(group.Id) is { } forecast)
        {
            var when=MatchDate(forecast.Date);
            var night=RoomLink(_exchangeLead,T($"Story evening with Erik and Liv · {when} · {forecast.Cost}",
                $"Вечер историй с Эриком и Лив · {when} · {forecast.Cost}"),()=>RunCultureAction(()=>
            {
                _simulator.ScheduleCommunityEvent(group.Id,CommunityEventKind.Culture,CommunityEventScale.Local,forecast.Date,null);
                return T("Evening booked · ","Вечер назначен · ")+when;
            }));
            night.Disabled=forecast.Funding.First(f=>f.FundId==null).UnavailableReason!=null;
            night.Name="loan-evening";
        }
        else if (_world.CommunityEvents.FirstOrDefault(e=>e.OrganizationId==group.Id && e.Outcome==null &&
            e.Kind==CommunityEventKind.Culture) is { } pending)
            OverviewLabel(_exchangeLead,T("Evening booked · ","Вечер назначен · ")+MatchDate(pending.EventDate),17,Ink).Name="loan-booked";
        else OverviewLabel(_exchangeLead,T("The reading needs both active members and a link to the original assembly.",
            "Для встречи нужны оба действующих участника и связь с основным объединением."),17,Ink);
    }

    private OrganizationId? _letterDesk;
    private bool _readingOpen;

    private string EditionCaption(PressCredit credit) => credit==PressCredit.Shared
        ? BiographyText("Joint masthead","Общая шапка выпуска")
        : BiographyText("Separate titles","У каждого свой выпуск");

    private string ReadersResult(TwinEdition edition,bool finished)
    {
        if(!finished) return BiographyText("Readings booked","Чтения назначены");
        string Miss(OrganizationId id) => _world.Organizations[id].Name+
            BiographyText(" missed the reading"," · не передали свой текст");
        return edition.Result switch
        {
            ReadingResult.Exchanged=>BiographyText("Both texts read","Оба текста прочитаны"),
            ReadingResult.HomeMissed=>Miss(edition.Home.Group),
            ReadingResult.GuestMissed=>Miss(edition.Guest.Group),
            _=>BiographyText("Neither text arrived","Оба текста не дошли")
        };
    }

    private string TripOpinion(EditionDesk desk)
    {
        if(desk.Group!=GetSelectedOrganization().Id || desk.Reservation is not { } note ||
            _world.MatchdayPlans.FirstOrDefault(p=>p.Outcome?.HistoryId==note.Matchday)?.Outcome is not { } actual)
            return string.Empty;
        var date=MatchDate(actual.ResolvedOn);
        return note.Readers==1
            ? BiographyText($"One reader missed the trip on {date} and asked for separate titles.",
                $"Один участник пропустил выезд {date} и попросил отдельный выпуск.")
            : BiographyText($"Missed the trip on {date} and asked for separate titles · {note.Readers}",
                $"Пропустили выезд {date} и попросили отдельный выпуск · {note.Readers}");
    }

    private string EditorialResponse(EditionDesk desk)
    {
        if(desk.Concern is not { } note ||
            _world.Choreographies.FirstOrDefault(c=>c.Outcome?.HistoryId==note.Display)?.Outcome is not { } print)
            return string.Empty;
        var title=OrganizationName(desk.Group)+" · "+BiographyText("After the appeal on ","После обращения ")+MatchDate(print.ResolvedOn);
        var readers=note.Readers>0 ? BiographyText($" · readers requesting separate titles {note.Readers}",
            $" · за отдельные выпуски {note.Readers}") : "";
        var terms=note.Neutrality!=null ? BiographyText(" · separate titles under the neutrality rule",
            " · по правилу нейтралитета выпуски раздельные") : "";
        return "\n"+title+readers+terms;
    }

    private string ReturnCaption(EditorialAccord accord) => accord switch
    {
        EditorialAccord.Matching => BiographyText("Returning editors · both groups adopted the same rule on appeals.",
            "Знакомые редакторы · группы приняли одно правило об обращениях."),
        EditorialAccord.Different => BiographyText("Returning editors · different rules on appeals. Separate titles only.",
            "Знакомые редакторы · правила об обращениях различаются. Только отдельные выпуски."),
        _ => BiographyText("Returning editors · no common rule on appeals. Separate titles only.",
            "Знакомые редакторы · общего решения об обращениях нет. Только отдельные выпуски.")
    };

    private string EditionArchive(TwinEdition edition,bool finished)
    {
        string remark=TripOpinion(edition.Home)+TripOpinion(edition.Guest)+
            EditorialResponse(edition.Home)+EditorialResponse(edition.Guest);
        if(edition.Column is { } source)
        {
            var game=_world.Fixtures.Single(f=>f.Id==source.Fixture);
            remark+="\n"+MatchDate(game.Date)+" · "+SerrandiaScoreLine(game);
        }
        if(edition.Return is {} call)
            remark+="\n"+ReturnCaption(call.Accord);
        if(edition.Reply!=null)
            remark+=BiographyText("\nThe editors scheduled earlier readings after the missed trip.",
                "\nПосле сорванного выезда редакторы назначили чтения раньше обычного.");
        return BiographyText("Fictional correspondence","Вымышленная переписка")+"   /   "+MatchDate(edition.On)+
            "\n"+_world.Organizations[edition.Home.Group].Name+"  ·  "+CharacterName(edition.Home.Editor)+
            "\n"+_world.Organizations[edition.Guest.Group].Name+"  ·  "+CharacterName(edition.Guest.Editor)+
            "\n"+EditionCaption(edition.Credit)+"   /   "+ReadersResult(edition,finished)+
            (remark.Length==0 ? "" : "\n"+remark);
    }

    private void ShowCircuitBulletin(Organization owner)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        if(_world.CircuitOrigin?.Key==LeagueCalendar.Filigrana && _simulator.EditionPartners(owner.Id).Count>0)
        {
            ShowCollectionOpportunity(owner);
            return;
        }
        if(_world.LinkedCircuit==null || !_simulator.IsPlayerControlled(owner.Id))
        {
            int contacts=_simulator.EditionPartners(owner.Id).Count;
            var status=!_simulator.IsPlayerControlled(owner.Id)
                ? T("Booking an evening requires group mode.","Для организации чтений нужен режим группы.")
                : contacts>0
                    ? T($"Editorial contacts · {contacts}. Each desk sets its own terms.",
                        $"Редакций для переписки · {contacts}. У каждой свои условия.")
                    : T("No other desk is available for a postal exchange.",
                        "Пока нет доступных редакций для обмена по почте.");
            OverviewLabel(_exchangeLead,status,18,Ink).Name="readings-contacts-count";
            SeasonLink(_exchangeLead,T("Week book","Недельник"),"readings-week",()=>OpenWorldPage(4));
            return;
        }
        var published=_world.TwinEditions.AsEnumerable().Reverse().Where(i=>i.Announced)
            .GroupBy(i=>(i.Home.Group,i.Guest.Group)).Take(6).ToList();
        if(published.Count==0)
        {
            OverviewLabel(_exchangeLead,T("No public reports from other stands yet. Your correspondence stays with the two groups.",
                "Другие трибуны пока не публиковали отчёты. Ваша переписка видна только двум группам."),17,Ink);
            return;
        }
        _letterBulletin.Visible=true;
        EditorialLabel(_letterBulletin,T("From the stands   /   Joint issues","С трибун   /   Совместные выпуски"),26,Burgundy);
        var peers=_simulator.EditionPartners(owner.Id);
        string Score(EventId source)
        {
            var report=_world.MatchdayPlans.FirstOrDefault(p=>p.Outcome?.HistoryId==source);
            if(report==null || _world.Fixtures.FirstOrDefault(f=>f.Id==report.FixtureId) is not {Result:{ } result} fixture)
                return string.Empty;
            return MatchDate(fixture.Date)+"  ·  "+FixtureLabel(fixture)+$"   {result.HomeGoals}–{result.AwayGoals}";
        }
        foreach(var series in published)
        {
            var entry=series.First();
            string Group(OrganizationId id)=>_world.Organizations[id].Name;
            var target=peers.Contains(entry.Home.Group) ? entry.Home.Group : entry.Guest.Group;
            Rule(_letterBulletin,MutedInk,1);
            var row=Columns(_letterBulletin,12);
            var pair=Group(entry.Home.Group)+"   ×   "+Group(entry.Guest.Group);
            var title=OverviewLabel(row,MatchDate(entry.On)+"   /   "+pair,18,Ink);
            title.SizeFlagsHorizontal=SizeFlags.ExpandFill;
            var scores=Columns(_letterBulletin,14);
            OverviewLabel(scores,Score(entry.Origins.Home),17,Ink).SizeFlagsHorizontal=SizeFlags.ExpandFill;
            OverviewLabel(scores,Score(entry.Origins.Guest),17,Ink).SizeFlagsHorizontal=SizeFlags.ExpandFill;
            var count=BoldLabel(row,T("Issues · ","Выпусков · ")+series.Count(),17,Burgundy);
            count.AutowrapMode=TextServer.AutowrapMode.Off;
            count.VerticalAlignment=VerticalAlignment.Center;
            if(!peers.Contains(target)) continue;
            var city=AtlasCityLabel(_world.Clubs[_world.Organizations[target].ClubId].City);
            var news=RoomLink(row,T("Write to · ","Написать · ")+city,()=>
            {
                _letterDesk=target;
                _readingOpen=true;
                RefreshInternationalSection();
                _campaignScroll.ScrollVertical=0;
            });
            if(entry==published[0].First())
            {
                news.Name="readings-news";
                title.Name="readings-byline";
                count.Name="readings-total";
            }
        }
    }

    private void ShowCollectionOpportunity(Organization owner)
    {
        var last=_world.TwinEditions.LastOrDefault(t=>t.Home.Group==owner.Id || t.Guest.Group==owner.Id);
        if(last is not {Result:ReadingResult.Exchanged}) return;
        var today=_world.CurrentDate;
        var until=Math.Min(DateOnly.MaxValue.DayNumber,last.On.DayNumber+GateCollection.Window);
        if(until<today.DayNumber) return;
        var previous=_world.CommunityEvents.FirstOrDefault(e=>e.OrganizationId==owner.Id &&
            e.Kind==CommunityEventKind.Charity && e.Scale==CommunityEventScale.Local && e.ScheduledOn>=last.On &&
            e.EventDate>last.On && e.EventDate.DayNumber<=until);
        if(previous!=null)
        {
            if(GateCollection.At(_world,previous) is { } collected)
                OverviewLabel(_exchangeLead,CollectionLine(collected),17,Ink).Name="collection-delivered";
            else OverviewLabel(_exchangeLead,(previous.Outcome==null
                    ? BiographyText("Collection booked · ","Сбор назначен · ")
                    : BiographyText("Too few volunteers · ","Не хватило помощников · "))+MatchDate(previous.EventDate),
                    17,Ink).Name="collection-planned";
            return;
        }
        var first=CommunityEventCatalog.Find(CommunityEventKind.Charity).LeadDays;
        for(int i=first;i<=until-today.DayNumber;i++)
        {
            var forecast=_simulator.PreviewCommunityEvent(owner.Id,CommunityEventKind.Charity,
                CommunityEventScale.Local,today.AddDays(i));
            if(forecast.Collection is not { } sheet ||
                forecast.Funding.FirstOrDefault(f=>f.UnavailableReason==null) is not { } funding) continue;
            var caption=BiographyText("Plan a local drive · ","Подготовить сбор · ")+MatchDate(forecast.Date)+
                " · "+Money(forecast.Cost)+BiographyText(" · extra parcels +"," · наборы +")+sheet.Parcels;
            SeasonLink(_exchangeLead,caption,"collection-plan",()=>
            {
                ShowWorkspace(Workspace.Culture);
                ReadPaper(_workshopBook,"programme");
                SetDraftField(_communityKind,CommunityEventKind.Charity.ToString());
                SetDraftField(_communityScale,CommunityEventScale.Local.ToString());
                _communityDays.Value=forecast.Date.DayNumber-_world.CurrentDate.DayNumber;
                ShowCommunityPreview();
                SetDraftField(_communityFunding,funding.FundId?.Value.ToString() ?? string.Empty);
                ShowCommunityPreview();
                FocusIntakeTarget(_scheduleCommunity);
            });
            return;
        }
        OverviewLabel(_exchangeLead,BiographyText("No funded date with enough volunteers by ",
            "Не хватает времени, денег или помощников до ")+MatchDate(DateOnly.FromDayNumber(until)),17,Ink);
    }

    private string CollectionLine(GateCollection sheet)
    {
        var title=sheet.Credit==PressCredit.Shared ? BiographyText("Joint heading","Общая подпись")
            : BiographyText("Separate headings","Отдельные подписи");
        var person=_world.Characters[sheet.Editor].Name;
        return title+" · "+_world.Organizations[sheet.Partner].Name+" · "+MatchDate(sheet.ReadOn)+"\n"+
            person+(sheet.EditorPresent ? "  ✓" : BiographyText(" · absent"," · нет на месте"))+
            BiographyText($" · returned {sheet.Returning}, needed {sheet.Needed} · extra parcels +{sheet.Parcels}",
                $" · с чтения {sheet.Returning}, нужно {sheet.Needed} · наборы +{sheet.Parcels}");
    }

    private string LetterCaption(LetterVote vote,bool filed)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var a=vote.Agenda;
        var why=a.Question switch
        {
            LetterQuestion.LongSilence=>T("A year without a reading","Год без совместных чтений"),
            LetterQuestion.Missed=>T("Missed delivery","Обмен не состоялся"),
            LetterQuestion.PublicAppeal=>T("Objections after a public appeal","Возражения после публичного обращения"),
            _=>T("A new local reading","Новые чтения у себя дома")
        };
        var task=vote.Ends()?T("End the series","Завершить переписку"):T("Restore consent","Возобновить переписку");
        var count=T($"For {vote.For} of {vote.Seats} · need {vote.Needed()}",$"За {vote.For} из {vote.Seats} · нужно {vote.Needed()}");
        if (!filed || _world.SelectedOrganizationId==a.Owner)
        {
            count+="\n"+T($"Trusted contact · {vote.Contacts}   /   Full rota · {vote.Busy}",
                $"Доверяют редактору · {vote.Contacts}   /   Заняты на сменах · {vote.Busy}");
            if (a.Question==LetterQuestion.PublicAppeal)
                count+=T($"   /   Public objections · {vote.Concerns}",$"   /   Возражают открыто · {vote.Concerns}");
        }
        if (!filed) return why+"   /   "+T("Vote by ","Решить до ")+LongDate(a.Until)+"\n"+task+" · "+count;
        return _world.Organizations[a.Owner].Name+" · "+why+"\n"+task+" · "+count+" · "+
            (vote.Passed()?T("passed","принято"):T("rejected","отклонено"));
    }

    private void LetterDecisions(VBoxContainer panel,OrganizationId owner,OrganizationId partner)
    {
        var old=_world.LetterVotes.LastOrDefault(v=>v.Agenda.Pair(owner,partner) &&
            (v.Passed() || v.Agenda.Owner==owner));
        var review=_simulator.PreviewLetterVote(owner,partner);
        if (old==null && review==null) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        if (old!=null)
        {
            var result=OverviewLabel(panel,LetterCaption(old,true),17,Ink);
            result.Name="letters-filed";
            result.SetMeta("passed",old.Passed());
            var links=new HFlowContainer();
            panel.AddChild(links);
            SeasonLink(links,T("Minutes","Протокол"),"letters-minutes",()=>OpenArchiveRecord(old.Paper().Id));
            SeasonLink(links,T("Issue","Выпуск"),"letters-issue",()=>OpenArchiveRecord(old.Agenda.Last));
            var first=_world.EditionsOf(owner,partner).First();
            if (first.Receipt!=old.Agenda.Last)
                SeasonLink(links,T("First agreement","Начало обмена"),"letters-first",()=>OpenArchiveRecord(first.Agreement));
            if (old.Agenda.Source!=old.Agenda.Last)
                SeasonLink(links,T("Source","Основание"),"letters-proof",()=>OpenArchiveRecord(old.Agenda.Source));
        }
        if (review==null) return;
        var text=OverviewLabel(panel,LetterCaption(review,false),17,Burgundy);
        text.Name="letters-motion";
        text.SetMeta("support",review.For);
        OverviewLabel(panel,review.Ends()
            ? T("This ends future readings for both desks. Busy staff and lost contact count. Other projects stay open.",
                "Новые чтения прекратятся у обеих редакций. Важны нагрузка и связи с редактором. Другие проекты продолжатся.")
            : T("The meeting can reopen correspondence. Each room still needs its own booking.",
                "Голосование может открыть переписку. Для чтений ещё нужно оплатить оба зала."),17,Ink);
        SeasonLink(panel,T("Review evidence","Основание для решения"),"letters-evidence",()=>OpenArchiveRecord(review.Agenda.Source));
        AddButton(panel,T("Put to a vote","Поставить на голосование"),()=>RunCultureAction(()=>
        {
            if (_simulator.PreviewLetterVote(owner,partner)!=review)
                return T("The terms changed. Check the electorate again.","Условия изменились. Проверьте состав голосующих.");
            var filed=_simulator.DecideLetters(review);
            return filed.Passed()?T("Decision adopted","Решение принято"):T("Motion rejected","Предложение отклонено");
        })).Name="letters-vote";
    }

    private void ShowTwinEditions(Organization owner)
    {
        var peers=_simulator.EditionPartners(owner.Id);
        if(peers.Count==0) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        var other=_letterDesk is { } id && peers.Contains(id) ? id : peers[0];
        string LabelOf(OrganizationId group)=>_world.Organizations.TryGetValue(group,out var entry)
            ? entry.Name : InternationalExchangeCatalogue.NorthportAssemblyName;
        var entries=_world.EditionsOf(owner.Id,other).ToArray();
        var last=entries.LastOrDefault();
        var today=_world.CurrentDate;
        var link=PressLink.From(entries,today);
        var local=GateCollection.Contact(_world,owner.Id,other);
        var source=ColumnLetter.Source(_world,owner.Id,other,today);
        bool inTown=source!=null || last?.Column!=null;
        string label=inTown ? T("Readings across town","Обмен письмами в городе")+" · "+LabelOf(other) :
            local==null ? T("Exchange stories by post","Обмен историями по почте")
            : T("A collection in two cities","Сбор в двух городах")+" · "+LabelOf(other);
        if(last!=null) label+="   /   "+MatchDate(last.On)+" · "+ReadersResult(last,!link.Pending);
        SeasonLink(_exchangeLead,(_readingOpen ? "−  " : "+  ")+label,"readings-open",()=>
        {
            _readingOpen=!_readingOpen;
            RefreshInternationalSection();
        });
        if(!_readingOpen) return;
        var panels=Columns(_exchangeLead,20);
        var left=ColumnBody(panels);
        var right=ColumnBody(panels);
        if(peers.Count==1) EditorialLabel(left,LabelOf(other),24,Burgundy);
        else
        {
            var choose=new OptionButton{Name="readings-peer",FitToLongestItem=false};
            left.AddChild(choose);
            foreach(var group in peers)
            {
                var place=_world.Organizations.TryGetValue(group,out var party)
                    ? AtlasCityLabel(_world.Clubs[party.ClubId].City) : AtlasCityLabel("Northport");
                choose.AddItem(LabelOf(group)+" · "+place);
            }
            choose.Select(System.Array.IndexOf(peers.ToArray(),other));
            choose.ItemSelected+=index=>{ _letterDesk=peers[(int)index]; RefreshInternationalSection(); };
        }
        var state=link.Rhythm switch
        {
            PressRhythm.InTouch=>T("In touch","На связи"),
            PressRhythm.Irregular=>T("Fewer letters","Переписка редеет"),
            PressRhythm.Dormant=>T("Correspondence paused","Перерыв в переписке"),
            _ when inTown=>T("First reading together","Первые совместные чтения"),
            _ when local==StandContact.OldFriends=>T("Old friends","Давняя дружба"),
            _ when local==StandContact.Derby=>T("Derby neighbours","Соперники по дерби"),
            _=>T("First contact","Первое знакомство")
        };
        var closed=_world.SeriesClosedBy(owner.Id,other);
        if (closed!=null) state=T("Editorial partnership ended","Переписка завершена");
        var bond=link.Friends && closed==null ? T("Friends by post","Друзья по переписке") : T("Readings","Совместные чтения");
        BoldLabel(left,$"{bond} · {link.Exchanges}   /   {state}",18,Burgundy).Name="readings-bond";
        OverviewLabel(left,T("Each group reads the other’s letter at home. No trip or common political position is required.",
            "Каждая группа читает письмо другой у себя дома. Ехать на матч или принимать общую позицию не нужно."),17,Ink);
        if ((source ?? last?.Column) is { } account)
        {
            var game=_world.Fixtures.Single(f=>f.Id==account.Fixture);
            var button=SeasonLink(left,MatchDate(game.Date)+" · "+SerrandiaScoreLine(game),
                "readings-column",()=>OpenArchiveRecord(account.Record));
            button.SetMeta("source",account.Record.Value.ToString("N"));
            if (source!=null && !link.Pending)
            {
                var since=source.Delivery.HasValue ? entries.Last(i=>i.Receipt==source.Delivery).On :
                    _world.StandDebates.Single(d=>d.Latest().Record==source.Record).Latest().On;
                var end=ColumnLetter.Deadline(since,source.Delivery.HasValue);
                BoldLabel(left,T("Write by ","Ответить до ")+MatchDate(end),17,Burgundy).Name="readings-until";
                OverviewLabel(left,T("Only the signatories can read. A joint title needs a completed exchange, both returning editors and mutual trust.",
                    "Читать могут только подписанты. Для общей шапки нужны состоявшийся обмен, те же редакторы и взаимное доверие."),17,Ink);
            }
        }
        if(local!=null)
        {
            var preface=local==StandContact.OldFriends
                ? T("The two desks have kept a tin for each other. Both still vote on the credit.",
                    "Группы давно оставляют друг другу банку для сбора. Подпись выбирают голосованием.")
                : T("Derby neighbours. A joint heading takes two successful exchanges and regular contact.",
                    "Соперники по дерби. Для общей подписи нужны два удачных обмена и регулярная связь.");
            OverviewLabel(left,preface,17,Ink).Name="collection-past";
            OverviewLabel(right,T("After delivery · hold a local drive within 28 days. Separate titles need the editor (+2 parcels). A joint title needs the editor and two more returning readers (+4).",
                "После обмена проведите местный сбор за 28 дней. При отдельных подписях нужен редактор (+2 набора). При общей — редактор и ещё двое с чтения (+4)."),17,Ink).Name="collection-terms";
        }
        if(last!=null)
        {
            OverviewLabel(left,EditionArchive(last,!link.Pending),17,Ink).Name="readings-receipt";
            SeasonLink(left,T("Relationship history","История отношений"),"readings-contacts",()=>OpenRelationshipsFor(other));
        }
        LetterDecisions(right,owner.Id,other);
        if(_simulator.CorrespondentOffer(owner.Id,other) is { } offer)
        {
            EditorialLabel(right,MatchDate(offer.On)+"   /   "+Money(offer.HomeCost),24,Burgundy).Name="readings-price";
            OverviewLabel(right,offer.HomeName+"   ×   "+offer.GuestName+"\n"+
                T("Each desk pays for its own evening. The named readers must attend.",
                    "Каждая группа оплачивает свой вечер. Оба редактора должны прийти."),17,Ink);
            if(offer.Return is {} call && offer.Link.Reopen is {} regular)
            {
                var note=OverviewLabel(right,ReturnCaption(call.Accord)+"\n"+
                    T($"Two deliveries together. Use this year's early invitation or wait until {MatchDate(regular)}.",
                      $"Вместе передали два выпуска. Досрочное приглашение доступно раз в год. Можно подождать до {MatchDate(regular)}."),
                    17,Burgundy);
                note.Name="readings-return";
                note.SetMeta("accord",(int)call.Accord);
                SeasonLink(right,T("First of the two issues","Первый из двух выпусков"),
                    "readings-pair-origin",()=>OpenArchiveRecord(call.Earlier));
            }
            if(offer.Reply is {} reply && offer.Link.Reopen is {} usual)
            {
                var old=MatchDate(usual);
                OverviewLabel(right,T(
                    $"The trip fell through. Both editors can meet locally before the usual date of {old}. Each group pays for its own room.",
                    $"Выезд сорвался. Оба редактора готовы провести встречи у себя раньше обычного срока ({old}). Залы оплачивают отдельно."),17,Burgundy).Name="readings-early";
                SeasonLink(right,T("Missed visit","Отчёт о выезде"),"readings-missed",()=>OpenArchiveRecord(reply.Missed));
                SeasonLink(right,T("Entry notice","Условия въезда"),"readings-terms",()=>OpenArchiveRecord(reply.Terms));
            }
            int against=offer.Home.SeparateOnly;
            int total=offer.Home.Consulted;
            OverviewLabel(right,T($"Our readers asking for separate titles · {against} of {total}",
                $"За раздельные выпуски у нас · {against} из {total}"),17,Ink).Name="readings-views";
            var reaction=(EditorialResponse(offer.Home)+EditorialResponse(offer.Guest)).Trim();
            if(reaction.Length>0)
                OverviewLabel(right,reaction,17,Burgundy).Name="readings-appeal";
            if(TripOpinion(offer.Home) is {Length:>0} opinion)
                OverviewLabel(right,opinion+"\n"+T("A later trip can change the next vote.",
                    "После следующего выезда голоса могут измениться."),17,Burgundy).Name="readings-absent";
            void Sign(PressCredit credit)
            {
                var confirm=AddButton(right,EditionCaption(credit)+"  ·  −"+Money(offer.HomeCost),()=>RunCultureAction(()=>
                {
                    if(_simulator.CorrespondentOffer(owner.Id,other)!=offer)
                        return T("The proposal has changed. Check both readings.","Предложение изменилось. Сверьте обе встречи.");
                    var edition=_simulator.PublishTogether(offer,credit);
                    return ReadersResult(edition,false)+" · "+MatchDate(edition.On);
                }));
                confirm.Name="readings-"+credit;
                confirm.Disabled=!offer.CanPay;
            }
            Sign(PressCredit.Separate);
            if(offer.SharedAllowed) Sign(PressCredit.Shared);
            if (offer.Return==null || !offer.CanPay || offer.SharedAllowed || offer.Return.Accord==EditorialAccord.Matching)
                OverviewLabel(right,!offer.CanPay ? T("Insufficient ordinary cash.","В обычной кассе не хватает денег.") :
                offer.SharedAllowed ? T("A joint title earns more trust but a missed delivery costs more credibility.",
                    "Общий заголовок укрепит доверие, но срыв сильнее ударит по репутации.") :
                T("The groups have not agreed on a joint title. Separate copies can go ahead.",
                    "Общую шапку пока не согласовали. Можно обменяться отдельными выпусками."),17,MutedInk);
        }
        else
        {
            string note=closed!=null ? closed.Agenda.Owner==owner.Id ?
                T("Hold a paid local story evening with at least two people. A new vote opens the following day for four weeks.",
                    "Проведите оплаченный вечер историй с двумя участниками или больше. Со следующего дня на голосование будет четыре недели.") :
                T("Only the other desk can restore its consent.","Только другая редакция может вернуть своё согласие.") :
                link.Pending ? T("Both evenings paid. Check the result after the reading.",
                "Оба вечера оплачены. Итог появится после чтений.") :
                inTown && source==null ? T("This invitation has lapsed. Another joint account or successful mediation can reopen it.",
                    "Срок приглашения истёк. Для нового обмена нужен совместный отчёт или успешное посредничество.") :
                link.Reopen>today ? T("Write again from ","Снова можно написать с ")+MatchDate(link.Reopen.Value) :
                T("No agreement yet. Both groups need a free date, a reader, a second helper and funds.",
                  "Пока нет договорённости. Обеим группам нужны свободная дата, чтец, помощник и деньги.");
            OverviewLabel(right,note,18,Ink).Name="readings-wait";
        }
        Rule(_exchangeLead,Ink,1);
    }

    private void ShowPassageQuote(Organization owner)
    {
        if (_world.CoastOn(_world.CurrentDate) is not { } current) return;
        var next = _world.CoastAgreements.Last();
        ShowCupNotice(owner);
        if (_world.Interruption!=null && owner.Id==HarbourLease.Assembly) ShowMillhaven();
        if (_world.MillhavenLetters.Count==2) ShowReadingArchive(owner);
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
            if (_simulator.CancelledMatchdayPlanFor(owner.Id,game.Id) != null ||
                _simulator.ExchangeLicences(owner.Id).Any(n=>n.Match.Id==game.Id && n.Booking!=null)) continue;
            if (_world.CoastTravelBlock(owner.ClubId,game,_world.CurrentDate) is not { } block)
            {
                if (_world.IsHarbourPartner(project.PartnerId.GetValueOrDefault()) &&
                    _simulator.MatchdayPlanFor(owner.Id,game.Id) == null &&
                    _world.CoastPermitSource(_world.CurrentDate,game.Date) is {} permit)
                {
                    var last=game.Date.AddDays(-_simulator.InternationalVisitBookingDays(game.Id,owner.Id));
                    var due=MatchDate(last);
                    var wording=last==_world.CurrentDate
                        ? BiographyText("Last day to book travel · ","Сегодня последний день брони · ")
                        : BiographyText("Travel still unpaid · book through ","Проезд не оплачен · последний день брони ");
                    SeasonLink(_exchangeLead,wording+due,"coast-travel-due",()=>OpenMatchday(game.Id))
                        .SetMeta("source",permit.Record.Value.ToString("N"));
                }
                continue;
            }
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
