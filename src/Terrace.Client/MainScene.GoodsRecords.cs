using System;
using System.Collections.Generic;
using System.Linq;
using Terrace.Core;

public partial class MainScene
{
    private string GoodsLabel(GoodsRun job) => $"{GoodsTitle(job.Proof.Kind)}   /   {job.Proof.Caption}   /   r{job.Proof.Revision}";
    private string GoodsItems(GoodsRun job, bool personal)
    {
        if (personal)
        {
            if (job.Thanks is {} gift)
                return BiographyText($"Volunteer copy received · {MatchDate(gift.On)}\nOwner · {CharacterName(gift.Recipient)}\nItem {PaperNumber(gift.Item)} · volunteer gift",
                    $"Получено за помощь · {MatchDate(gift.On)}\nВладелец · {CharacterName(gift.Recipient)}\nНомер {PaperNumber(gift.Item)} · подарок");
            if (job.Sale is { } mine)
                return BiographyText($"Owner · {CharacterName(mine.Buyer)}\nItem {PaperNumber(mine.Item)} · collected {MatchDate(mine.On)}\nPersonal receipt {PaperNumber(mine.PersonalDebit)} · {Money(mine.Price)}",
                    $"Владелец · {CharacterName(mine.Buyer)}\nНомер {PaperNumber(mine.Item)} · получено {MatchDate(mine.On)}\nЛичный чек {PaperNumber(mine.PersonalDebit)} · {Money(mine.Price)}");
            if (job.Received==0)
            {
                var stage=job.Stop!=null ? BiographyText("Printing cancelled","Печать отменена") :
                    job.Awaiting ? BiographyText($"Printer balance due {MatchDate(job.Deposit.Due)}",
                        $"Срок доплаты за печать · {MatchDate(job.Deposit.Due)}") :
                    BiographyText($"First delivery · {MatchDate(job.DeliveryOn(1))}",
                        $"Первая выдача · {MatchDate(job.DeliveryOn(1))}");
                return OrganizationName(job.Owner)+"   /   "+stage;
            }
            return BiographyText($"From {OrganizationName(job.Owner)}\nNew · serial {PaperNumber(job.Lots[0].Items[0])}",
                $"От группы {OrganizationName(job.Owner)}\nНовое изделие · номер {PaperNumber(job.Lots[0].Items[0])}");
        }
        var custody = BiographyText($"Owner · {OrganizationName(job.Owner)}\nNew · in stock {job.Stock} · received {job.Received}/{job.Quantity}",
            $"Владелец · {OrganizationName(job.Owner)}\nНовое · в наличии {job.Stock} · получено {job.Received}/{job.Quantity}");
        if (job.Stock > 0)
            custody += "\n" + (job.Stock == 1
                ? BiographyText("Copy no. ", "Экземпляр № ")
                : BiographyText("Copy numbers · ", "Номера экземпляров · "))
                + string.Join(" · ",job.OwnedCopies().Select(PaperNumber));
        if (job.Thanks is { } thanks)
            custody+="\n"+BiographyText("Volunteer gift","Подарок за помощь")+" · "+PaperNumber(thanks.Item)+" · "+CharacterName(thanks.Recipient);
        if (job.Sale is { } sale)
            custody += "\n" + BiographyText($"Transferred {OverviewDate(sale.On)} · {PaperNumber(sale.Item)} · {CharacterName(sale.Buyer)}",
                $"Передано {OverviewDate(sale.On)} · {PaperNumber(sale.Item)} · {CharacterName(sale.Buyer)}");
        if (job.Reservation is {Refund:null} && job.Received==0)
            custody+="\n"+BiographyText("One paid preorder. Stopping print returns the member’s payment.",
                "Один оплаченный предзаказ. При остановке печати участник получит деньги обратно.");
        if (job.Stall is { } listed)
            custody+="\n"+(job.Returned is { } end
                ? BiographyText($"Shop · sold {end.Sold} / {listed.Quantity}",$"Лавка · продано {end.Sold} из {listed.Quantity}")
                : BiographyText($"On the shelf · {listed.Quantity} through {MatchDate(listed.Due)}",
                    $"В лавке {listed.Quantity} шт. по {MatchDate(listed.Due)}"));
        return custody;
    }

    private static bool ExpiredHold(GoodsRun job) =>
        job.Deposit is { Paid: null } hold && job.Stop is { } stop && stop.On > hold.Due;

