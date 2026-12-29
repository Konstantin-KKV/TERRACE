using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private VBoxContainer _programmeDesk = null!;

    private string DebateTitle(StandReply reply) => reply switch
    {
        StandReply.Invite => BiographyText("Who writes for the stand?", "Кто пишет от имени трибуны?"),
        StandReply.Postpone => BiographyText("Another week to reply", "Ещё неделя на ответ"),
        StandReply.Decline => BiographyText("Separate letters, no contest", "Каждый пишет за себя"),
        StandReply.Withdraw => BiographyText("Proposal withdrawn", "Предложение отозвано"),
        StandReply.Discuss => BiographyText("Both groups have a voice", "Обе группы высказались"),
        StandReply.Mediate => BiographyText("Two delegates will review the byline", "Два представителя проверят текст"),
        StandReply.MoveReview => BiographyText("Byline review moved with the same two delegates", "Те же представители сверят подпись в новый срок"),
        StandReply.Accept => BiographyText("Reports from the next home match", "Отчёты с ближайшего домашнего матча"),
        StandReply.Sport => BiographyText("A joint side in the amateur cup", "Общая команда на любительском кубке"),
        StandReply.Expired => BiographyText("No reply. The other group expected one.", "Ответа не было. Другая группа на него рассчитывала."),
        StandReply.Refused => BiographyText("No joint agreement. No fee taken.", "Согласия нет. Списаний нет."),
        StandReply.Reconciled => BiographyText("Both delegates agreed on shared credits", "Представители договорились об общей подписи"),
        StandReply.NoMandate => BiographyText("One or both delegates were unavailable", "Обсудить текст вдвоём не удалось"),
        StandReply.JointReport => BiographyText("Two reports, one programme", "Два отчёта в одной программке"),
        StandReply.SingleReport => BiographyText("Only one group reported from the stand", "На трибуне была только одна группа"),
        StandReply.EmptyReport => BiographyText("No witnesses for the programme", "Матч некому было описать"),
        StandReply.Played => BiographyText("Both groups played in the cup", "Обе группы сыграли в кубке"),
        StandReply.Drive => BiographyText("Food drive at the rail depot","Раздача продуктов у депо"),
        StandReply.Distributed => BiographyText("Both groups worked the depot shift","Обе группы вышли на раздачу"),
        StandReply.Unstaffed => BiographyText("Too few hands at the depot. The fee was spent.","На раздачу не хватило людей. Деньги уже потрачены."),
        StandReply.ShortSide => BiographyText("Short-handed. The cup fee was spent.", "Состав не собрался. Взнос за кубок не возвращается."),
        _ => ""
    };

    private string DebateNote(DebateEntry entry, RivalColumn column=null, bool includeScore=true)
    {
        var text=entry.Reply==StandReply.Accept && column!=null
            ? BiographyText("Compare eyewitness letters","Сверка писем очевидцев") : DebateTitle(entry.Reply);
        if (includeScore && column!=null)
        {
            var game=_world.Fixtures.Single(f=>f.Id==column.Fixture);
            text+="\n"+MatchDate(game.Date)+" · "+SerrandiaScoreLine(game);
        }
        if (entry.Due is { } due)
            text+=(entry.Waiting() ? BiographyText(" · Closes "," · Вопрос закроется ") : "   /   ")+MatchDate(due);
        if(entry.NamedOnly) text+=BiographyText(" · Only the two named witnesses"," · Только два указанных очевидца");
        if (entry.People.Count>0) text+="\n"+string.Join(" · ",entry.People.Select(id=>CharacterName(id)));
        if (entry.Reply==StandReply.MoveReview && entry.Due is { } changed)
            text+=BiographyText("\nOriginal date · ","\nПрежняя дата · ")+MatchDate(changed.AddDays(-7))+
                BiographyText(". Both must still attend. No further postponement.", ". Нужны оба представителя. Повторного переноса нет.");
        if (entry.Reply==StandReply.Accept && column==null)
            text+=BiographyText("\nOnly actual attendees can file a report. Book attendance separately.",
                "\nОтчёт напишут только те, кто попадёт на матч. Участие оформляется отдельно.");
        if (entry.Reply==StandReply.Sport)
            text+=BiographyText("\n65 paid. All four must turn up. The cup has no reserve places.",
                "\nУплачено 65. Нужны все четверо. Замен в заявке нет.");
        if (entry.Reply==StandReply.Drive)
            text+=BiographyText("\n60 paid by the host. At least three of the four must come.",
                "\nОрганизаторы заплатили 60. Нужны хотя бы трое из четверых.");
        if (entry.Reply==StandReply.Distributed && _world.CommunityEvents.FirstOrDefault(e=>e.Id==entry.Cup)?.Outcome is { } served)
            text+=BiographyText("\nFood parcels handed out · ","\nВыдали продуктовых наборов · ")+served.Impact;
        if (entry.Reply is StandReply.Drive or StandReply.Distributed or StandReply.Unstaffed)
            text+=BiographyText("\nEach group keeps its own byline. Debts are settled separately.",
                "\nКаждая группа подписывает свой текст. По долгам рассчитываются отдельно.");
        if (entry.Reply==StandReply.Postpone)
            text+=BiographyText("\nThe next discussion can start tomorrow.","\nПродолжить обсуждение можно со следующего дня.");
        return text;
    }

    private string ReplyLabel(DebateOffer offer) => offer.Reply switch
    {
        StandReply.Invite => BiographyText("Open the question","Вынести на обсуждение"),
        StandReply.Postpone => BiographyText("Postpone 7 days","Отложить на неделю"),
        StandReply.Decline => BiographyText("Decline","Отказаться"),
        StandReply.Withdraw => BiographyText("Withdraw","Отозвать"),
        StandReply.Discuss => BiographyText("Talk it through","Обсудить вместе"),
        StandReply.Mediate => BiographyText("Delegate review · 7 days","Через посредников · 7 дней"),
        StandReply.MoveReview => BiographyText("Move review to ", "Перенести сверку на ") + MatchDate(offer.Due!.Value),
        StandReply.Accept when offer.Column!=null && offer.Replacement!=null =>
            BiographyText("Ask the other two witnesses","Поручить другим очевидцам"),
        StandReply.Accept when offer.Column!=null && offer.Editors?.WillSign!=true =>
            BiographyText("Record the refusal","Принять отказ"),
        StandReply.Accept => BiographyText("Accept · match reports","Принять · отчёты")+ "   /   "+MatchDate(offer.Due!.Value),
        StandReply.Drive => BiographyText("Staff the depot","На раздачу к депо")+"   /   "+Money(offer.Price)+"   /   "+MatchDate(offer.Due!.Value),
        StandReply.Sport => BiographyText("Offer a joint cup entry","Предложить общий кубок")+"   /   "+Money(offer.Price)+"   /   "+MatchDate(offer.Due!.Value),
        _ => ""
    };

    private string CupNoticeText(StandDebate d,bool decision)
    {
        var hold=d.Ruling;
        var name=OrganizationName(d.Other);
        if (decision && hold.Return is { } result)
            return name+"  ·  "+MatchDate(result.On)+"\n"+(result.Evidence==null
                ? BiographyText("The 28 days are over. The group may enter new cups again.",
                    "Срок в 28 дней истёк. Группа снова может заявляться на кубки.")
                : BiographyText("The two groups reviewed the shift and the meeting. Early return approved.",
                    "Обе группы сверили смену и протокол встречи. Досрочный допуск подтверждён."));
        return name+"  ·  "+MatchDate(hold.On)+"\n"+BiographyText(
            "After joining the cup the visitors booked a second event that day. Both places stood empty. Only the group's new cup entries are on hold.",
            "После заявки на кубок гости оплатили другое событие на тот же день. Оба места пустовали. Приостановлены только новые кубковые заявки этой группы.")+
            "\n"+BiographyText("Review from ","Пересмотр с ")+MatchDate(hold.ReviewOn())+
            BiographyText("  ·  Automatic return ","  ·  Допуск с ")+MatchDate(hold.Ends());
    }

    private void CupDossier(OrganizationId owner,StandDebate d)
    {
        var hold=d.Ruling;
        OverviewLabel(_programmeDesk,CupNoticeText(d,hold.Return!=null),16,Ink).Name="cup-notice";
        if (hold.Return==null && d.Other==owner)
        {
            var pair=string.Join(" / ",d.Entries[^2].People.Skip(2).Select(id=>CharacterName(id)));
            var done=_world.CommunityEvents.Exists(e=>hold.Service(d,e,_world.CurrentDate));
            OverviewLabel(_programmeDesk,(done ? "✓  " : "1  ")+BiographyText(
                "Complete a new food drive or story evening with either guest.","Проведите раздачу или вечер историй с одним из гостей.")+
                "  "+pair+"\n"+BiographyText("2  Then host the other group at an open meeting. Both sides must be on speaking terms.",
                "2  Затем пригласите вторую группу на открытую встречу. Для пересмотра нужно взаимное доверие."),16,Ink).Name="cup-terms";
            if (_simulator.CupReview(owner,hold.Notice) is { } proof)
                RoomLink(_programmeDesk,BiographyText("Review both records and return to the cup","Сверить документы и вернуть допуск"),
                    ()=>RunIcebergAction(()=>
                    {
                        _simulator.RequestCupReview(owner,hold.Notice,proof);
                        return BiographyText("Registration reopened","Заявки снова принимаются");
                    })).Name="cup-review";
        }
        var buttons=new HFlowContainer();
        _programmeDesk.AddChild(buttons);
        RoomLink(buttons,BiographyText("Cup notice","Решение по кубку"),()=>OpenArchiveRecord(hold.Notice)).Name="cup-paper";
        if (hold.Return is { } end)
            RoomLink(buttons,BiographyText("Return to the cup","Допуск к кубку"),()=>OpenArchiveRecord(end.Record)).Name="cup-return";
    }

    private void ShowTripPause(OrganizationId owner,StandDebate file)
    {
        if(_world.Opening is not {Kind:OpeningKind.Pause} start || start.Group!=owner ||
            file!=_world.PauseCase()) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        var name=CharacterName(start.Recorder);
        var day=start.Day.AddDays(23);
        var trip=_world.Fixtures.Single(f=>f.Kind==FootballFixtureKind.Club && f.Date==day && f.AwayClubId==start.Club);
        var booking=_simulator.MatchdayPlanFor(owner,trip.Id);
        var review=_simulator.ReviewTrip(owner);
        var line=PresentationSettingsDialog.BriefNotices
            ? T("One group trip on hold","Пауза на один выезд")
            : T("After a reported disturbance the volunteer took a break. No one was named responsible.",
                "После сообщения о беспорядках участник взял паузу. Виновных не называли.");
        line+="\n"+name+" · "+MatchDate(day)+" · ";
        if(day<=_world.CurrentDate)
            line+=booking?.Outcome?.Attendees.Contains(start.Recorder)==true ? T("Travelled","Поехал с группой") : T("Did not travel with the group","Без выезда с группой");
        else if(booking==null) line+=T("Group booking cancelled.","Групповая бронь отменена.");
        else if(file.ReturnDesk!=null) line+=T("Available again. Check seats separately.","Снова в составе. Наличие мест проверьте отдельно.");
        else if(review is {} ready) line+=T("Both records are in. Sign by July 17","Обе записи на месте. Подпись до 17 июля включительно")+" · "+CharacterName(ready.Signer);
        else if(file.Latest() is {Due:null} end && !DeskReturn.Closed(end.Reply))
            line+=T("This exchange ended without a return. Only this trip is affected.",
                "Вопрос закрыт без возвращения. Пауза действует только на этот выезд.");
        else if(_simulator.LeadershipQuestionPending(owner) && _world.CurrentDate<=start.Day.AddDays(16))
            line+=T("The chair must be settled by July 17 to sign.","До 17 июля нужно выбрать руководителя для подписи.");
        else if(_world.CurrentDate>start.Day.AddDays(16)) line+=T("The deadline passed. Other dates remain open.","Срок прошёл. Другие даты доступны.");
        else if(DeskReturn.Closed(file.Latest().Reply))
            line+=T("Reply on record. Complete a new event with this volunteer and sign by July 17. Keeping the pause costs nothing.",
                "Ответ записан. До 17 июля проведите новое событие с участником и подпишите решение. Можно бесплатно оставить паузу.");
        else if(file.Latest() is {Due:{} due} scheduled && !scheduled.Waiting())
            line+=T("Awaiting the result on ","Ждём результата ") + MatchDate(due);
        else line+=T("By July 17, reply to the byline question and complete a group event with this volunteer. Separate letters are fine.",
            "До 17 июля включительно ответьте по поводу подписи и проведите событие с участником. Можно писать отдельно.");
        OverviewLabel(_programmeDesk,line,17,Ink).Name="pause-terms";
        var links=new HFlowContainer();
        _programmeDesk.AddChild(links);
        if(file.ReturnDesk is {} filed)
        {
            RoomLink(links,T("Trip review","Решение по выезду"),()=>OpenArchiveRecord(filed.Paper(owner).Id)).Name="pause-paper";
            RoomLink(links,T("Completed event","Проведённая встреча"),()=>OpenArchiveRecord(filed.Service)).Name="pause-source";
        }
        else if(review is {} quote)
            RoomLink(links,T("Confirm the return","Подтвердить возвращение"),()=>RunIcebergAction(()=>
            {
                _simulator.FileTripReview(owner,quote);
                return T("Group duty resumed","Участник вернулся");
            })).Name="pause-return";
        else if(DeskReturn.Closed(file.Latest().Reply) && _world.CurrentDate<=start.Day.AddDays(16) &&
            booking!=null && !_simulator.LeadershipQuestionPending(owner))
            RoomLink(links,T("Plan a group event","Выбрать событие"),()=>
            {
                ShowWorkspace(Workspace.Culture);
                ReadPaper(_workshopBook,"programme");
            }).Name="pause-plan";
        RoomLink(links,T("July 24 trip","Выезд 24 июля"),()=>OpenMatchday(trip.Id)).Name="pause-trip";
    }

    private void RefreshProgrammeDesk(OrganizationId owner,OrganizationId? subject)
    {
        ClearChildren(_programmeDesk);
        _programmeDesk.Visible=false;
        if (subject is not { } other) return;
        var debate=_world.ProgrammeBetween(owner,other);
        var offers=_simulator.ProgrammeReplies(owner,other);
        if (debate==null && offers.Count==0) return;
        _programmeDesk.Visible=true;
        var fresh=offers.Any(o=>o.Reply==StandReply.Invite);
        var item=debate?.Latest();
        Rule(_programmeDesk,Burgundy,1);
        var heading=!fresh && item?.RecordKind()==DebateEntry.Depot ? ArchiveKind(DebateEntry.Depot) : DebateTitle(StandReply.Invite);
        if (!fresh && debate?.Ruling is { } cup)
            heading=ArchiveKind(cup.Return?.Kind() ?? CupRuling.Issued);
        BoldLabel(_programmeDesk,heading,18,Burgundy).Name="programme-title";
        var column=fresh ? offers.First(o=>o.Reply==StandReply.Invite).Column : debate?.Column;
        if (column!=null)
        {
            var match=_world.Fixtures.Single(f=>f.Id==column.Fixture);
            var rival=_world.Organizations[other].ClubId;
            var pairing=column.Exchange.HasValue ? null : _simulator.ClubRegisterFor(_world.Organizations[owner].ClubId)?
                .Pairings.FirstOrDefault(p=>p.Opponent.Id==rival);
            string where=column.Exchange.HasValue ? BiographyText("Exchange","Обмен") :
                pairing is {CloseDerby:true} ? BiographyText($"Local derby · {pairing.Played} meetings",$"Дерби · встреч {pairing.Played}") :
                BiographyText("Match report","Отчёт о матче");
            var report=RoomLink(_programmeDesk,where+"   /   "+MatchDate(match.Date)+" · "+SerrandiaScoreLine(match),
                ()=>OpenArchiveRecord(column.Result));
            report.Name="programme-result";
            report.SetMeta("source",column.Result.Value.ToString("N"));
            report.SizeFlagsHorizontal=SizeFlags.ExpandFill;
            report.AutowrapMode=TextServer.AutowrapMode.WordSmart;
            if (offers.FirstOrDefault(o=>o.Reply==StandReply.Accept) is {} reply)
            {
                string T(string en,string ru)=>BiographyText(en,ru);
                string Names(BylinePair pair)=>CharacterName(pair.Editor)+" · "+CharacterName(pair.Guest);
                var answer=reply.Editors is {} pair
                    ? Names(pair)+(pair.PublicDifference ?
                        T(" · Different public positions on campaigning"," · Разные публичные позиции по агитации") : "")+
                        (pair.WillSign ? T(" · Both will edit"," · Оба готовы к сверке")
                            : T(" · Declined a joint byline"," · Общей подписи не будет"))
                    : T("The groups cannot agree a joint edition.","Объединения не согласовали общий выпуск.");
                if(reply.Replacement is {} backups)
                    answer+="\n"+T("Two other witnesses offered to edit · ","Другие очевидцы готовы сверить письма · ")+Names(backups);
                OverviewLabel(_programmeDesk,answer,17,Ink).Name="programme-editors";
            }
            else if (fresh || item?.Waiting()==true)
                OverviewLabel(_programmeDesk,BiographyText(
                    "The editors disagree on a shared byline. Only people at this match can sign a letter. Compare accounts in three days, keep separate columns or offer a joint cup entry.",
                    "Чьи имена поставить под отчётом? Подписаться могут только очевидцы. Сверка займёт три дня. Можно выпустить отдельные колонки или предложить общую заявку на кубок."),17,Ink);
        }
        else if (fresh || item?.Reply==StandReply.Invite)
            OverviewLabel(_programmeDesk,BiographyText(
                "After the meeting both groups want the byline. Compare accounts from the stand, talk, or enter a joint side in the amateur cup. The host pays only if the other group agrees.",
                "После встречи обе группы хотят подписать отчёт. Можно сравнить впечатления от матча, договориться или сыграть вместе в любительском кубке. Взнос спишут только при согласии второй группы."),17,Ink);
        if (item!=null && !fresh)
        {
            var text=item.Reply==StandReply.Invite
                ? BiographyText("Question closes ","Вопрос закроется ")+MatchDate(item.Due!.Value)
                : DebateNote(item,column,false);
            OverviewLabel(_programmeDesk,text,17,Ink).Name="programme-outcome";
        }
        if (debate?.Owner==owner && item?.ReviewClash(_world,owner,_world.CurrentDate) is { } booking)
        {
            var reason=CommunityEventName(booking.Kind)+"   /   "+BiographyText("paid ","оплачено ")+Money(booking.Cost);
            var alternatives=offers.Any(o=>o.Reply==StandReply.MoveReview)
                ? BiographyText("Both delegates can meet a week later. Moving the review once costs no extra money.",
                    "Оба представителя пока свободны через неделю. Сверку можно один раз перенести без доплаты.")
                : item.Reply==StandReply.MoveReview
                ? BiographyText("The review has already moved once.", "Сверку уже переносили.")
                : BiographyText("Both delegates have to agree on a new date. No shared date is available.",
                    "Для переноса нужны оба представителя. Сейчас общей даты нет.");
            OverviewLabel(_programmeDesk,reason+"\n"+BiographyText("Our delegate cannot sign that day. ",
                "Наш представитель пропустит сверку. ")+alternatives+" "+
                BiographyText("Withdrawing leaves the booking intact.","При отзыве предложения бронь сохранится."),
                17,Burgundy).Name="programme-review-clash";
        }
        if (offers.FirstOrDefault(o=>o.Shift!=null)?.Shift is { } shift)
        {
            var crew=shift.Crew().Select(id=>CharacterName(id));
            OverviewLabel(_programmeDesk,BiographyText(
                "Food drive · The host pays. Three must attend. Separate bylines and debts stay in place.",
                "Раздача продуктов · Платят хозяева. Нужны трое. Подписи отдельные, долги остаются.")+
                "\n"+string.Join(" · ",crew),16,Ink).Name="programme-shift";
        }
        var buttons=new HFlowContainer();
        _programmeDesk.AddChild(buttons);
        foreach (var offer in offers)
            RoomLink(buttons,ReplyLabel(offer),()=>RunIcebergAction(()=>
            {
                var response=_simulator.ReplyToProgramme(offer);
                return response.Column!=null && response.Latest().Reply==StandReply.Accept
                    ? BiographyText("Letters due ","Сверка писем ")+MatchDate(response.Latest().Due!.Value)
                    : DebateTitle(response.Latest().Reply);
            })).Name="programme-"+offer.Reply;
        if (item!=null)
        {
            if (item.Reply==StandReply.Accept && item.Match is { } game)
                RoomLink(buttons,BiographyText("Matchday","День матча"),()=>OpenMatchday(game)).Name="programme-fixture";
            RoomLink(buttons,BiographyText("Minutes","Протокол"),()=>OpenArchiveRecord(item.Record)).Name="programme-paper";
        }
        if (debate?.Column is {Exchange:null} && _simulator.EditionPartners(owner).Contains(other) &&
            (ColumnLetter.Source(_world,owner,other,_world.CurrentDate)!=null ||
             _world.EditionsOf(owner,other).Any(i=>i.Column!=null)))
        {
            RoomLink(buttons,BiographyText("Readings across town","Обмен письмами в городе"),()=>
            {
                _letterDesk=other;
                _readingOpen=true;
                ShowWorkspace(Workspace.World);
                OpenWorldPage(1);
                Callable.From(()=>
                {
                    if (_readingOpen && _letterDesk==other &&
                        _exchangeLead.FindChild("readings-open",true,false) is Button target && target.IsVisibleInTree())
                        FocusIntakeTarget(target);
                }).CallDeferred();
            }).Name="programme-city-reading";
        }
        if (debate!=null && !fresh) ShowTripPause(owner,debate);
        if (debate?.Ruling!=null && !fresh) CupDossier(owner,debate);
        if (debate!=null && _world.StandBreaks.LastOrDefault(b=>b.Group==owner &&
            b.CupResult==debate.Latest().Record) is { } duty)
            DutyCard(_programmeDesk,duty,"duty");
        Rule(_programmeDesk,RuleInk,1);
    }
}
