using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private string PageTitle(bool joint)=>joint?BiographyText("Two signatures","Две подписи"):
        BiographyText("Different takes","Разные взгляды");

    private string LeavingTitle(LeavingContact entry) =>
        (entry.ThankGroup?BiographyText("Workshop credit","Благодарность за смену"):
            BiographyText("A private call","Личный звонок"))+"   /   "+CharacterName(entry.Peer);

    private void BuildLeavingContacts(VBoxContainer page,PersonalCareer career)
    {
        if(career.Farewells?.FindLast(f=>f.Day==_world.CurrentDate) is { } sent)
        {
            RoomLink(page,LeavingTitle(sent),()=>OpenLifeSource(sent.Entry(career).Id)).Name="leaving-history";
            return;
        }
        var offers=_simulator.FormerContacts();
        if(offers.Count==0) return;
        BoldLabel(page,OrganizationName(offers[0].Line.Former)+"   /   "+
            BiographyText("After leaving","После выхода из группы"),19,Burgundy).Name="leaving-offer";
        OverviewLabel(page,BiographyText("One optional reply by ","Можно ответить одному человеку до ")+LongDate(offers[0].Until),17,Ink);
        var who=new OptionButton{Name="leaving-speaker",FitToLongestItem=false};
        foreach(var choice in offers) who.AddItem(CharacterName(choice.Line.Peer));
        if(offers.Count>1) page.AddChild(who);
        else { who.Free(); BoldLabel(page,CharacterName(offers[0].Line.Peer),18,Ink); }
        var line=OverviewLabel(page,string.Empty,17,Ink);
        var current=offers[0];
        void Reply(bool thanks)=>RunCareerAction(()=>LeavingTitle(_simulator.AnswerFormerContact(current,thanks)),"read-day");
        var call=RoomLink(page,BiographyText("Call privately · 1 h","Позвонить лично · 1 ч"),()=>Reply(false));
        call.Name="leaving-call";
        var shift=RoomLink(page,BiographyText("Share the workshop credit with the former group · 2 h",
            "Передать благодарность за смену прежней группе · 2 ч"),()=>Reply(true));
        shift.Name="leaving-credit";
        void Show(int index)
        {
            current=offers[index];
            var held=current.Line.Declaration!=null;
            line.Text=current.Stance switch
            {
                LeavingStance.KeepInTouch=>held?BiographyText("“We can still talk, whatever colours you wear.”",
                    "«Созвонимся. За кого ты теперь болеешь, между нами ничего не меняет»."):
                    BiographyText("“We can still call each other outside the group.”","«Группа отдельно, а созваниваться давай по-прежнему»."),
                LeavingStance.NeedsRepair=>BiographyText("“I’m not ready to talk. Let’s leave the group out of this.”",
                    "«Сейчас я говорить не хочу. И группу давай не будем вмешивать»."),
                _=>current.Line.Service!=null && !held?BiographyText("“I can acknowledge your last workshop shift.”",
                    "«Могу передать группе благодарность за твою последнюю смену»."):
                    BiographyText("“Good luck. See you around.”","«Удачи. Может, ещё увидимся».")
            };
            call.Visible=current.Stance==LeavingStance.KeepInTouch;
            shift.Visible=current.Stance!=LeavingStance.NeedsRepair && !held && current.Line.Service!=null;
            call.Disabled=!current.Call;
            shift.Disabled=!current.Thanks;
        }
        if(offers.Count>1) who.ItemSelected+=index=>Show((int)index);
        Show(0);
    }

    private string FolioTitle(WitnessFolio folio) => BiographyText("Two matches · edited by ","Два матча · редактор ")+CharacterName(folio.Editor);

    private void BuildWitnessFolio(VBoxContainer page,PersonalCareer career)
    {
        if(career.Folios?.FindLast(f=>f.Day==_world.CurrentDate) is { } bound)
        {
            RoomLink(page,FolioTitle(bound),()=>OpenLifeSource(bound.Entry(career).Id,StoryKind.Groups)).Name="folio-history";
            return;
        }
        if(_simulator.FolioOffer() is not { } offer) return;
        var name=CharacterName(offer.Reader);
        BoldLabel(page,BiographyText("Two matches in one issue","Два матча в одном выпуске")+"   /   "+
            BiographyText("Until ","До ")+LongDate(offer.Until),19,Burgundy).Name="folio-offer";
        foreach(var sheet in new[]{offer.First,offer.Second})
            OverviewLabel(page,career.Keepsakes.Single(k=>k.HistoryId==sheet.Page).Caption,17,Ink);
        OverviewLabel(page,BiographyText("A private copy for the two of you. The editor earns the other author’s trust. Letters stay private.",
            "Выпуск останется у вас двоих. У соавтора вырастет доверие к редактору. Письма в выпуск не попадут."),17,MutedInk);
        void Choice(bool edit)
        {
            var title=edit?BiographyText("Edit it myself · 3 h","Взять редактуру на себя · 3 ч")
                :BiographyText("Give the edit to ","Передать редактуру · ")+name+BiographyText(" · 2 h"," · 2 ч");
            var button=RoomLink(page,title,()=>RunCareerAction(()=>FolioTitle(_simulator.BindWitnessFolio(offer,edit)),"read-day"));
            button.Name=edit?"folio-edit":"folio-delegate";
            button.Disabled=edit && offer.Hours<3;
        }
        Choice(true);
        Choice(false);
    }

    private void BuildWitnessPage(VBoxContainer page,PersonalCareer career)
    {
        if(career.WitnessPages?.FindLast(w=>w.Day==_world.CurrentDate) is { } recorded)
        {
            var item=career.Keepsakes.Single(k=>k.HistoryId==recorded.Page);
            RoomLink(page,PageTitle(recorded.Joint)+" · "+KeepsakeLabel(item.Kind),
                ()=>OpenLifeSource(recorded.Entry(career,item.Caption).Id,StoryKind.Matches)).Name="page-history";
            return;
        }
        if(_simulator.WitnessInvitation() is not { } invitation) return;
        var name=CharacterName(invitation.Reader);
        var quote=invitation.Proposal switch
        {
            PassportKeepsakeKind.TravelNotes=>BiographyText("“We both made the trip. Shall we mark the town together?”",
                "«Мы оба добрались на выезд. Давай вместе отметим этот город?»"),
            PassportKeepsakeKind.TicketCollection=>BiographyText("“Another ticket for the same ground. Let's sign this one.”",
                "«Ещё один билет на этот стадион. Давай подпишем его вместе?»"),
            _=>BiographyText("“My first time here. I'd rather remember the stand than the score. Both our names?”",
                "«Я впервые на этом стадионе. Давай оставим на память о трибуне обе подписи?»")
        };
        BoldLabel(page,name+"   /   "+BiographyText("Until ","До ")+LongDate(invitation.Until),19,Burgundy).Name="page-request";
        OverviewLabel(page,quote,18,Ink);
        OverviewLabel(page,BiographyText("Private passport. The letter stays between you. No obligation.",
            "Личный паспорт. Письмо останется в переписке. Можно не отвечать."),17,MutedInk);
        void Choice(bool joint)
        {
            var kind=joint?invitation.Proposal:PassportKeepsakeKind.MatchReport;
            var caption=joint?invitation.JointCaption:invitation.OwnCaption;
            var title=joint?BiographyText("Sign together · 2 h","Подписать вместе · 2 ч"):
                BiographyText("Disagree and file my own · 1 h","Не согласиться и записать по-своему · 1 ч");
            OverviewLabel(page,KeepsakeLabel(kind)+"   /   "+caption,17,Ink);
            var button=RoomLink(page,title,()=>RunCareerAction(()=>
            {
                _simulator.FileWitnessPage(invitation,joint);
                return PageTitle(joint)+" · "+KeepsakeLabel(kind);
            },"read-day"));
            button.Name=joint?"page-joint":"page-solo";
            button.Disabled=!(joint?invitation.JointOpen:invitation.OwnOpen);
        }
        Choice(true);
        Choice(false);
        if(!invitation.JointOpen) OverviewLabel(page,BiographyText("Time left today","Осталось сегодня")+" · "+
            _simulator.PersonalFreeHours(_world.CurrentDate)+BiographyText(" h"," ч"),17,Burgundy);
    }

    private string RepairTitle(CharacterId person)=>BiographyText("Talked it over","Разговор после срыва")+" · "+CharacterName(person);

    private void BuildRepairOffer(VBoxContainer page,CharacterId reader,string context)
    {
        if(_simulator.ContactAfterBreach(reader) is not { } answer) return;
        var line=answer.Stance switch
        {
            ContactStance.WaitingForReply=>BiographyText("“I'd still like that account first.”","«Я всё ещё жду обещанный рассказ»."),
            ContactStance.NeedsReunion=>BiographyText("“Let's leave this until we've been to another game together.”",
                "«Давай вернёмся к этому после следующего общего матча»."),
            ContactStance.Busy=>BiographyText("“I can't talk today.”","«Сегодня поговорить не получится»."),
            ContactStance.Rebuilding=>BiographyText("“Thanks for calling. Let's see how our next game goes.”",
                "«Спасибо за звонок. Посмотрим, как пройдёт следующий общий матч»."),
            ContactStance.Reconnected=>BiographyText("You've shared a match since the call. You can meet again.",
                "После разговора вы снова были на одном матче. Можно договориться о встрече."),
            _=>answer.Conversation.Reunion!=null
                ? BiographyText("“I saw you at the ground. We can talk now.”","«Виделись на стадионе. Теперь можно поговорить».")
                : BiographyText("“Your letter arrived. Let's talk about what happened.”","«Письмо пришло. Давай обсудим, что случилось».")
        };
        OverviewLabel(page,CharacterName(reader)+"   /   "+line,18,Ink).Name="contact-stance-"+context;
        if (context is "city" or "mentor" && answer.Stance == ContactStance.WaitingForReply &&
            _world.Career is { } career && career.CanAnswer(_world.CurrentDate) &&
            career.LettersHome.Last().Request.Reader == reader)
            RoomLink(page, BiographyText("Open the promised account", "Открыть обещанный рассказ"), () =>
            {
                ReadPaper(_journalDesk, "day");
                FocusCareer("account-copy");
            }).Name = context + "-letter";
        if(answer.Stance!=ContactStance.WillTalk) return;
        var link=RoomLink(page,BiographyText("Call about the missed promise · 2 h","Позвонить по поводу обещания · 2 ч"),
            ()=>RunCareerAction(()=>
            {
                var note=_simulator.DiscussBrokenPromise(answer.Conversation);
                _storySelection=note.Id;
                _storyFilter=StoryKind.Life;
                return RepairTitle(reader);
            },context=="day"?"read-day":context=="mentor"?"read-membership":
                context=="city"?"read-city-life":"read-career-path"));
        link.Name="contact-talk-"+context;
        link.Disabled=!answer.HasTime;
        if(!answer.HasTime) OverviewLabel(page,BiographyText("You need two free hours.","Нужны два свободных часа."),17,Burgundy);
    }

    private string LetterStatus(string state)=>state switch
    {
        nameof(AccountStep.Promised)=>BiographyText("Promised a match account","Обещан рассказ о матче"),
        nameof(AccountStep.Passed)=>BiographyText("Declined to write","Отказ от просьбы"),
        nameof(AccountStep.Missed)=>BiographyText("Missed the deadline","Срок пропущен"),
        nameof(AccountStep.Kept)=>BiographyText("Sent on time","Отправлено вовремя"),
        _=>BiographyText("Sent late","Отправлено с опозданием")
    };

    private string LetterSource(AccountRequest request)
    {
        var match=_world.Fixtures.First(f=>f.Id==request.Game);
        return $"{CharacterName(request.Reader)}   /   {OverviewDate(match.Date)}   ·   "+
            $"{_world.Clubs[match.HomeClubId].Name} — {_world.Clubs[match.AwayClubId].Name}";
    }

    private void BuildPersonalLetter(VBoxContainer page,PersonalCareer career)
    {
        var today=_world.CurrentDate;
        var last=career.LettersHome?.LastOrDefault();
        if(career.CanAnswer(today) && last!=null)
        {
            var pending=last.Request;
            var late=last.State==AccountStep.Missed;
            BoldLabel(page,LetterSource(pending),19,Burgundy).Name="account-reader";
            var until=LongDate(late?DateOnly.FromDayNumber(Math.Min(DateOnly.MaxValue.DayNumber,pending.Due.DayNumber+7)):pending.Due);
            OverviewLabel(page,late ? BiographyText(
                $"They waited in vain. A late reply by {until} can restore some trust. The missed deadline stays on record.",
                $"Вы подвели собеседника. Ответ до {until} вернёт часть доверия. Запись об опоздании останется.")
                : pending.Due==today ? BiographyText(
                    "Due today. Two hours are already set aside for the reply. Only your reader sees this.",
                    "Сегодня последний день. На ответ уже выделено два часа. Рассказ получит только адресат.")
                : BiographyText($"Two hours reserved on {until}. Send earlier to free them. Only your reader sees this.",
                    $"На {until} отложено два часа. Отправьте раньше, чтобы освободить их. Рассказ получит только адресат."),17,Ink);
            var input=new LineEdit { Name="account-copy",MaxLength=PromisedAccount.Length,
                PlaceholderText=BiographyText("What do you remember from the stands?","Что вам запомнилось на трибуне?") };
            page.AddChild(input);
            var eligible=_simulator.CanWriteAccount(last);
            var send=RoomLink(page,late ? BiographyText("Reply late · 2 h","Ответить с опозданием · 2 ч")
                : BiographyText("Send a private account · 2 h","Отправить лично · 2 ч"),()=>RunCareerAction(()=>
                {
                    var sent=_simulator.SendPrivateAccount(last,input.Text);
                    return LetterStatus(sent.State.ToString())+" · "+CharacterName(pending.Reader);
                },"read-day"));
            send.Name="account-send";
            input.Text=last.Draft ?? "";
            send.Disabled=!eligible || !PromisedAccount.ValidCopy(input.Text.Trim());
            input.TextChanged+=value=>
            {
                if(!PromisedAccount.ValidDraft(value) || !ReferenceEquals(career,_world.Career) ||
                    career.LettersHome?.LastOrDefault()!=last || !career.IsPersonalMode || !career.CanAnswer(_world.CurrentDate))
                {
                    send.Disabled=true;
                    return;
                }
                last=_simulator.DraftPrivateAccount(last,value);
                send.Disabled=!eligible || !PromisedAccount.ValidCopy(value.Trim());
            };
            if(!eligible) OverviewLabel(page,BiographyText("Two free hours needed.","Нужны два свободных часа."),17,MutedInk);
            return;
        }
        if(last!=null && (last.Sent==today || last.Missed?.DayNumber+7==today.DayNumber))
        {
            var record=last.Entries(career).Last();
            RoomLink(page,LetterStatus(record.Description)+" · "+CharacterName(last.Request.Reader),
                ()=>OpenLifeSource(record.Id)).Name="account-history";
        }
        if(_simulator.AccountInvitation() is not { } request) return;
        var due=LongDate(request.Due);
        BoldLabel(page,LetterSource(request),19,Burgundy).Name="account-request";
        OverviewLabel(page,request.ReaderStamp.HasValue ? BiographyText(
            $"“We were both there. Can we compare notes before the next game?” Two hours on {due}. A missed promise costs trust.",
            $"«Мы оба были на трибуне. Сверим впечатления до следующей игры?» Два часа {due}. Срыв обещания повредит доверию.")
            : BiographyText(
            $"“I missed this one. Can you write to me before the next game?” Two hours on {due}. A missed promise costs trust.",
            $"«Меня там не было. Расскажешь до следующей игры?» Два часа {due}. Срыв обещания повредит доверию."),17,Ink);
        var row=Columns(page,10);
        void Answer(bool accept)=>RunCareerAction(()=>
            LetterStatus(_simulator.ReplyToAccountRequest(request,accept).State.ToString()),"read-day");
        var yes=RoomLink(row,BiographyText("Promise to write","Обещать написать"),()=>Answer(true));
        yes.Name="account-promise";
        yes.Disabled=_simulator.PersonalHoursBalance(request.Due)<PromisedAccount.Hours;
        RoomLink(row,BiographyText("Decline without penalty","Отказаться без последствий"),()=>Answer(false)).Name="account-pass";
        if(yes.Disabled) OverviewLabel(page,BiographyText("No time left that day.","В этот день не хватит времени."),17,Burgundy);
    }

    private string ExampleTitle(PracticeField field) => field switch
    {
        PracticeField.TicketArchive => BiographyText("Ticket register","Учёт билетов"),
        PracticeField.Reporter => BiographyText("Match reporting","Репортажи"),
        PracticeField.Illustrator => BiographyText("Accepted designs","Принятые эскизы"),
        _ => BiographyText("Workshop weeks","Недели в мастерской")
    };

    private string LessonLine(WorkSample work,CharacterId pupil) =>
        $"{ExampleTitle(work.Field)} · {OverviewDate(work.Day)}    /    {CharacterName(pupil)} → {LocalizedSkill(work.Skill)}";

    private void BuildPracticeRegister(VBoxContainer file,PersonalCareer career)
    {
        var samples=career.PracticeSamples().ToArray();
        if(samples.Length==0) return;
        var title=BiographyText("My work","Мои работы");
        var book=new FoldableContainer {Name="practice-register",Title=title,Folded=true};
        file.AddChild(book);
        var page=new VBoxContainer();
        book.AddChild(page);
        var lessons=career.Commitments.Where(c=>c.Kind==CareerCommitmentKind.Mentor && c.Subject.HasValue)
            .Select(c=>c.Subject.Value).ToHashSet();
        foreach(var rows in samples.GroupBy(x=>x.Field))
        {
            var work=rows.MaxBy(x=>x.Day);
            var count=rows.Count(x=>lessons.Contains(x.Source.Value));
            if(rows.Key==PracticeField.TicketArchive && !_world.Characters[career.CharacterId].Skills.Contains(CharacterSkill.Logistics))
                OverviewLabel(page,BiographyText("Learn logistics before teaching from your ticket register.",
                    "Чтобы учить других учёту билетов, освойте логистику."),17,Burgundy);
            BoldLabel(page,$"{ExampleTitle(rows.Key)}   /   {rows.Count()}",18,Burgundy).Name="practice-"+rows.Key;
            OverviewLabel(page,BiographyText(
                $"Latest {OverviewDate(work.Day)} · Passed on {count} · {LocalizedSkill(work.Skill)}",
                $"Последняя работа {OverviewDate(work.Day)} · Передано ученикам {count} · {LocalizedSkill(work.Skill)}"),17,Ink);
        }
        OverviewLabel(page,BiographyText("After stepping back, bring an example to a newcomer under Group and people. A workshop lesson needs two weeks of shifts in one group.",
            "Во время перерыва можно показать работу новичку в разделе «Группа и люди». Для занятия в мастерской нужны смены в двух разных неделях одной группы."),17,MutedInk);
    }

    private void BuildPortfolioLessons(VBoxContainer column,PersonalCareer career,Organization organization)
    {
        if(career.CurrentRetirement()?.OrganizationId!=organization.Id) return;
        var lessons=_simulator.PortfolioLessons(organization.Id);
        BoldLabel(column,BiographyText("Pass on a skill","Передать опыт"),20,Burgundy);
        // Only a private personal sheet can explain a missed promise. Other
        // learners remain available and no private words enter council minutes.
        var waiting = career.LettersHome?.AsEnumerable().Reverse().Where(l => l.Missed != null)
            .Select(l => l.Request.Reader).Distinct().Where(id => organization.Members.TryGetValue(id, out var role)
                && role is MembershipStatus.RegularMember or MembershipStatus.NewMember)
            .Select(id => _simulator.ContactAfterBreach(id))
            .FirstOrDefault(reply => reply != null && reply.Stance != ContactStance.Reconnected);
        if (waiting != null)
        {
            var reader = waiting.Conversation.Reader;
            BuildRepairOffer(column, reader, "mentor");
            if (lessons.Count == 0) return;
        }
        if(lessons.Count==0)
        {
            var line=career.PracticeSamples().Any(s=>s.Field==PracticeField.TicketArchive) &&
                !_world.Characters[career.CharacterId].Skills.Contains(CharacterSkill.Logistics)
                ? BiographyText("To teach from your ticket register, finish the logistics course in Work and match.",
                    "Чтобы провести занятие по учёту билетов, закончите курс логистики в разделе «Работа и матч».")
                : _simulator.PersonalFreeHours(_world.CurrentDate)<2
                ? BiographyText("Keep two hours free for a lesson.","Для занятия нужны два свободных часа.")
                : BiographyText("A newcomer you know can learn from a past report, a catalogued ticket, an accepted design or two weeks of shifts. Check My work under My path.",
                    "Знакомому новичку можно показать опубликованный репортаж, учёт билетов, принятый эскиз или работу за две недели в мастерской. См. «Мои работы» в разделе «Мой путь».");
            OverviewLabel(column,line,17,MutedInk);
            return;
        }
        var pick=new OptionButton {Name="practice-choice",FitToLongestItem=false,ClipText=true};
        column.AddChild(pick);
        foreach(var item in lessons) pick.AddItem($"{CharacterName(item.Pupil)}   /   {ExampleTitle(item.Work.Field)}");
        var source=OverviewLabel(column,"",17,Ink);
        source.Name="practice-result";
        void Preview()
        {
            var chosen=lessons[pick.Selected];
            source.Text=LessonLine(chosen.Work,chosen.Pupil)+BiographyText(
                ". Uses today's mentoring session. Your notes stay private.",
                ". Заменит сегодняшнее наставничество. Личные записи останутся у вас.");
            source.SetMeta("field",chosen.Work.Field.ToString());
            source.SetMeta("learner",chosen.Pupil.Value.ToString());
            source.SetMeta("skill",(int)chosen.Work.Skill);
        }
        pick.ItemSelected+=_=>Preview();
        Preview();
        RoomLink(column,BiographyText("Teach from this example · 2h","Провести занятие · 2 ч"),()=>RunCareerAction(()=>
        {
            var choice=lessons[pick.Selected];
            _simulator.TeachFromPortfolio(choice);
            return LessonLine(choice.Work,choice.Pupil);
        },"read-membership")).Name="practice-teach";
    }

    private string PersonalCoverName(PersonalCareer career, Character owner) =>
        career.CurrentDescription.PrivateNames is { Full.Length: > 0 } names && owner.Id == career.CharacterId
            ? names.ForReader(_russian) : CharacterName(owner.Id);

    private string AimTitle(CareerAim aim) => aim switch
    {
        CareerAim.Photography => BiographyText("Make a photo series","Снять серию с трибуны"),
        CareerAim.Collecting => BiographyText("Build a match collection","Собрать коллекцию матчей"),
        CareerAim.Community => BiographyText("Meet other volunteers","Познакомиться с волонтёрами"),
        CareerAim.LocalSport => BiographyText("Train with local supporters","Тренироваться с болельщиками"),
        CareerAim.Grounds => BiographyText("Visit a new ground","Побывать на новом стадионе"),
        CareerAim.Artwork => BiographyText("See my banner raised","Увидеть свой баннер на трибуне"),
        CareerAim.Press => BiographyText("Put out a fanzine","Выпустить фанзин"),
        CareerAim.Mentor => BiographyText("Teach a newcomer","Обучить новичка"),
        CareerAim.Archive => BiographyText("Keep the group's stories","Сохранить историю группы"),
        CareerAim.Specialist => BiographyText("Organise a reliable trip","Наладить выезды"),
        CareerAim.Home => BiographyText("Make ends meet at home","Наладить быт"),
        CareerAim.Return => BiographyText("Come back after a break","Вернуться после перерыва"),
        _ => BiographyText("Keep my options open","Пока без планов")
    };

    private string LeaseName(LivingArrangement room) => room == LivingArrangement.SharedRoom
        ? BiographyText("Shared room","Снять комнату вместе")
        : BiographyText("Close to work","Жить у работы");

    private string PersonalDirection(PersonalCareer c, CareerAim aim)
    {
        var person = c.CharacterId;
        switch (aim)
        {
            case CareerAim.Photography:
            case CareerAim.Collecting:
            case CareerAim.Community:
            case CareerAim.LocalSport:
                return InterestNote(c,aim);
            case CareerAim.Grounds:
                var count=_simulator.IndividualPassport(person).Grounds.Count;
                return BiographyText($"Grounds visited · {count}. Track new stamps and available tickets in your passport.",
                    $"Посещено стадионов · {count}. Новые штампы и доступные билеты ищите в паспорте.");
            case CareerAim.Artwork:
                var banners = _world.Banners.Where(b => b.CreatorId == person && b.CreatedOn >= c.StartedOn).ToArray();
                var raised = banners.Sum(b => b.Appearances.Count);
                return BiographyText($"Signed banners · {banners.Length}. Appearances · {raised}. Arrange the display with your group.",
                    $"Авторских баннеров · {banners.Length}. Показов · {raised}. Договоритесь о показе с группой.");
            case CareerAim.Press:
                var issues = _world.FanzineIssues.Where(i => i.EditorId == person && i.PublishedOn >= c.StartedOn).ToArray();
                if (issues.Length==0 && c.IsPersonalMode)
                {
                    var desk = _simulator.CareerOrganizations().FirstOrDefault(g =>
                        _simulator.PersonalDutyBlock(g.Id,CareerDutyKind.EditIssue)==null);
                    if (desk!=null)
                        return BiographyText($"Editing duty available today · {OrganizationName(desk.Id)}.",
                            $"Сегодня можно взять выпуск фанзина · {OrganizationName(desk.Id)}.");
                    var weeks = _simulator.CareerPractice().WorkshopWeeks;
                    var progress = PracticeTotal(weeks,PersonalPractice.WorkshopWeekTarget);
                    var ready = _world.Characters[person].Skills.Contains(CharacterSkill.CulturalWork)
                        || weeks>=PersonalPractice.WorkshopWeekTarget;
                    var note = ready ? BiographyText("Editorial experience confirmed.","Опыта для выпуска хватает.")
                        : BiographyText($"Workshop weeks · {progress}.",$"Недели в мастерской · {progress}.");
                    return note + BiographyText(" Editing for a group takes a voting role and free time.",
                        " Для выпуска от группы нужны право голоса и свободное время.");
                }
                if (issues.Length==0) return BiographyText("No signed issues yet.","Пока нет выпусков с подписью.");
                return BiographyText($"Signed issues · {issues.Length}. Last print run · {issues[^1].Copies} copies.",
                        $"Выпусков с подписью · {issues.Length}. Последний тираж · {issues[^1].Copies} экз.");
            case CareerAim.Mentor:
                var pupils = c.Commitments.Where(t => t.Kind is CareerCommitmentKind.Mentor or CareerCommitmentKind.ShareHistory
                    or CareerCommitmentKind.MatchDebrief or CareerCommitmentKind.Contribute).Select(t => t.Counterpart).Distinct().Count();
                return BiographyText($"Learners · {pupils}. Review a shared visit with a younger member.",
                    $"Учеников · {pupils}. Обсудите общий выезд с младшим участником.");
            case CareerAim.Archive:
                var pages = c.Keepsakes?.Count ?? 0;
                var stories = c.Commitments.Count(t => t.Kind == CareerCommitmentKind.ShareHistory);
                return BiographyText($"Passport notes · {pages}. Stories passed on · {stories}.",
                    $"Заметок в паспорте · {pages}. Переданных историй · {stories}.");
            case CareerAim.Specialist:
                var organized = (c.Duties ?? []).Where(d => d.Kind == CareerDutyKind.ArrangeTravel).Select(d => d.Subject).ToHashSet();
                var trips = _world.MatchdayPlans.Count(p => organized.Contains(p.Id.Value) && p.Outcome is {Attendance: > 0});
                return BiographyText($"Delivered with passengers · {trips}. Three trips arranged on separate days for one group save an hour on the next booking.",
                    $"Поездок с пассажирами · {trips}. После трёх выездов одной группы с бронями в разные дни следующая бронь займёт на час меньше.");
            case CareerAim.Home:
                if (_simulator.PreviewHousehold() is not { } forecast)
                    return BiographyText("The first weekly bill follows the opening month.","Первый счёт придёт после льготного месяца.");
                return forecast.Shortfall > 0
                    ? BiographyText($"Short by {Money(forecast.Shortfall)} on {MatchDate(forecast.Due)}. Check the weekly schedule.",
                        $"К {MatchDate(forecast.Due)} не хватает {Money(forecast.Shortfall)} Сверьтесь с графиком работы.")
                    : BiographyText($"After the next bill · {Money(forecast.Remaining)}. Family support · {c.FamilySupport}.",
                        $"После следующего счёта · {Money(forecast.Remaining)} Поддержка семьи · {c.FamilySupport}.");
            case CareerAim.Return:
                if (c.IsRetired && _simulator.PersonalReturnAvailableOn() is { } date)
                    return BiographyText($"You can return from {MatchDate(date)}. The office stays with its holder.",
                        $"Можно вернуться с {MatchDate(date)}. Должность остаётся у преемника.");
                return c.Commitments.LastOrDefault(k => k.Kind == CareerCommitmentKind.ReturnToActivity) is { } back
                    ? BiographyText($"Back in the group since {LongDate(back.On)}.",$"Снова в деле с {LongDate(back.On)}.")
                    : BiographyText("A voluntary break leaves the door open to a return.","После добровольной паузы можно вернуться в актив.");
            default:
                return "";
        }
    }

    private void BuildPersonalDirection(VBoxContainer file, PersonalCareer c,List<StoryEntry> visible)
    {
        var last = c.Aims?.LastOrDefault();
        var current = last?.Aim ?? CareerAim.None;
        var line = new HBoxContainer { Name = "career-direction" };
        file.AddChild(line);
        var picker = new OptionButton { Name = "career-direction-picker", FitToLongestItem = false, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        line.AddChild(picker);
        foreach (var aim in Enum.GetValues<CareerAim>()) picker.AddItem(AimTitle(aim),(int)aim);
        picker.Select((int)current);
        var accept = RoomLink(line,BiographyText("Note down","Записать"),() => RunCareerAction(() =>
        {
            var selected = (CareerAim)picker.GetSelectedId();
            _simulator.SetPersonalAim(selected);
            _storySelection = c.Aims[^1].Record;
            _storyFilter = StoryKind.Life;
            return AimTitle(selected);
        },"career-direction-picker"));
        accept.Name = "career-direction-save";
        var note = OverviewLabel(file,"",17,Ink);
        note.Name = "career-direction-note";
        // Previewing a direction must not edit the diary, accept work, enrol the
        // supporter or consent to office. Use the same journal links as the rail.
        var next = new HFlowContainer { Name = "career-direction-actions" };
        file.AddChild(next);
        string destination = null;
        var visit = RoomLink(next, "", () => ReadPaper(_journalDesk, destination));
        visit.Name = "career-direction-visit";
        visit.TooltipText = visit.AccessibilityDescription = BiographyText(
            "Open the page without recording a goal or accepting any duties.",
            "Открыть страницу без записи цели и принятия поручений.");
        if (_careerGroup is { } group && _simulator.PreviewOfficeReply(group) is { } reply)
        {
            var office = RoomLink(next, reply.Decline
                ? BiographyText("Consider or decline a nomination", "Условия выдвижения и отказ")
                : BiographyText("Nomination declined · review", "Выдвижение отклонено · пересмотреть"),
                () => ReadPaper(_journalDesk, "membership"));
            office.Name = "career-office-review";
            office.TooltipText = office.AccessibilityDescription = OrganizationName(group);
        }
        void Preview()
        {
            var aim = (CareerAim)picker.GetSelectedId();
            accept.Disabled = current == aim || last?.On == _world.CurrentDate;
            note.Text = aim == CareerAim.None
                ? BiographyText("You choose which matches to attend and whether to join a group.",
                    "Вы сами решаете, на какие матчи ходить и вступать ли в группу.")
                : PersonalDirection(c,aim);
            destination = aim switch
            {
                CareerAim.Archive or CareerAim.Collecting or CareerAim.Photography or CareerAim.Grounds => "travel-book",
                CareerAim.Mentor or CareerAim.Return => "membership",
                CareerAim.LocalSport => "sport",
                CareerAim.Specialist or CareerAim.Artwork or CareerAim.Press =>
                    _journalDesk.Pages.ContainsKey("duties") ? "duties" : "membership",
                _ => "day"
            };
            var target = _journalDesk.Pages[destination].Button;
            visit.Text = BiographyText("Open · ", "Перейти · ") + target.Text;
            visit.SetMeta("page", destination);
            visit.Visible = target.Visible;
            picker.TooltipText = picker.GetItemText(picker.Selected);
            picker.AccessibilityName = BiographyText("Personal goal · ", "Личная цель · ") + picker.TooltipText;
            if (current != aim)
                note.Text = BiographyText("Preview · ", "Предпросмотр · ") + note.Text;
            if (current != aim && last?.On == _world.CurrentDate)
                note.Text += BiographyText(" You can change your plan tomorrow."," Сменить план можно завтра.");
            note.Visible = note.Text.Length > 0;
        }
        picker.ItemSelected += _ => Preview();
        Preview();
        PersonalInterests(file,c,picker);
        if (_simulator.StoryProject() is {Personal:true} arc) SeasonDesk(file,arc);
        BuildAlbumProject(file);
        var r = c.Recognition(_world);
        var title = BiographyText($"Recognition · {r.Total}    /    What people remember",
            $"Известность · {r.Total}    /    Чем запомнились");
        var fold = new FoldableContainer { Name = "career-recognition", Title = title, Folded = true };
        file.AddChild(fold);
        var detail = new VBoxContainer { Name = "career-recognition-notes" };
        fold.AddChild(detail);
        bool prepared=false;
        void Prepare()
        {
            if (prepared || fold.Folded || !detail.IsVisibleInTree()) return;
            prepared=true;
            BuildRecognitionSources(detail,c,visible);
        }
        detail.VisibilityChanged+=Prepare;
        fold.FoldingChanged+=_=>Prepare();
        var trusted = _world.Relationships.Count(t => t.IsKnown && t.To == c.CharacterId && t.Trust >= 30);
        var offices = _world.Organizations.Values.Where(g => g.LeaderId == c.CharacterId).Select(g => OrganizationName(g.Id)).ToArray();
        var balloted = (c.Duties ?? []).Count(d => d.Kind == CareerDutyKind.CouncilBallot);
        var help = _world.CommunityEvents.Count(e => e.Outcome is { Result: CommunityEventResult.Completed } outcome &&
            outcome.Date >= c.StartedOn && outcome.Participants.Contains(c.CharacterId));
        OverviewLabel(detail,BiographyText(
            $"Home {r.Home} · Away {r.Away} · Volunteer work {r.Workshop} · Press {r.Press}\nTravel planning {r.Journeys} · Motions {r.Assembly} · Teaching {r.Teaching} · Legacy {r.Legacy}",
            $"Дома {r.Home} · На выезде {r.Away} · Волонтёрство {r.Workshop} · Фанзины {r.Press}\nБрони {r.Journeys} · Инициативы {r.Assembly} · Обучение {r.Teaching} · Наследие {r.Legacy}"),17,Ink);
        OverviewLabel(detail,BiographyText(
            "Each field earns up to ten a year. Earlier work counts half, then a quarter. A record of service remains.",
            "В каждом деле можно набрать до десяти за год. Через год вес падает вдвое, ещё через год — вчетверо. Стаж остаётся."),16,MutedInk);
        PrintLine(detail,BiographyText("Trusted by","Вам доверяют"),trusted.ToString());
        PrintLine(detail,BiographyText("Gatherings attended","Встречи группы"),help.ToString());
        PrintLine(detail,BiographyText("Council votes cast","Голосований в совете"),balloted.ToString());
        OverviewLabel(detail,offices.Length == 0 ? BiographyText("No leadership office.","Руководящих должностей нет.")
            : BiographyText("Leads · ","Возглавляете · ") + string.Join(", ",offices),18,Burgundy).Name = "career-office-fact";
    }

    private string MoveTitle(HouseholdMove move) =>
        BiographyText("Move · ","Переезд · ")+AtlasCityLabel(_world.Cities[move.From].Name)
            +" → "+AtlasCityLabel(_world.Cities[move.To].Name);

    private void ResidenceOptions(VBoxContainer page,PersonalCareer career,HouseholdForecast budget)
    {
        var coast=HouseholdMove.CoastRoute(_world,career);
        if (!career.IsPersonalMode || (!coast && !HouseholdMove.Corridor(_world,career))) return;
        var last=career.Moves?.LastOrDefault();
        if (last!=null)
            RoomLink(page,MoveTitle(last)+"   /   "+OverviewDate(last.On),
                ()=>OpenLifeSource(last.Record)).Name="move-source";
        var offer=_simulator.PreviewHouseholdMove();
        if (offer==null)
        {
            if (coast)
            {
                if (last?.To==PrintResidency.Port)
                {
                    var end=career.Leases.Single(l=>l.Record==last.Lease).End;
                    OverviewLabel(page,BiographyText($"Return to Moscow from {LongDate(end)} with a family visit in the past four weeks.",
                        $"Вернуться в Москву можно с {LongDate(end)}, если за последние четыре недели вы навестили близких."),17,MutedInk);
                }
                else
                    OverviewLabel(page,BiographyText("Northport · attend a new away exchange there, then sign for a shared room. Move during the lease within 90 days of the game while the club exchange and simplified entry are active.",
                        "Нортпорт · после нового выезда на обмен снимите комнату с соседями. На переезд даётся 90 дней с матча. Нужны действующая аренда, обмен клубов и упрощённый въезд."),17,MutedInk);
                return;
            }
            if (last?.To==DepotPlacement.Destination)
            {
                var through=career.Leases.Last(l=>l.Kind==LivingArrangement.NearWork).End;
                var copy=through>_world.CurrentDate
                    ? BiographyText($"From {MatchDate(through)} you can move back after a family visit.",
                        $"С {MatchDate(through)} можно вернуться после встречи с близкими.")
                    : BiographyText("Visit family to arrange a move back within four weeks.",
                        "Чтобы вернуться, навестите близких. На переезд будет четыре недели.");
                OverviewLabel(page,copy,17,MutedInk);
            }
            else if (career.Leases?.LastOrDefault() is {Kind:LivingArrangement.NearWork} room && room.End>_world.CurrentDate)
                OverviewLabel(page,BiographyText("To move, wait for the lease to start and attend a home game within 90 days before moving.",
                    "Для переезда нужен действующий договор и посещение домашнего матча за последние 90 дней."),17,MutedInk);
            return;
        }
        var body=new FoldableContainer { Name="move-terms",Folded=true,Title=MoveTitle(offer) };
        page.AddChild(body);
        var terms=new VBoxContainer();
        body.AddChild(terms);
        var town=offer.To==DepotPlacement.Origin;
        OverviewLabel(terms,coast
            ? offer.To==PrintResidency.Port
                ? BiographyText("Work at the Northport print table instead of attending Moscow sessions. Your club and citizenships stay the same.",
                    "Вместо московских встреч откроется печатный стол Нортпорта. Клуб и гражданства сохранятся.")
                : BiographyText("Rejoin Moscow sessions. Your Northport contacts, club and citizenships stay with you.",
                    "Снова откроются встречи в Москве. Знакомства в Нортпорте, клуб и гражданства сохранятся.")
            : town
            ? BiographyText("Return to the depot town. You can help found a branch again. Moscow meetings will be out of reach.",
                "Снова можно участвовать в открытии отделения в Калиновке. Встречи в Москве станут недоступны.")
            : BiographyText("Attend Moscow sessions. You will no longer count as a local founder in Kalinovka. Your club stays the same.",
                "Откроются встречи в Москве. Вы больше не сможете стать учредителем отделения в Калиновке. Клуб останется прежним."),
            18,Ink).Name="move-impact";
        var left=_world.PersonalBalance(career.CharacterId)-offer.Price;
        PrintLine(terms,BiographyText("Fare · 4 hours","Проезд · 4 часа"),Money(offer.Price));
        PrintLine(terms,BiographyText("Personal funds left","Останется на личном счёте"),Money(left));
        var forecast=budget.Remaining-offer.Price;
        PrintLine(terms,BiographyText($"After moving and the {MatchDate(budget.Due)} bill",
            $"После переезда и счёта за {MatchDate(budget.Due)}"),Money(forecast),forecast<0 ? Burgundy : Ink);
        var blocked=_simulator.MoveUnavailable(offer);
        var action=RoomLink(terms,BiographyText("Move today","Переехать сегодня"),()=>RunCareerAction(()=>
        {
            var moved=_simulator.MoveHousehold(offer);
            _storySelection=moved.Record;
            _storyFilter=StoryKind.Life;
            return MoveTitle(moved);
        },"move-source"));
        action.Name="move-today";
        action.Disabled=blocked!=null;
        if (blocked!=null)
            OverviewLabel(terms,blocked switch
            {
                MovingBlock.Time=>BiographyText("You need four free hours.","Нужны четыре свободных часа."),
                MovingBlock.Funds=>BiographyText("The fare exceeds your savings.","На проезд не хватает личных средств."),
                MovingBlock.Office=>BiographyText("Hand over local leadership before moving.","Перед переездом передайте руководство местной группой."),
                _=>BiographyText("Review the current terms.","Проверьте условия переезда.")
            },17,Burgundy);
    }

    private void BuildLeaseOptions(VBoxContainer page,PersonalCareer c,HouseholdForecast budget)
    {
        if (c.FirstHouseholdBill is not { } first || first > _world.CurrentDate) return;
        var signed = c.Leases?.LastOrDefault();
        if (signed != null && signed.End > _world.CurrentDate)
        {
            var effect = signed.Kind == LivingArrangement.SharedRoom
                ? BiographyText("−5 per week · −1 h per shift","−5 в неделю · −1 ч в день смены")
                : BiographyText("+7 per week · +1 h per shift","+7 в неделю · +1 ч в день смены");
            OverviewLabel(page,$"{LeaseName(signed.Kind)}   /   {MatchDate(signed.First)} — {MatchDate(signed.End.AddDays(-1))}\n{effect}",
                18,Burgundy).Name = "career-lease-receipt";
            if (signed.End > budget.Due) return;
        }
        var fold = new FoldableContainer { Name = "career-lease", Folded = true,
            Title = BiographyText("Housing for the next 13 weeks","Жильё на следующие 13 недель") };
        page.AddChild(fold);
        var contents = new VBoxContainer();
        fold.AddChild(contents);
        OverviewLabel(contents,BiographyText("Keep your current terms or commit for 13 weeks from Monday. Only workdays change.",
            "Можно оставить всё как есть или заключить договор с понедельника на 13 недель. Время меняется только в дни смен."),17,Ink);
        foreach (var kind in Enum.GetValues<LivingArrangement>())
        {
            var offer = _simulator.PreviewLease(kind);
            var wording = kind == LivingArrangement.SharedRoom
                ? BiographyText("−5 a week, lose 1 h","−5 в неделю, на час меньше")
                : BiographyText("+7 a week, gain 1 h","+7 в неделю, на час больше");
            var button = RoomLink(contents,LeaseName(kind) + "   /   " + wording,() => RunCareerAction(() =>
            {
                _simulator.SignLease(kind);
                _storySelection = c.Leases[^1].Record;
                _storyFilter = StoryKind.Life;
                return LeaseName(kind);
            },"career-lease-receipt"));
            button.Name = "career-lease-" + kind;
            button.Disabled = offer.Block != null;
            var forecast = budget.Remaining - offer.Delta;
            var detail = offer.ConflictDay is { } day
                ? BiographyText($"Would disrupt travel on {MatchDate(day)}.",$"Помешает поездке {MatchDate(day)}.")
                : BiographyText($"After Monday's bill · {Money(forecast)}",$"После счёта в понедельник · {Money(forecast)}");
            OverviewLabel(contents,detail,17,button.Disabled || forecast < 0 ? Burgundy : MutedInk);
        }
    }
}