    private string DeliveryWarning(DateOnly risk) =>
        BiographyText($"\nOn banner duty? No handover on {MatchDate(risk)}. Allow one extra day.",
            $"\nЕсли мастер несёт баннер, выдачи {MatchDate(risk)} не будет. Срок сдвинется на день.");

    private string GoodsTerms(GoodsRun job)
    {
        var date = MatchDate(job.OrderedOn);
        var price = Money(job.Initial);
        if (job.Awaiting)
            return BiographyText($"Deposit {price} · pay {Money(job.Outstanding)} by {MatchDate(job.Deposit.Due)} inclusive.\nPrinting starts after payment. If unpaid, {Money(job.Returnable)} comes back.",
                $"Аванс {price} · доплата {Money(job.Outstanding)} по {MatchDate(job.Deposit.Due)} включительно.\nПечать после оплаты. При просрочке вернётся {Money(job.Returnable)}.");
        var state = job.Stop is { } stop
            ? (ExpiredHold(job) ? BiographyText("Payment overdue", "Срок доплаты истёк") : BiographyText("Stopped", "Остановлено")) +
                BiographyText($" {OverviewDate(stop.On)} · refunded {Money(stop.Returned)}",
                    $" {OverviewDate(stop.On)} · вернулось {Money(stop.Returned)}")
            : job.Open
                ? BiographyText($"In production · {job.Rate.DailyCapacity}/day · finish {MatchDate(job.Ready)}",
                    $"В работе · {job.Rate.DailyCapacity} шт. в день · срок {MatchDate(job.Ready)}")
                : BiographyText($"Delivered {MatchDate(job.Ready)}", $"Тираж получен {MatchDate(job.Ready)}");
        var intake=job.Bench==null ? "" : BiographyText(
            $" · HQ prep +{Money(3*job.Bench.Extra)}", $" · подготовка в штабе +{Money(3*job.Bench.Extra)}");
        string initial=job.Deposit==null ? BiographyText($"Paid {price} on {date}","Оплачено " + price + " · " + date) :
            BiographyText($"Deposit {price} on {date}",$"Аванс {price} · {date}");
        if (job.Deposit?.Paid is { } paid)
            initial+=BiographyText($" · balance {Money(paid.Amount)} on {MatchDate(paid.On)}",
                $" · доплата {Money(paid.Amount)} · {MatchDate(paid.On)}");
        string schedule = job.Delay is { } delay
            ? BiographyText($"\nMaker on banner duty · no delivery on {MatchDate(delay.Skip)}",
                $"\nИз-за показа баннера нет выдачи {MatchDate(delay.Skip)}")
            : job.Open && _simulator.GoodsDutyRisk(job.Owner,job.Proof.Maker,job.Start,job.Ready) is { } risk
                ? DeliveryWarning(risk) : "";
        return initial + intake + "\n" + state + schedule;
    }

    private GoodsRun GoodsHistory(OrganizationId owner,EventId id) => _world.GoodsRuns.FirstOrDefault(r =>
        r.Owner == owner && (r.Receipt == id || r.Markdown?.Record==id || r.Stall?.Approval==id || r.Returned!=null && r.Stall?.Receipt==id || r.Delay?.Record==id || r.Deposit?.Paid?.Record==id || r.Stop?.Record == id || r.Sale?.Record == id || r.Lots.Any(l => l.Record == id)));

    private GoodsRun GoodsPayment(OrganizationId owner,Guid id) => _world.GoodsRuns.FirstOrDefault(r =>
        r.Owner == owner && (r.Debit == id || r.Stall!=null && (r.Stall.Key("rent")==id ||
            r.Returned?.Sold>0 && r.Stall.Key("group")==id) || r.Deposit?.Paid?.Debit==id || r.Stop?.Credit == id || r.Sale?.GroupCredit == id));

    private static Guid[] GoodsDebits(GoodsRun run) =>
        [run.Debit, .. run.Stall is { } shelf ? new[]{shelf.Key("rent")} : Array.Empty<Guid>(),
            .. run.Returned?.Sold>0 ? new[]{run.Stall.Key("group")} : Array.Empty<Guid>(),
            .. run.Deposit?.Paid is { } balance ? new[] {balance.Debit} : Array.Empty<Guid>(),
            .. run.Stop is { } stop ? new[] {stop.Credit} : Array.Empty<Guid>(),
            .. run.Sale is { } sale ? new[] {sale.GroupCredit} : Array.Empty<Guid>()];

