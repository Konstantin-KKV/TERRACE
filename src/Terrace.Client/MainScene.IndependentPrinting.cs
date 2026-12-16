using Godot;
using System;
using System.Linq;
using Terrace.Core;

public partial class MainScene
{
    private EventId? _annualSale;
    private int _printRun = 8, _coverPrice = 3;

    private PrintSupplier _printSupplier = PrintSupplier.CopyShop;

    private string PrinterName(PrintSupplier supplier) => supplier switch
    {
        PrintSupplier.Express => BiographyText("Express · up to 20", "Срочная печать · до 20"),
        PrintSupplier.Cooperative => BiographyText("Print co-op", "Кооператив"),
        _ => BiographyText("Local copy shop", "Копицентр у дома")
    };

    private string PrinterReceipt(PrintContract deal)
    {
        var name = PrinterName(deal?.Supplier ?? PrintSupplier.CopyShop);
        return deal is { Discount: > 0 }
            ? name + BiographyText(" · repeat discount ", " · скидка за повторный заказ ") + Money(deal.Discount)
            : name;
    }

    private string PrintActionName(PrintAction action) => action switch
    {
        PrintAction.Order => BiographyText("Printer paid", "Типография оплачена"),
        PrintAction.OpeningSale => BiographyText("First stall", "Первая продажа"),
        PrintAction.LastSale => BiographyText("Final stall", "Последняя продажа"),
        PrintAction.Markdown => BiographyText("Price reduced", "Уценка"),
        PrintAction.Draw => BiographyText("Paid to author", "Выплата автору"),
        _ => BiographyText("Publication closed", "Издание закрыто")
    };

    private string PrintReceipt(PrintEntry entry)
    {
        var line = PrintActionName(entry.Action);
        if (entry.Action == PrintAction.Order) return $"{line}  ·  {entry.Quantity} × {Money(entry.Price)}  /  −{Money(entry.Expense)}";
        if (entry.Action == PrintAction.Markdown) return $"{line}  ·  {Money(entry.Price)}";
        if (entry.Action is PrintAction.OpeningSale or PrintAction.LastSale)
            line += $"  ·  {entry.Sold}/{entry.Demand}  /  +{Money(entry.Revenue)}";
        if (entry.Discarded > 0) line += BiographyText($"  ·  recycled {entry.Discarded}", $"  ·  списано {entry.Discarded}");
        if (entry.Transfer > 0) line += $"  /  +{Money(entry.Transfer)}";
        return line;
    }

    // Use the cells actually shown during this match. The cover cannot silently
    // change if the client makes a new revision in a later season.
    private void JointPrintProof(Container parent,JointCover cover,string key)
    {
        var name=CharacterName(cover.Partner);
        DrawCoverProof(parent,cover.Design,cover.Performance,key,
            BiographyText($"First print   /   {name} · 25% of sales",$"Первый вариант   /   {name} · 25% выручки"));
    }

    private void DrawCoverProof(Container parent,StandDesignId design,EventId performance,string key,string text,bool enlarged=false)
    {
        var item=_world.Choreographies.Single(c=>c.Outcome?.HistoryId==performance);
        var revision=_simulator.GetStandDesign(design).Revisions.Single(r=>r.Number==1);
        var composition=StandDesignGeometry.Compose(revision.Rows,revision.Columns,revision.Layers);
        var strip=Columns(parent,12);
        var grid=new GridContainer {Name=key,SizeFlagsVertical=SizeFlags.ShrinkCenter,AccessibilityName=item.LayoutLabel};
        strip.AddChild(grid);
        grid.AddThemeConstantOverride("v_separation",1);
        grid.AddThemeConstantOverride("h_separation",1);
        DrawCultureGrid(grid,item.Pattern,(r,c)=>r>=revision.Rows || c>=revision.Columns || composition[r,c]<0
            ? null : StandLetter.At(revision.Layers[composition[r,c]],r,c),enlarged ? Math.Min(30,320/revision.Columns) : Math.Min(14,150/revision.Columns));
        grid.SetMeta("pattern",item.Pattern.ToArray());
        var byline=OverviewLabel(strip,text,enlarged ? 19 : 16,Ink);
        byline.Name=key+"-credit";
        byline.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        byline.SizeFlagsVertical=SizeFlags.ShrinkCenter;
    }

