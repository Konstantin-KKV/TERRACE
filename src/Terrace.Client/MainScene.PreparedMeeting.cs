using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private PreparedMeeting _teamChoice,_appealChoice,_calendarChoice;
    private Label _teamQuote;
    private Button _teamSearch,_teamBook,_appealBook,_calendarBook;

    private string SheetTitle(ProgrammeTheme theme) => theme switch
    {
        ProgrammeTheme.Opening => BiographyText("Opening issue · fixture list","К открытию сезона · календарь игр"),
        ProgrammeTheme.DoubleRound => BiographyText("Two matches · rush print","Два тура подряд · срочная печать"),
        ProgrammeTheme.Break => BiographyText("During the break · archive reprint","Пауза в сезоне · из архива"),
        ProgrammeTheme.International => BiographyText("International week · guest edition","Международная неделя · гостевой выпуск"),
        _ => BiographyText("Season review · final issue","Итоги сезона · последний выпуск")
    };

    private string SheetDates(SeasonSheet sheet)
    {
        string Date(FixtureId id) => MatchDate(_world.Fixtures.Single(m=>m.Id==id).Date);
        return Date(sheet.First)+(sheet.Second is { } second ? " — "+Date(second) : "");
    }

    private void AddTeamSearch(Container page,Container actions)
    {
        _teamSearch=RoomLink(actions,BiographyText("Find two volunteers","Найти двух добровольцев"),PreviewTeam);
        _teamSearch.Name="community-crew-search";
        _teamQuote=OverviewLabel(page,"",17,Ink);
        _teamQuote.Name="community-crew-quote";
        void Confirm(PreparedMeeting offer)=>RunCultureAction(()=>
        {
            var meeting=_simulator.BookPreparedMeeting(offer);
            return CommunityUi("scheduled",CommunityEventName(meeting.Kind),MatchDate(meeting.EventDate));
        });
        _teamBook=RoomLink(page,"",()=>Confirm(_teamChoice));
        _teamBook.Name="community-crew-pay";
        _calendarBook=RoomLink(page,"",()=>Confirm(_calendarChoice));
        _calendarBook.Name="community-sheet-pay";
        _appealBook=RoomLink(page,"",()=>Confirm(_appealChoice));
        _appealBook.Name="community-appeal-pay";
        ResetTeamQuote();
    }

    private void ResetTeamQuote()
    {
        _teamChoice=_appealChoice=_calendarChoice=null;
        _calendarBook.Visible=false;
        _appealBook.Visible=_teamBook.Visible=_teamQuote.Visible=false;
    }

    private void PreviewTeam()
    {
        ResetTeamQuote();
        var current=CurrentCommunityPreview();
        var scale=DraftEnum<CommunityEventScale>(_communityScale);
        var account=Guid.TryParse(DraftField(_communityFunding),out var id)?new RestrictedFundId(id):(RestrictedFundId?)null;
        var owner=GetSelectedOrganization().Id;
        _teamChoice=_simulator.FindPreparedMeeting(owner,current.Template.Kind,scale,current.Date,account);
        _teamQuote.Visible=true;
        _teamBook.Visible=_teamChoice!=null;
        if(_teamChoice is not {} choice)
        {
            _teamQuote.Text=BiographyText("No date with enough participants, two free hands and funds in this planning window. Try a smaller event or plan without extra shifts.",
                "До конца срока планирования не нашлось даты с нужной явкой, двумя свободными участниками и деньгами. Можно провести встречу без дополнительных смен.");
            return;
        }
        var format=CommunityUi(choice.Scale==CommunityEventScale.Local?"local":"open");
        string Shift(CrewJob job)=>$"{CrewTitle(job.Task)} · {CharacterName(job.Worker)} ({CrewJob.Terms(job.Task).Hours}"+
            BiographyText(" h)"," ч)");
        var label=choice.Scale!=scale || choice.Day!=current.Date ? BiographyText("Alternative","Другой вариант")
            : BiographyText("With both shifts","С двумя сменами");
        var fee=choice.Fund==null?BiographyText("Cash","Касса"):BiographyText("Fund","Целевой фонд");
        _teamQuote.Text=$"{label}   /   {MatchDate(choice.Day)}   /   {format}   /   {choice.Expected} ≥ {choice.Required}"+
            $"\n{Shift(choice.First)}   ·   {Shift(choice.Second)}"+
            $"\n{fee} −{Money(choice.Fee)}"+BiographyText(" · Supplies from cash −"," · Материалы из кассы −")+
            Money(choice.Supplies)+BiographyText(" · Cash left "," · Остаток в кассе ")+Money(choice.OrdinaryAfter);
        _teamBook.Text=BiographyText("Pay and assign both","Оплатить и назначить обоих")+"   /   "+MatchDate(choice.Day);
        _teamBook.AccessibilityName=_teamBook.Text;
        _teamBook.SetMeta("date",choice.Day.ToString("yyyy-MM-dd"));
        _teamBook.SetMeta("cash",Convert.ToDouble(choice.OrdinaryAfter));
        if(choice.Committed>0)
            _teamQuote.Text+="\n"+BiographyText("Rent and debts through that day ","Аренда и долги к этой дате ")+
                Money(choice.Committed)+BiographyText(" · After bills "," · После платежей ")+Signed(choice.OrdinaryAfter-choice.Committed);
        _calendarChoice=_simulator.WithSeasonSheet(choice);
        if (_calendarChoice?.First.Supplement is { } sheet)
        {
            _teamQuote.Text+="\n"+SheetTitle(sheet.Theme)+"   /   "+SheetDates(sheet)+
                "\n"+BiographyText("If the artist delivers · ","Если художник выйдет на смену · ")+
                ShiftOutput(choice.Kind,sheet.Stories())+BiographyText(" · Cash left "," · Остаток в кассе ")+
                Money(_calendarChoice.OrdinaryAfter);
            _calendarBook.Visible=true;
            _calendarBook.Text=BiographyText("Book both shifts and print the supplement","Оплатить обе смены и печать выпуска")+
                " (+"+Money(sheet.Price())+")";
            _calendarBook.AccessibilityName=_calendarBook.Text;
            _calendarBook.SetMeta("cash",Convert.ToDouble(_calendarChoice.OrdinaryAfter));
            _calendarBook.SetMeta("edition",sheet.Theme.ToString());
            SetAvailability(_calendarBook,_calendarChoice.OrdinaryAfter>=choice.Committed ? null :
                BiographyText("Insufficient cash after rent and debts.","После аренды и долгов денег не хватит."));
        }
        _appealChoice=_simulator.WithDivisionAppeal(choice);
        if(_appealChoice?.Appeal is not {} request) return;
        var job=_appealChoice.First.Appeal!=null?_appealChoice.First:_appealChoice.Second;
        var ruling=_world.History.Find(h=>h.Id==request.Decision);
        _teamQuote.Text+="\n"+MatchDate(ruling.Date)+"   /   "+DivisionCallName(request)+" · "+CharacterName(job.Worker)+
            "\n"+BiographyText("Seasons on file ","Сезонов в архиве ")+request.Seasons()+
            BiographyText(" · If delivered · "," · При выполнении · ")+ShiftOutput(choice.Kind,request.ExtraUnits())+
            BiographyText(" · Cash left "," · Остаток в кассе ")+Money(_appealChoice.OrdinaryAfter);
        _appealBook.Visible=true;
        var price=Money(request.ExtraCost());
        _appealBook.Text=BiographyText($"Pay for both with extra supplies (+{price})",
            $"Оплатить обе смены с доп. материалами (+{price})");
        _appealBook.AccessibilityName=_appealBook.Text;
        _appealBook.SetMeta("cash",Convert.ToDouble(_appealChoice.OrdinaryAfter));
        _appealBook.SetMeta("seasons",request.Seasons());
        SetAvailability(_appealBook,_appealChoice.OrdinaryAfter>=choice.Committed ? null :
            BiographyText("Insufficient cash after rent and debts.","После аренды и долгов денег не хватит."));
    }
}
