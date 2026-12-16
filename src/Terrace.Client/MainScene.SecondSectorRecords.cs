using System;
using System.Collections.Generic;
using System.Linq;
using Terrace.Core;

public partial class MainScene
{
    private static decimal FullDisplayCost(Choreography order) =>
        order.Cost + (order.SecondSector?.Cost ?? 0) + (order.Edition?.Cost ?? 0);

    private string PriorityPrintLabel(Choreography order) =>
        $"{_simulator.GetStandDesign(order.Design.DesignId).Name} · r{order.Design.Revision}";

    private string SectorRecord(SecondSectorPrint print, bool played)
    {
        if (played && print.Deployment is { } result)
        {
            var held = print.ItemIds.Count - print.Issued;
            var count = BiographyText($"Raised {print.Issued}/{print.ItemIds.Count} · kept {held} · holders {result.Holders.Count}",
                $"Показали {print.Issued}/{print.ItemIds.Count} · в запасе {held} · держателей {result.Holders.Count}");
            return result.Holders.Count == 0 ? count : count + "   /   " + Names(result.Holders);
        }
        var terms = print.Assignment;
        var price = Money(print.Cost);
        var ready = MatchDate(print.ReadyOn);
        return BiographyText($"Paid {price} · ready {ready} · row {terms.Row + 1}, position {terms.Column + 1}, {90 * terms.QuarterTurns}°",
            $"Оплачено {price} · срок {ready} · ряд {terms.Row + 1}, место {terms.Column + 1}, {90 * terms.QuarterTurns}°");
    }

    private ReceiptPaper SectorReport(SecondSectorPrint print)
    {
        string Items(IEnumerable<Guid> items) => string.Join(", ", items.Select(PaperNumber));
        var issued = Items(print.ItemIds.Take(print.Issued));
        var held = Items(print.ItemIds.Skip(print.Issued));
        string lines = SectorPrintLabel(print);
        if (issued.Length != 0) lines += "\n" + BiographyText("Issued ", "Выданы ") + issued;
        if (held.Length != 0) lines += "\n" + BiographyText("Kept ", "На хранении ") + held;
        return new ReceiptPaper("sector-report", ArchiveKind(SecondSectorPrint.Played), lines);
    }

    private ReceiptPaper SectorPayment(Choreography order, Guid payment)
    {
        var side = order.SecondSector;
        var bill = new List<PaymentPaperLine>
        {
            new(BiographyText("Priority print", "Первый заказ"), Money(order.Cost), "payment-stand-print"),
            new(ArchiveKind(SecondSectorPrint.Ordered), Money(side.Cost), "payment-sector-extra")
        };
        if (order.Edition is { } additional)
            bill.Add(new(EditionName(additional.Programme), Money(additional.Cost), "payment-stand-programme"));
        var total = Money(FullDisplayCost(order));
        bill.Add(new(BiographyText("Display total", "За весь показ"), total, "payment-stand-combined"));
        var title = payment == side.Payment ? ArchiveKind(SecondSectorPrint.Ordered) :
            payment == order.TransactionId ? BiographyText("Print receipt", "Чек за эскиз") : ArchiveKind(StandEdition.Ordered);
        var subject = payment == side.Payment ? SectorPrintLabel(side)
            : payment == order.TransactionId ? PriorityPrintLabel(order) : EditionName(order.Edition.Programme);
        var items = string.Join(" · ", side.ItemIds.Select(PaperNumber));
        var facts = subject + "\n" + BiographyText("Second sector", "Второй сектор") + "   /   " + items;
        return new ReceiptPaper("sector-receipt", title, facts)
        {
            Form = new PaymentPaperSheet(PaymentPaperForm.Display, payment,
                BiographyText("Display account", "Счёт за показ"), PaperNumber(payment))
            {
                OriginalTransaction = order.TransactionId, Subject = subject,
                Mark = payment != order.Edition?.Payment && order.Outcome != null
                    ? ResultLabel(AllSectors(order)) : ProgrammeStatus(order), Lines = bill.ToArray(),
                Terms = BiographyText("Separate debits · no refund", "Отдельные списания · без возврата")
            }
        };
    }
}