    private void OfferCoverCredit(VBoxContainer sheet,PersonalCareer career,Dispatch report,string key)
    {
        if (report.Post is not { } post || CoverListing.FirstSale(career,report) is not { } sale) return;
        var listed=career.Portfolio?.Any(row=>row.Post==post.Id)==true;
        if (!listed && CoverListing.Credit(_world,career,report,new(post.Id,sale.Id,_world.CurrentDate))==null) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        var label=listed ? T("Remove cover from portfolio","Убрать обложку из портфолио") :
            T($"Show in my portfolio · {report.Byline}",$"В моё портфолио · {report.Byline}");
        var button=RoomLink(sheet,label,()=>RunCareerAction(()=>
        {
            _simulator.ListCover(post.Id,sale.Id,!listed);
            _pressFixture=report.Fixture;
            return listed ? T("Cover removed from portfolio","Обложка убрана из портфолио") :
                T("Joint cover in portfolio","Обложка добавлена в портфолио");
        },"read-reporting"));
        button.Name=key;
        button.AutowrapMode=TextServer.AutowrapMode.WordSmart;
        button.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        button.SetMeta("listed",listed);
        OverviewLabel(sheet,T("Both credits and the display are public when listed. The accounts stay private.",
            "В портфолио видны оба автора и перформанс. Расчёты остаются личными."),16,MutedInk);
    }

