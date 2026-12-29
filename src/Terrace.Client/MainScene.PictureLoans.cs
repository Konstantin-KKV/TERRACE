using Godot;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private VBoxContainer _showing;

    private string PrintTerm(System.DateOnly through, System.DateOnly? ended)
    {
        if (ended is { } date)
            return BiographyText("Returned by request · ", "Показ прекращён по просьбе автора · ") + MatchDate(date);
        return (through < _world.CurrentDate ? BiographyText("Display ended · ", "Срок показа истёк · ") :
            BiographyText("On display through ", "Показ до ")) + MatchDate(through);
    }

    private string CopyTerms(System.DateOnly start, System.DateOnly through) =>
        BiographyText("One copy for display only", "Одна копия только для показа") +
        $" · {MatchDate(start)} — {MatchDate(through)}";

    private void OfferGroupCopy(VBoxContainer sheet,Negative shot)
    {
        var existing=ArchivePrint.Find(_world,shot);
        var grant=existing??_simulator.OfferArchivePrint(shot);
        if(grant==null) return;
        var group=OrganizationName(grant.Host);
        if(existing!=null)
        {
            var ended = existing.Returned is { } receipt ? _world.History.First(e => e.Id == receipt).Date : (System.DateOnly?)null;
            OverviewLabel(sheet, group + "   /   " + PrintTerm(existing.Through, ended) + "\n" +
                CopyTerms(existing.Granted, existing.Through), 17, Ink).Name = "loan-status";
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

    private System.Collections.Generic.IReadOnlyDictionary<EventId, PrintFiling> _filedPrints =
        new System.Collections.Generic.Dictionary<EventId, PrintFiling>();

    private PrintFiling PrintFor(VisibleHistoryEntry item) =>
        item?.Type is ArchivePrint.Lent or ArchivePrint.Recalled &&
        _filedPrints.TryGetValue(item.Id, out var filing) && _simulator.IsPlayerControlled(filing.Host) ? filing : null;

    private string FiledCredit(PrintFiling filing) =>
        $"{filing.Credit}   /   {filing.Ground}   /   {MatchDate(filing.Taken)}\n" +
        CopyTerms(filing.Granted, filing.Through) + "\n" +
        BiographyText("Original with the photographer.", "Оригинал у автора.");

    private void ShowLoan(VisibleHistoryEntry item)
    {
        ClearChildren(_showing);
        _showing.Visible = false;
        if (PrintFor(item) is not { } filing) return;
        _showing.Visible = true;
        OverviewLabel(_showing, PrintTerm(filing.Through, filing.Returned), 18, Burgundy).Name = "loan-archive-state";
        if (filing.Return is { } recall)
        {
            bool isReturn = item.Id == recall;
            var target = isReturn ? filing.Opening : recall;
            var label = isReturn ? BiographyText("Original loan record", "Запись о передаче копии") :
                BiographyText("Return record", "Запись о возврате");
            RoomLink(_showing, label, () => OpenArchiveRecord(target)).Name = "loan-counterpart";
        }
        else if (_simulator.ArchivePhotograph(item.Id) is { } print)
            PrintExposure(_showing, print, "archive-loan-print", true);
    }
}
