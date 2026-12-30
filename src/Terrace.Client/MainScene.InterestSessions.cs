using Godot;
using System;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private string ConversationSubject(CareerAim aim) => aim switch
    {
        CareerAim.Community=>BiographyText("Volunteer shifts","Волонтёрские смены"),
        CareerAim.Artwork=>BiographyText("Two commissioned designs","Два принятых эскиза"),
        CareerAim.Collecting=>BiographyText("Two matches in the collection","Два матча в коллекции"),
        CareerAim.Photography=>BiographyText("Contact sheets","Фотопробы"),
        CareerAim.Press=>BiographyText("The last two issues","Два выпуска прессы"),
        CareerAim.LocalSport=>BiographyText("Training notes","Дневник тренировок"),
        _=>AimTitle(aim)
    };

    private string InterestNote(PersonalCareer career,CareerAim field)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var plan=career.Aims?.LastOrDefault();
        if (plan?.Aim==field && career.InterestSessions?.Find(s=>s.Plan==plan.Record) is { } finished)
            return T("Met on ","Встреча состоялась · ")+LongDate(finished.Day);
        var used=(career.InterestSessions??[]).SelectMany(s=>new[]{s.Work.First.Source,s.Work.Latest.Source}).ToHashSet();
        var work=career.InterestExamples().Where(s=>s.Aim==field && !used.Contains(s.Source)).ToArray();
        if (work.Length==0) return field switch
        {
            CareerAim.Collecting=>T("Two matches, two different days. Collect a programme or write about a paid visit.",
                "Два матча в разные дни. Найдите программку или запишите визит по оплаченному билету."),
            CareerAim.Photography=>T("Develop photographs from two displays you saw at the ground.",
                "Проявите кадры с двух матчей, на которых вы видели перформанс."),
            CareerAim.Community=>T("Volunteer on two different days. Your shifts can lead to a local introduction.",
                "Выйдите на две волонтёрские смены в разные дни. Потом можно договориться о встрече."),
            _=>T("Complete two sports sessions on separate days at the municipal court.",
                "Сходите на две тренировки на городской площадке в разные дни.")
        };
        var recent=work.Max(s=>s.Day);
        if (_world.CurrentDate.DayNumber-recent.DayNumber>InterestSession.FreshDays)
            return T("Bring a recent example. The last one is over six weeks old.",
                     "Нужен свежий пример. С последнего прошло больше шести недель.");
        if (PersonalCareer.PairFor(field,_world.CurrentDate,work,[])!=null)
            return T("Two examples ready. A private meeting takes two hours.",
                "Оба примера готовы. Для личной встречи нужны два часа.");
        if (work.Length>1 && work.Select(s=>s.Subject).Distinct().Count()==1 && field==CareerAim.Collecting)
            return T("Both items are from the same match. Add a different fixture on another day.",
                "Материалы относятся к одному матчу. Добавьте другой матч в другой день.");
        if (work.Select(s=>s.Subject).Distinct().Count()<2 || work.Select(s=>s.Day).Distinct().Count()<2)
            return T("One example so far. Add a different one on another day.",
                     "Первый пример уже есть. Добавьте второй в другой день.");
        return T("The second example is in. Ask about a meeting tomorrow.",
            "Второй пример записан. Вернитесь за приглашением завтра.");
    }

    private void OpenInterestSource(InterestExample source)
    {
        if (source.Aim==CareerAim.Photography)
        {
            SelectReporter(_world.Career);
            _pressFixture=new FixtureId(source.Subject);
            ReadPaper(_journalDesk,"reporting");
            return;
        }
        OpenLifeSource(source.Source,StoryKind.All);
    }

    private void InterestLinks(Container host,InterestSession session)
    {
        var row=Columns(host,6);
        foreach (var (work,id) in new[]{(session.Work.First,"first"),(session.Work.Latest,"latest")})
            RoomLink(row,LongDate(work.Day),()=>OpenInterestSource(work)).Name="interest-"+id;
    }

    private void PersonalInterests(VBoxContainer file,PersonalCareer career,OptionButton picker)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var last=career.Aims?.LastOrDefault();
        var suggestion=_simulator.NextDirection();
        if (suggestion!=null)
        {
            var reason=suggestion.Reason switch
            {
                DirectionReason.Break=>T("After stepping back","После ухода с должности"),
                DirectionReason.Completion=>T("After the meeting","После встречи"),
                DirectionReason.Move=>T("After moving","После переезда"),
                _=>T("From your recent work","По последним занятиям")
            };
            var explore=RoomLink(file,reason+"   /   "+AimTitle(suggestion.Aim),()=>
            {
                picker.Select((int)suggestion.Aim);
                picker.EmitSignal(OptionButton.SignalName.ItemSelected,picker.Selected);
                picker.GrabFocus();
            });
            explore.Name="interest-suggestion";
            explore.SetMeta("source",suggestion.Source.Value.ToString("D"));
            explore.SetMeta("field",suggestion.Aim.ToString());
        }
        if (last==null || !InterestSession.Related(last.Aim)) return;
        var active=new VBoxContainer {Name="interest-current"};
        file.AddChild(active);
        file=active;
        picker.ItemSelected+=_=>active.Visible=(CareerAim)picker.GetSelectedId()==last.Aim;
        if (career.InterestSessions?.Find(s=>s.Plan==last.Record) is { } past)
        {
            RoomLink(file,T("Open meeting notes","Запись о встрече"),
                ()=>OpenLifeSource(past.Meeting,StoryKind.Groups)).Name="interest-history";
            return;
        }
        if (_simulator.InterestWork(last.Aim) is not { } pair)
        {
            if (last.Aim!=CareerAim.Collecting || !career.IsPersonalMode) return;
            var ticket=_simulator.CollectionLead();
            if ((ticket?.Fixture ?? _simulator.GroupAlbumLead()?.FixtureId) is { } fixture)
            {
                var stamp=_world.PassportStamps.Single(s=>s.CharacterId==career.CharacterId && s.FixtureId==fixture);
                if (ticket==null)
                    OverviewLabel(file,T("You entered with the group. You can record the visit, but there is no separate ticket to sell.",
                        "Вы вошли с группой. Визит можно записать, отдельного билета для продажи нет."),17,Ink);
                var action=ticket==null ? T("Group visit note · 1 h","Запись о группе · 1 ч")
                    : T("Add ticket note · 1 h","Запись о билете · 1 ч");
                var title=MatchDate(stamp.Date)+" · "+stamp.Ground+"   /   "+action;
                var open=RoomLink(file,title,()=>OpenTicketNotebook(fixture));
                open.Name="interest-ticket";
                open.SetMeta("group_visit",ticket==null);
                open.SetMeta("fixture_id",fixture.Value.ToString());
                open.TooltipText=open.AccessibilityDescription=T("Check the visit. Only filing a note costs time.",
                    "Проверьте визит. Час спишется при добавлении записи.");
            }
            return;
        }
        var who=_simulator.InterestInvitations();
        if (who.Count==0)
        {
            var reason=career.InterestSessions?.LastOrDefault(s=>s.Field==last.Aim) is { } earlier &&
                _world.CurrentDate.DayNumber-earlier.Day.DayNumber<InterestSession.DaysBetween
                ? T("Next conversation from ","Следующая встреча с ")+LongDate(earlier.Day.AddDays(InterestSession.DaysBetween))
                : career.InterestSessions?.Any(s=>s.Day==_world.CurrentDate)==true
                    ? T("One conversation a day. Try tomorrow.","Сегодня встреча уже была. Вернитесь завтра.")
                : _simulator.PersonalFreeHours(_world.CurrentDate)<InterestSession.Hours
                    ? T("Keep two hours free for the meeting.","Освободите два часа для встречи.")
                    : T("Nobody local is free to meet about this today.","В городе сегодня нет свободного собеседника по этой теме.");
            OverviewLabel(file,reason,17,Burgundy).Name="interest-unavailable";
            return;
        }
        var peers=new OptionButton{Name="interest-peer",FitToLongestItem=false,ClipText=true};
        file.AddChild(peers);
        foreach (var offer in who)
            peers.AddItem(CharacterName(offer.Session.Contact)+"   /   "+OrganizationName(offer.Session.Circle));
        peers.Select(0);
        var meet=RoomLink(file,ConversationSubject(last.Aim)+T("   ·   Meet for 2 h","   ·   Встретиться на 2 ч"),
            ()=>RunCareerAction(()=>
            {
                var response=_simulator.MeetThroughInterest(who[peers.Selected]);
                _storySelection=response.Meeting;
                _storyFilter=StoryKind.Groups;
                return ConversationSubject(response.Field)+"   /   "+CharacterName(response.Contact);
            },"interest-history"));
        meet.Name="interest-meet";
        meet.TooltipText=LongDate(pair.First.Day)+"   /   "+LongDate(pair.Latest.Day);
        meet.SetMeta("first",pair.First.Source.Value.ToString("D"));
        meet.SetMeta("latest",pair.Latest.Source.Value.ToString("D"));
    }
}
