using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private bool _hallCircuit;
    private CourtClass? _meetDiscipline;

    private string MeetName(MeetTier tier) => tier switch
    {
        MeetTier.City => BiographyText("City open", "Открытый кубок города"),
        MeetTier.Regional => BiographyText("Regional cup", "Кубок региона"),
        MeetTier.National => BiographyText("National cup", "Кубок страны"),
        _ => BiographyText("International open", "Международный кубок")
    };

    private string MeetCity(VenueId site) => AtlasCityLabel(_world.Cities[_world.Venues[site].CityId].Name);

    private void SelectMeet(CourtClass? sport = null, DateOnly? day = null)
    {
        SelectCourtPage(false,day,hall:true);
        _hallCircuit = true;
        _meetDiscipline = sport;
    }

    private void BuildMeetCalendar(Container page, PersonalCareer career)
    {
        var today = _world.CurrentDate;
        var rows = Columns(page,10);
        var book = DocumentSurface(rows,"document",Sheet,1,16,12);
        var detail = DocumentSurface(rows,"fanzine",Newsprint,1.35f,16,12);
        CareerKicker(book,BiographyText("SPORT   /   INVITATIONS","СПОРТ   /   ПРИГЛАШЕНИЯ"),Burgundy);
        SeasonLink(book,BiographyText("Back to classes","Вернуться к занятиям"),"meet-return",() =>
        {
            SelectCourtPage(false,hall:true);
            ReadPaper(_journalDesk,"sport");
            FocusCareer("sport-circuit");
        });
        var history = career.Sport;
        var invites = _simulator.HallInvitations();
        var last = history.LastOrDefault();
        var held = last is { Result: null, Meet: not null } ? last : null;
        var chosen = invites.FirstOrDefault(o => o.Slot.Day == _courtSelection && o.Slot.Class == _meetDiscipline)
            ?? invites.FirstOrDefault(o => o.Slot.Day == held?.Day && o.Slot.Class == held.Meet.Sport)
            ?? invites.FirstOrDefault(o => o.Block == null) ?? invites.FirstOrDefault();
        if (chosen != null) CityTrainingLink(book,chosen.Slot.Day);
        foreach (var offer in invites)
        {
            var slot = offer.Slot;
            var id = $"meet-date-{slot.Class}-{slot.Day:yyyyMMdd}";
            var button = RoomLink(book,$"{slot.Day:dd.MM}   /   {CourtTitle(slot.Class)} · {MeetName(slot.Meet.Tier)}",() =>
            {
                SelectMeet(slot.Class,slot.Day);
                ReadPaper(_journalDesk,"sport");
                FocusCareer(id);
            },arrow:false);
            button.Name = id;
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            button.ToggleMode = true;
            button.SetPressedNoSignal(offer == chosen);
            StyleIndexEntry(button);
        }
        Rule(book,Ink,2);
        PrintLine(book,BiographyText("Personal funds","Личные средства"),Money(_world.PersonalBalance(career.CharacterId)));
        foreach (var proof in history.Where(s => s.Assessment?.Decision == AssessmentResult.Qualified)
                     .GroupBy(s => s.Hall.Sport).Select(g => g.Last()))
        {
            var expired = today.DayNumber - proof.Day.DayNumber > HallInvitation.ValidDays;
            var mark = expired ? BiographyText(" · expired"," · срок истёк") : "";
            SeasonLink(book,CourtTitle(proof.Hall.Sport)+"   /   "+OverviewDate(proof.Day)+mark,
                "meet-proof-"+proof.Hall.Sport,() => OpenLifeSource(proof.Record.Value));
        }
        OverviewLabel(book,BiographyText(
            "Certificates and results last 365 days. Complete the city open to enter the regional cup. Finish in the top three at each next stage to advance.",
            "Свидетельство и результат действуют 365 дней. После городского кубка откроется региональный. Дальше проходят призёры каждой ступени."),17,Ink);
        foreach (var session in history.Where(s => s.Meet != null && s.Record != null).TakeLast(4).Reverse())
        {
            string rank = session.Placement != null ? " · №"+session.Placement.Place() : " · "+CourtDecision(session.Result);
            SeasonLink(book,$"{session.Day:dd.MM.yy}   /   {MeetName(session.Meet.Tier)}{rank}",
                $"meet-result-{session.Day:yyyyMMdd}",() => OpenLifeSource(session.Record.Value));
        }
        if (chosen == null)
        {
            EditorialLabel(detail,BiographyText("No invitation in the next 14 days","В ближайшие две недели приглашений нет"),25,Ink);
            foreach (var tier in Enum.GetValues<MeetTier>())
            {
                var next = Enumerable.Range(0,28).Where(i => today.DayNumber + i <= DateOnly.MaxValue.DayNumber)
                    .Select(today.AddDays).FirstOrDefault(d => d.DayOfWeek == DayOfWeek.Saturday && HallInvitation.TierOn(d) == tier);
                if (next != default) PrintLine(detail,MeetName(tier),MatchDate(next));
            }
            OverviewLabel(detail,BiographyText("Dates are provisional. A current certificate, a qualifying result and an available host are required.",
                "Это календарь отбора. Для приглашения нужны действующее свидетельство, результат отбора и принимающая площадка."),18,Burgundy);
            return;
        }
        var game = chosen.Slot;
        var invitation = game.Meet;
        var current = history.FindLast(s => s.Meet?.Sport == game.Class && s.Day == game.Day);
        var cite = current?.Meet ?? invitation;
        var price = current?.Rate ?? chosen.Rate;
        var surface = _world.Venues[cite.Host];
        MemberPrint(detail,"meet-host",StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(cite.Host.Value)),
            $"{MatchDate(game.Day)}   /   {MeetCity(cite.Host)}",MeetName(cite.Tier),132,30);
        PrintLine(detail,CourtTitle(game.Class)+"   /   18+",surface.Name);
        if (cite.Practice > 0) PrintLine(detail,BiographyText("Returning at this level","Опыт на этой ступени"),
            BiographyText($"+{cite.Practice} points",$"+{cite.Practice} к оценке"));
        var entered = current is { Result:null or CourtResult.Completed } ? 1 : 0;
        PrintLine(detail,BiographyText("Referee / places left","Судья / свободно мест"),
            $"{game.Instructor.Badge}   /   {game.Places-game.Taken-entered} · {game.Places}");
        PrintLine(detail,BiographyText("Entry / travel","Взнос / дорога"),Money(cite.Entry(price))+" + "+Money(cite.Fare));
        PrintLine(detail,BiographyText("Total / time","Всего / время"),Money(cite.Entry(price)+cite.Fare)
            + BiographyText($"   /   {game.Hours} h",$"   /   {game.Hours} ч"),Burgundy);
        if (cite.LeadDays > 0) PrintLine(detail,cite.Permit ? BiographyText("Permit by","Разрешение до")
            : BiographyText("Register by","Подать заявку до"),OverviewDate(game.Day.AddDays(-cite.LeadDays)));
        if (current != null) ReadMeet(detail,current,true);
        if (current is { Result:null })
        {
            CourtWithdrawalTerms(detail,current);
            SeasonLink(detail,BiographyText("Withdraw without charge","Отозвать заявку бесплатно"),"meet-withdraw",() =>
                RunCareerAction(() => CourtDecision(_simulator.WithdrawFromCourt(current.Reservation).Result),"meet-return"));
        }
        else if (current == null && chosen.Block is { } block)
        {
            OverviewLabel(detail,CourtBlockText(block),18,Burgundy).Name = "meet-block";
        }
        else if (current == null)
        {
            OverviewLabel(detail,BiographyText("Four entries. Judges award points. A seeded draw breaks ties. Pay on attendance. Withdraw free before the date.",
                "Четыре участника. Считаются судейские баллы. При равенстве — жребий. Оплата на месте. До начала дня можно отказаться бесплатно."),17,Ink);
            if (cite.Tier == MeetTier.International) OverviewLabel(detail,BiographyText(
                "Entry rules are checked again on the day. If passage closes there is no charge.",
                "Правила въезда проверят повторно в день турнира. Если въезд закрыт, оплату не спишут."),17,Burgundy);
            var agree = RoomLink(detail,"",() => { },arrow:false);
            agree.Name = "meet-consent";
            agree.ToggleMode = true;
            var enter = SeasonLink(detail,game.Day == today ? BiographyText("Enter and pay","Участвовать и оплатить")
                : BiographyText("Accept invitation","Принять приглашение"),"meet-enter",() =>
            {
                SelectMeet(game.Class,game.Day);
                RunCareerAction(() => CourtNotice(_simulator.RegisterForCourt(chosen,agree.ButtonPressed)),"meet-return");
            });
            void Consent(bool yes)
            {
                agree.Text = (yes ? "[×]   " : "[  ]   ") + BiographyText("I accept the tournament rules","Принимаю правила турнира");
                enter.Disabled = !yes;
            }
            Consent(false);
            agree.Toggled += Consent;
        }
        SeasonLink(detail,BiographyText("Qualification record","Основание допуска"),"meet-source",() => OpenLifeSource(cite.Source));
    }

    private void ReadMeet(Container page,CourtSession session,bool result)
    {
        var meet = session.Meet;
        var status = result && session.Placement is { } placement
            ? BiographyText($"Place {placement.Place()} of 4",$"Место {placement.Place()} из 4")
            : CourtDecision(result ? session.Result : null);
        PrintLine(page,MeetName(meet.Tier),status,Burgundy).Name = "meet-status";
        if (!result || session.Placement is not { } places) return;
        var teams = new[] { BiographyText("You","Вы"),BiographyText("Red","Красные"),
            BiographyText("Blue","Синие"),BiographyText("Green","Зелёные") };
        int[] scores = [places.Player,places.Red,places.Blue,places.Green];
        foreach (var i in places.Table()) PrintLine(page,teams[i],scores[i].ToString(UiCulture));
    }
}