    private void BuildIndependentPrinting(VBoxContainer sheet, PersonalCareer career, Dispatch article)
    {
        var journal = career.Press?.Publication;
        var last = journal?.LastOrDefault();
        if (article?.Circle!=null)
        {
            OverviewLabel(sheet,BiographyText("Your group copy stays private. Only public articles can be printed for sale.",
                "Этот экземпляр остался в группе. Для продажи можно печатать только заметки с доски."),17,MutedInk);
            article=null;
        }
        if (article?.Published == null && last == null) return;
        string T(string en,string ru) => BiographyText(en,ru);
        void Do(Func<PrintEntry> act) => RunCareerAction(() => PrintReceipt(act()),"read-reporting");
        EditorialLabel(sheet,T("My own zine","Свой фанзин"),28,Ink).Name = "print-heading";
        Rule(sheet,Burgundy,2);
        if (last != null)
        {
            var owner = career.Press.Reports.Single(r => r.Fixture == last.Fixture);
            var active = journal.Where(r => r.Fixture == last.Fixture).ToArray();
            var identity = last.Closed ? T("Closed","Закрыто") : owner.Byline;
            BoldLabel(sheet,$"{identity}   /   {MatchDate(owner.Played)}   /   {owner.Match}",17,Burgundy);
            OverviewLabel(sheet,PrinterReceipt(active[0].Contract),16,MutedInk).Name = "print-supplier-receipt";
            var sold = active.Sum(e => e.Sold);
            var gross = active.Sum(e => e.Revenue);
            var royalties=active.Sum(r=>r.Royalty);
            var cost = active[0].Expense+royalties;
            if (last.Cover is { } joint)
            {
                JointPrintProof(sheet,joint,"print-cover-proof");
                OfferCoverCredit(sheet,career,owner,"print-portfolio");
                OverviewLabel(sheet,T($"Paid to co-author · {Money(royalties)}",$"Соавтору выплачено · {Money(royalties)}"),16,MutedInk)
                    .Name="print-share-total";
            }
            BoldLabel(sheet,T($"Till {Money(last.Till)}    /    Reputation {last.Reputation}/4",
                $"Касса издания {Money(last.Till)}    /    Репутация {last.Reputation}/4"),18,Ink).Name = "print-till";
            OverviewLabel(sheet,T($"Sold {sold}/{last.Quantity} · Stock {last.Stock} · Cover {Money(last.Price)}",
                $"Продано {sold}/{last.Quantity} · Остаток {last.Stock} · Цена {Money(last.Price)}"),17,Ink);
            OverviewLabel(sheet,T($"Sales {Money(gross)} · Costs {Money(cost)} · Net {Money(gross-cost)}",
                $"Выручка {Money(gross)} · Расходы {Money(cost)} · Итог {Money(gross-cost)}"),17,Ink).Name = "print-accounts";
            if (last.Due is { } due)
            {
                var stage = last.Action == PrintAction.Order ? T("Delivery and first sale","Доставка и начало продаж")
                    : T("Final sale and recycling","Последняя продажа и списание");
                BoldLabel(sheet,$"{stage}  ·  {LongDate(due)}",17,Burgundy).Name = "print-due";
            }
            if (last.CanDiscount)
            {
                var cut = AddButton(sheet,T("Reduce to ","Снизить до ") + Money(last.Price-1) + T(" · 1 h", " · 1 ч"),
                    () => Do(() => _simulator.ManagePublication(PrintAction.Markdown)));
                cut.Name = "print-discount";
                SetAvailability(cut,_simulator.PersonalFreeHours(_world.CurrentDate) == 0 ? T("No free hour.","Нет свободного часа.") : null);
            }
            if (last.Due == null && last.Till > 0)
                AddButton(sheet,T("Withdraw to personal cash","Перевести себе") + "   +" + Money(last.Till),
                    () => Do(() => _simulator.ManagePublication(PrintAction.Draw))).Name = "print-draw";
            if (!last.Closed)
            {
                var finish = new VBoxContainer { Visible = false };
                RoomLink(sheet,T("Close publication","Закрыть издание"),() => finish.Visible = !finish.Visible).Name = "print-close";
                sheet.AddChild(finish);
                var loss = last.Action == PrintAction.Order ? last.Quantity : last.Stock;
                OverviewLabel(finish,T($"Printer and stall are prepaid. No refund. Write off {loss} copies and return {Money(last.Till)} to yourself.",
                    $"Типография и место оплачены без возврата. Списать {loss} экз. и забрать из кассы {Money(last.Till)}."),17,Burgundy);
                AddButton(finish,T("Settle and close","Завершить расчёты и закрыть"),
                    () => Do(() => _simulator.ManagePublication(PrintAction.Close))).Name = "print-confirm-close";
            }
            var detail = new VBoxContainer { Visible = false };
            RoomLink(sheet,T("Issue accounts","Ведомость выпуска"),() => detail.Visible = !detail.Visible).Name = "print-book";
            sheet.AddChild(detail);
            var orders = journal.Where(e => e.Action == PrintAction.Order).Reverse().ToArray();
            var select = new OptionButton { Name = "print-ledger-issue", FitToLongestItem = false, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            foreach (var order in orders) select.AddItem($"{MatchDate(order.Day)}   /   {order.Quantity} × {Money(order.Price)}");
            detail.AddChild(select);
            var lines = new VBoxContainer();
            detail.AddChild(lines);
            void Show(int i,EventId? focus=null)
            {
                ClearChildren(lines);
                var record = orders[i];
                var report = career.Press.Reports.Single(a => a.Fixture == record.Fixture);
                BoldLabel(lines,report.Byline + " · " + report.Match,17,Ink);
                OverviewLabel(lines,PrinterReceipt(record.Contract),16,Ink);
                if (record.Cover!=null)
                {
                    JointPrintProof(lines,record.Cover,"print-cover-book");
                    if (last.Fixture!=record.Fixture) OfferCoverCredit(lines,career,report,"print-ledger-portfolio");
                }
                OverviewLabel(lines,T("Stall figures show sold / demand.","Продажи указаны в формате продано / спрос."),16,MutedInk);
                foreach (var entry in journal.Where(e => e.Fixture == record.Fixture))
                {
                    var text=MatchDate(entry.Day)+"   "+PrintReceipt(entry);
                    if (entry.Id==focus)
                    {
                        var marker=BoldLabel(lines,text,18,Burgundy);
                        marker.Name="print-year-source";
                        marker.SetMeta("source",entry.Id.Value.ToString());
                        marker.FocusMode=FocusModeEnum.All;
                        FocusCareer("print-year-source");
                    }
                    else OverviewLabel(lines,text,16,Ink);
                    if (entry.Cover?.Share(career,entry) is { } fee)
                        OverviewLabel(lines,CharacterName(entry.Cover.Partner)+"  /  −"+Money(fee.Amount),16,Burgundy);
                    if (entry.Payment(career) is not { } movement) continue;
                    RoomLink(lines,T("Personal account","Личная касса") + "  " + Money(movement.Amount),() =>
                    {
                        ReadPaper(_journalDesk,"personal-money");
                        _showStoryPayment?.Invoke(movement.Id);
                    }).Name = "print-transfer-" + entry.Action;
                }
                RoomLink(lines,T("Open source report","Открыть репортаж"),() =>
                {
                    _pressFixture = record.Fixture;
                    ReadPaper(_journalDesk,"reporting");
                }).Name = "print-source";
            }
            select.ItemSelected += index => Show((int)index);
            var focus=_annualSale;
            _annualSale=null;
            int picked=focus!=null && journal.Find(e=>e.Id==focus) is { } sale ?
                Array.FindIndex(orders,o=>o.Fixture==sale.Fixture) : -1;
            if (picked>=0)
            {
                detail.Show();
                select.Select(picked);
                Show(picked,focus);
            }
            else Show(0);
        }
        if (last?.Due == null && article?.Published != null && journal?.Any(r => r.Fixture == article.Fixture) != true)
        {
            if (article.Post == null)
                OverviewLabel(sheet,T("Share your signed report. Check reader letters tomorrow before ordering a run.",
                    "Выложите репортаж на доску. Завтра проверьте отклики и выберите тираж."),17,Ink);
            else
            {
                OverviewLabel(sheet,T($"Home desk · {article.Byline} · Savings {Money(_world.PersonalBalance(career.CharacterId))}",
                    $"Домашняя редакция · {article.Byline} · Личные {Money(_world.PersonalBalance(career.CharacterId))}"),17,Ink);
                CheckButton coverChoice=null;
                if (JointCover.Offer(_world,career,article.Fixture) is { } artwork)
                {
                    JointPrintProof(sheet,artwork,"print-cover-preview");
                    coverChoice=new CheckButton {Name="print-joint",Text=T("Issue with our artwork","Выпустить с нашим эскизом")};
                    sheet.AddChild(coverChoice);
                    OverviewLabel(sheet,T($"Opening stall · up to {artwork.OpeningReach} more buyers. Your share is 75% before costs.",
                        $"Первая продажа · до {artwork.OpeningReach} дополнительных покупателей. Вам останется 75% до вычета затрат."),16,MutedInk);
                }
                bool Joint() => coverChoice?.ButtonPressed == true;
                var printers = Enum.GetValues<PrintSupplier>();
                var supplier = new OptionButton { Name = "print-supplier", FitToLongestItem = false,
                    SizeFlagsHorizontal = SizeFlags.ExpandFill, AccessibilityName = T("Printer", "Типография") };
                foreach (var shop in printers) supplier.AddItem(PrinterName(shop),(int)shop);
                supplier.Select(supplier.GetItemIndex((int)_printSupplier));
                sheet.AddChild(supplier);
                var options = Columns(sheet,9);
                OptionButton Picker(string name, int[] values, int initial, string prefix, Action<int> set)
                {
                    var item = new OptionButton { Name = name, SizeFlagsHorizontal = SizeFlags.ExpandFill, AccessibilityName = prefix };
                    options.AddChild(item);
                    foreach (var value in values) item.AddItem($"{prefix}   {value}",value);
                    item.Select(item.GetItemIndex(initial));
                    item.ItemSelected += i => set(item.GetItemId((int)i));
                    return item;
                }
                var invoice = OverviewLabel(sheet,"",17,Ink);
                var forecast = OverviewLabel(sheet,"",17,Ink);
                var breakeven = BoldLabel(sheet,"",17,Ink);
                var household = _simulator.PreviewHousehold();
                var warning = OverviewLabel(sheet,"",16,Burgundy);
                var order = AddButton(sheet,"",() => Do(() => _simulator.OrderPublication(article.Fixture,_printRun,_coverPrice,_printSupplier,Joint())));
                order.Name = "print-order";
                void Quote()
                {
                    var quotes = printers.ToDictionary(shop => shop,
                        shop => _simulator.QuotePublication(article.Fixture,_printRun,_coverPrice,shop,Joint()));
                    foreach (var (shop,quote) in quotes)
                    {
                        var details = !IndependentPublication.CanSupply(shop,_printRun) || quote.Delivery == null ? "" :
                            $"   /   {Money(quote.Cost)}   /   {MatchDate(quote.Delivery.Value)}";
                        supplier.SetItemText(supplier.GetItemIndex((int)shop),PrinterName(shop) + details);
                    }
                    var offer = quotes[_printSupplier];
                    var available = IndependentPublication.CanSupply(_printSupplier,_printRun);
                    invoice.Visible = forecast.Visible = breakeven.Visible = available;
                    invoice.Text = T($"Setup {Money(offer.Setup)} · Printer {Money(offer.Printer)} · Stall {Money(offer.Stall)} · Total {Money(offer.Cost)}",
                        $"Запуск {Money(offer.Setup)} · Печать {Money(offer.Printer)} · Место {Money(offer.Stall)} · Всего {Money(offer.Cost)}");
                    if (offer.Contract is { Discount: > 0 } contract)
                        invoice.Text += T($" · includes repeat discount {Money(contract.Discount)}",
                            $" · учтена скидка за повторный заказ {Money(contract.Discount)}");
                    else if (offer.Contract != null)
                        invoice.Text += T($"\nReorder here within {IndependentPublication.RepeatDays} days of delivery for a discount.",
                            $"\nСкидка за повторный заказ здесь в течение {IndependentPublication.RepeatDays} дней после доставки.");
                    var when = offer.Delivery is { } first ? $"{MatchDate(first)} + {MatchDate(first.AddDays(IndependentPublication.StallDays))}" : "";
                    var sales = offer.Low == offer.High ? offer.High.ToString() : $"{offer.Low}–{offer.High}";
                    forecast.Text = T($"Recent correspondents {offer.Readers} · Copies sold in 28 days {offer.RecentSales}\nStalls {when}. Unsold copies are recycled. No refunds.",
                        $"Ответили читатели {offer.Readers} · Продано за 28 дней {offer.RecentSales}\nПродажи {when}. Остаток списывается без возврата.");
                    var needed = (int)Math.Ceiling(offer.Cost / (_coverPrice * (Joint() ? 1m-JointCover.Fraction : 1m)));
                    breakeven.Text = T($"Expected sales {sales} · Break-even {needed}",$"Прогноз продаж {sales} · Окупаемость {needed} экз.");
                    if (household != null && offer.Required > 0 && household.Remaining < offer.Required)
                        breakeven.Text += T("\nPossible household shortfall ","\nНа быт может не хватить ") +
                            Money(offer.Required - household.Remaining + household.Shortfall);
                    breakeven.AddThemeColorOverride("font_color",offer.High < needed ? Burgundy : Ink);
                    forecast.Name = "print-estimate";
                    order.Text = T("Order · personal cost ","Заказать · из личных ") + Money(offer.Required) + T(" · 2 h"," · 2 ч");
                    if (!available) order.Text = T("Choose a smaller run","Уменьшите тираж");
                    var reason = offer.Block switch
                    {
                        PrintBlock.Capacity => T("Express takes at most 20 copies.","Срочно можно напечатать до 20 экземпляров."),
                        PrintBlock.Morning => T("Letters arrive the next morning.","Отклики проверяют наутро."),
                        PrintBlock.Stale => T("This match is over four weeks old.","Со дня матча прошло больше четырёх недель."),
                        PrintBlock.Rest => T("Days to next order · ","До нового заказа, дней · ") +
                            (IndependentPublication.Interval + journal.Last(r => r.Action == PrintAction.Order).Day.DayNumber - _world.CurrentDate.DayNumber),
                        PrintBlock.Time => T("Two free hours required.","Нужны два свободных часа."),
                        PrintBlock.Funds => T("Insufficient personal savings.","Не хватает личных денег."),
                        null => null,
                        _ => T("Print run unavailable.","Тираж недоступен.")
                    };
                    warning.Text = reason ?? "";
                    warning.Visible = reason != null;
                    SetAvailability(order,reason);
                }
                if (coverChoice!=null) coverChoice.Toggled+=_=>Quote();
                supplier.ItemSelected += i => { _printSupplier = (PrintSupplier)supplier.GetItemId((int)i); Quote(); };
                Picker("print-quantity",[8,20,40],_printRun,T("Copies","Тираж"),n => { _printRun = n; Quote(); });
                Picker("print-price",[2,3,4],_coverPrice,T("Price","Цена"),n => { _coverPrice = n; Quote(); });
                Quote();
            }
        }
        Rule(sheet,RuleInk,1);
    }
}
