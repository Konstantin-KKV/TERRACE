using System;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private PreparedMeeting _teamChoice;
    private Label _teamQuote;
    private Button _teamSearch,_teamBook;

    private void AddTeamSearch(Container page,Container actions)
    {
        _teamSearch=RoomLink(actions,BiographyText("Find two volunteers","Найти двух добровольцев"),PreviewTeam);
        _teamSearch.Name="community-crew-search";
        _teamQuote=OverviewLabel(page,"",17,Ink);
        _teamQuote.Name="community-crew-quote";
        _teamBook=RoomLink(page,"",()=>RunCultureAction(()=>
        {
            var offer=_teamChoice;
            var meeting=_simulator.BookPreparedMeeting(offer);
            return CommunityUi("scheduled",CommunityEventName(meeting.Kind),MatchDate(meeting.EventDate));
        }));
        _teamBook.Name="community-crew-pay";
        _teamBook.Visible=_teamQuote.Visible=false;
    }

    private void PreviewTeam()
    {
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
    }
}