    private string GoodsWording(GoodsRun job, EventId id)
    {
        if (job.Markdown?.Record==id) return CutText(job.Markdown);
        if (job.Stall is { } stall && (id==stall.Approval || id==stall.Receipt))
            return StallWording(job,id==stall.Receipt);
        if (job.Delay is { } pause && pause.Record==id)
            return BiographyText($"{CharacterName(job.Proof.Maker)} carried the banner on {MatchDate(pause.On)}. No handover on {MatchDate(pause.Skip)}. Revised date {MatchDate(job.Ready)}. No extra charge.",
                $"Показ баннера {MatchDate(pause.On)} · {CharacterName(job.Proof.Maker)}. Выдача {MatchDate(pause.Skip)} пропущена. Новый срок — {MatchDate(job.Ready)}. Без доплаты.");
        // Preserve the promise on the original voucher. A later delay has its own receipt.
        var promised = job.Start.AddDays(job.Rate.Days(job.Quantity));
        if (job.Deposit is { } hold && job.Receipt==id)
            return BiographyText($"Deposit {Money(job.Initial)} · total {Money(job.Rate.Total(job.Quantity))} · balance due by {MatchDate(hold.Due)}",
                $"Аванс {Money(job.Initial)} · всего {Money(job.Rate.Total(job.Quantity))} · срок доплаты по {MatchDate(hold.Due)}");
        if (job.Deposit?.Paid is { } paid && paid.Record==id)
            return BiographyText($"Balance {Money(paid.Amount)} · paid in full · print due {MatchDate(promised)}",
                $"Доплата {Money(paid.Amount)} · оплачено полностью · срок изготовления {MatchDate(promised)}");
        if (job.Sale is { } sale && sale.Record == id)
            return BiographyText($"Copy {PaperNumber(sale.Item)} transferred to {CharacterName(sale.Buyer)} for {Money(sale.Price)}. Artwork rights unchanged.",
                $"Экземпляр {PaperNumber(sale.Item)} · получатель {CharacterName(sale.Buyer)}. Цена {Money(sale.Price)}. Права на рисунок сохранены.");
        if (job.Stop is { } stop && stop.Record == id)
            return (ExpiredHold(job) ? BiographyText("Payment overdue · ", "Срок доплаты истёк · ") : "") +
                BiographyText($"Refund {Money(stop.Returned)} · {job.Received} completed · final cost {Money(job.NetCost)}",
                $"Вернулось {Money(stop.Returned)} · готово {job.Received} · затраты {Money(job.NetCost)}");
        if (job.Lots.FirstOrDefault(l => l.Record == id) is { } lot)
            return BiographyText($"Received {lot.Items.Count} · ",$"Получено {lot.Items.Count} · ") + string.Join(" · ",lot.Items.Select(PaperNumber));
        var amount = Money(job.Rate.Total(job.Quantity));
        return BiographyText($"Ordered {job.Quantity} · paid {amount} · due {OverviewDate(promised)} · local use",
            $"Тираж {job.Quantity} · оплачено {amount} · срок {OverviewDate(promised)} · только внутри кампании");
    }

    private ReceiptPaper GoodsReceipt(GoodsRun job, EventId id)
    {
        var type = id==job.Markdown?.Record ? GoodsConsignment.Cut : id==job.Stall?.Approval ? GoodsConsignment.Placed : id==job.Stall?.Receipt ? GoodsConsignment.Closed :
            id == job.Receipt ? GoodsRun.Paid : id==job.Deposit?.Paid?.Record ? GoodsRun.Final : id == job.Stop?.Record ? GoodsRun.Cancelled
            : id == job.Delay?.Record ? GoodsRun.Deferred : id == job.Sale?.Record ? GoodsRun.Sold : GoodsRun.Delivered;
        var rate = job.Rate;
        var title = GoodsLabel(job) + "   /   " + PaperNumber(job.Id);
        var by = CharacterName(job.Proof.Maker);
        var line = $"{GoodsSize(rate)}   /   {GoodsMaterial(job.Proof.Kind)}   /   {by}";
        return new ReceiptPaper("workshop-goods", ArchiveKind(type),title + "\n" + line);
    }

    private static EventId GoodsReceiptId(GoodsRun job, Guid transaction)
        => job.Stall is { } listing && transaction==listing.Key("rent") ? listing.Approval :
            job.Stall is { } shop && transaction==shop.Key("group") ? shop.Receipt :
            transaction == job.Debit ? job.Receipt : transaction==job.Deposit?.Paid?.Debit ? job.Deposit.Paid.Record :
            transaction == job.Stop?.Credit ? job.Stop.Record : job.Sale.Record;
}
