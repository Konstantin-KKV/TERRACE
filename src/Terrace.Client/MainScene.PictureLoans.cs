using Godot;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private VBoxContainer _showing;

    private string PrintTerm(ArchivePrint loan)
    {
        if(loan.Returned!=null) return BiographyText("Returned by request","Показ прекращён по просьбе автора");
        if(!loan.Active(_world.CurrentDate)) return BiographyText("Display ended","Срок показа истёк");
        return BiographyText("On display through ","Показ до ")+MatchDate(loan.Through);
    }

    private void OfferGroupCopy(VBoxContainer sheet,Negative shot)
    {
        var existing=ArchivePrint.Find(_world,shot);
        var grant=existing??_simulator.OfferArchivePrint(shot);
        if(grant==null) return;
        var group=OrganizationName(grant.Host);
        if(existing!=null)
        {
            OverviewLabel(sheet,group+"   /   "+PrintTerm(existing),17,Ink).Name="loan-status";
            if(existing.Active(_world.CurrentDate))
                RoomLink(sheet,BiographyText("Recall the copy","Забрать копию"),()=>RunCareerAction(()=>
                {
                    _pressFixture=shot.Fixture;
                    _simulator.RecallArchivePrint(shot,existing);
                    return BiographyText("Copy recalled. You keep the negative.","Показ прекращён. Негатив остался у вас.");
                },"read-reporting")).Name="loan-recall";
            return;
        }
        var date=MatchDate(grant.Through);
        var credit=grant.Image.Byline;
        OverviewLabel(sheet,BiographyText($"Archive of {group} · display through {date}. You keep the original. Credit stays on file after recall.",
            $"Архив группы «{group}» · показ до {date}. Оригинал остаётся у вас. После возврата авторство сохраняется в описи."),17,Ink);
        RoomLink(sheet,BiographyText("Lend copy under the name ","Дать копию с подписью ")+credit,()=>RunCareerAction(()=>
        {
            _pressFixture=shot.Fixture;
            _simulator.LendArchivePrint(shot,grant,true);
            return BiographyText("One copy lent for 30 days.","Копия передана на 30 дней.");
        },"read-reporting")).Name="loan-grant";
    }

    private ArchivePrint ArchiveLoan(EventId id)
    {
        if(_world.Career?.Press?.Film is not { } film) return null;
        return film.Select(n=>ArchivePrint.Find(_world,n)).FirstOrDefault(l=>l!=null && l.Opening==id);
    }

    private void ShowLoan(VisibleHistoryEntry item)
    {
        ClearChildren(_showing);
        _showing.Visible=false;
        if(item?.Type!=ArchivePrint.Lent || ArchiveLoan(item.Id) is not { } loan) return;
        _showing.Visible=true;
        OverviewLabel(_showing,PrintTerm(loan),18,Burgundy).Name="loan-archive-state";
        if(_simulator.ArchivePhotograph(item.Id) is { } print)
            PrintExposure(_showing,print,"archive-loan-print",true);
    }
}
