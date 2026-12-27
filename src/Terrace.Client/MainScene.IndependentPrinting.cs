using Godot;
using System;
using System.Linq;
using Terrace.Core;

public partial class MainScene
{
    private EventId? _annualSale;
    private string TradeName(PrintTrade line) => line switch
    {
        PrintTrade.Handbill => BiographyText("Print shop · match sheets","Печатня · листовки"),
        PrintTrade.Souvenir => BiographyText("Memorabilia · replica stubs","Сувениры · копии корешков"),
        PrintTrade.Photograph => BiographyText("Photo studio · stand prints","Фотостудия · трибуна"),
        _ => BiographyText("Merch · score stickers","Лавка · стикеры со счётом")
    };

    private string TradeTerms(TradeBatch batch, Dispatch source)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var place = batch.Plan.Site == TradePremises.Home ? T("Home","Дома") : T("Station kiosk","Киоск у вокзала");
        var product = batch.Plan.Line switch
        {
            PrintTrade.Handbill => T("Match sheet · best on opening day","Листовка · лучше расходится в первый день"),
            PrintTrade.Souvenir => T("Replica only · not valid for entry","Копия корешка · не даёт права входа"),
            PrintTrade.Photograph => source.Post?.Photo?.Lens == PressLens.Detail
                ? T("Close-up of the display","Деталь перформанса") : T("Panorama of the stand","Панорама трибуны"),
            _ => T("Score sticker · ","Стикер · ") + source.Score
        };
        return $"{place}   /   {product}\n" +
            T($"Included · tools {Money(batch.Equipment)} · supplies {Money(batch.Materials)} · rent {Money(batch.Rent)} · up to {TradeBatch.Capacity(batch.Plan)} copies",
              $"В смете · инструмент {Money(batch.Equipment)} · сырьё {Money(batch.Materials)} · аренда {Money(batch.Rent)} · до {TradeBatch.Capacity(batch.Plan)} экз.");
    }

    private int _printRun = 8, _coverPrice = 3;

    private PrintSupplier _printSupplier = PrintSupplier.CopyShop;

    private string PrinterName(PrintSupplier supplier) => supplier switch
    {
        PrintSupplier.Express => BiographyText("Express · up to 20", "Срочная печать · до 20"),
        PrintSupplier.Cooperative => BiographyText("Print co-op", "Кооператив"),
        PrintSupplier.StandPress => BiographyText("Stand press","Типография трибуны"),
        _ => BiographyText("Local copy shop", "Копицентр у дома")
    };

    private string PrinterReceipt(PrintContract deal)
    {
        var name = PrinterName(deal?.Supplier ?? PrintSupplier.CopyShop);
        return deal is { Discount: > 0 }
            ? name + BiographyText(" · repeat discount ", " · скидка за повторный заказ ") + Money(deal.Discount)
            : name;
    }

    private string PrintStandHours(StandPressState shop)
    {
        string T(string en,string ru) => BiographyText(en,ru);
        var hours = shop.Reserve ? T("Wed, Fri, Sat · Friday by referral","Ср, пт, сб · пятница по знакомству")
            : T("Wed, Sat · Friday access for 30 days after a local print meeting or 90 after delivery",
                "Ср, сб · пятница доступна 30 дней после встречи в местной мастерской или 90 дней после выдачи тиража");
        var next = shop.NextDay?.ToString("dd.MM",UiCulture) ?? "—";
        var status = shop.Capacity == 0 ? T($"Paused · review {next}",$"Пауза · пересмотр {next}") :
            shop.Open ? T($"Taking up to {shop.Capacity} copies today",$"Сегодня до {shop.Capacity} экз.") :
            T($"Closed · next shift {next}",$"Закрыто · смена {next}");
        return status + "   /   " + hours;
    }

    private string PrintStandAccounts(StandPressState shop)
    {
        var cash = BiographyText("Printer’s cash ","Касса типографии ") + Money(shop.Cash);
        return cash + (shop.LastReview == null
            ? BiographyText(" · Programme sales settle on the first"," · Выручка за программки поступит 1-го числа")
            : BiographyText($" · Home matches {shop.MatchJobs} (+{Money(shop.MatchIncome)}) · Upkeep −{Money(shop.Upkeep)}",
                $" · Домашних матчей {shop.MatchJobs} (+{Money(shop.MatchIncome)}) · Содержание −{Money(shop.Upkeep)}"));
    }

    private string PrintEventName(PrintEntry row) =>
        (row.Trade is { } work ? TradeName(work.Plan.Line) : BiographyText("My zine","Мой фанзин")) +
        " · " + PrintActionName(row.Action);

    private string PrintActionName(PrintAction action) => action switch
    {
        PrintAction.Order => BiographyText("Printer paid", "Типография оплачена"),
        PrintAction.OpeningSale => BiographyText("First stall", "Первая продажа"),
        PrintAction.LastSale => BiographyText("Final stall", "Последняя продажа"),
        PrintAction.Markdown => BiographyText("Price reduced", "Уценка"),
        PrintAction.Handover => BiographyText("Stall handed over","Дело передано"),
        PrintAction.Draw => BiographyText("Paid to author", "Выплата автору"),
        _ => BiographyText("Closed", "Дело закрыто")
    };

    private string PrintReceipt(PrintEntry entry)
    {
        var line = PrintActionName(entry.Action);
        if (entry.Deed is { } deed)
        {
            line += "   /   " + CharacterName(deed.Successor);
            if (entry.Action==PrintAction.Handover)
                return line + BiographyText($" · stock {entry.Stock} · returned {Money(entry.Transfer)}",
                    $" · остаток {entry.Stock} · вам {Money(entry.Transfer)}");
        }
        if (entry.Series is { } serial) line = $"{serial.Plan.Title} № {serial.Number}   ·   {line}";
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

    private void PrintSeriesProof(Container page,SerialIssue issue,string key)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var beat = issue.Plan.Beat == PressDesk.InTheEnd ? T("Stand stories","Жизнь трибун") : T("Scores","Итоги матчей");
        var line = $"{issue.Plan.Title}   /   № {issue.Number}   /   {beat}   /   {MatchDate(issue.Release)}";
        if (issue.Contributor != null)
            line += T($"\nColumn by {issue.Byline}   ·   paid {Money(issue.Fee)}",
                $"\nКолонка {issue.Byline}   ·   выплачено {Money(issue.Fee)}");
        EditorialLabel(page,line,20,Burgundy).Name = key;
        if (issue.Plan.Letter is { } id && _world.Career?.Press?.Reports.Select(r=>r.Post?.Reply)
                .FirstOrDefault(l=>l?.Id==id) is { } letter)
            OverviewLabel(page,MatchDate(letter.Day)+"   /   "+ReaderLine(letter),17,Ink);
        if (issue.SecondCopy != null)
            OverviewLabel(page,issue.SecondAuthor+"   /   "+issue.SecondCopy,18,Ink);
    }

    private Func<SeriesPlan> BuildSeriesControl(VBoxContainer sheet, PersonalCareer career, Dispatch report,
        PrintEntry last, Action refresh)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var previous = last is { Closed:false } ? last.Series : null;
        var active = new CheckButton { Text = previous == null ? T("Start a periodical","Начать серию выпусков") :
            T("Next issue","Следующий номер"), Name = "print-series", ButtonPressed = previous != null, Disabled = previous != null };
        sheet.AddChild(active);
        var lines = new VBoxContainer { Visible = active.ButtonPressed };
        sheet.AddChild(lines);
        var heading = Columns(lines,10);
        var title = new LineEdit { Name = "print-title", Text = previous?.Plan.Title ?? "", MaxLength = 36,
            PlaceholderText = T("Publication name","Название издания"), AccessibilityName = T("Publication name","Название издания"),
            Editable = previous == null, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        heading.AddChild(title);
        var beat = StudyOptions(heading,"print-beat",T("Focus","Тема"),T("Scores","Итоги матчей"),T("Stand stories","Жизнь трибун"));
        beat.Select((int)(previous?.Plan.Beat ?? report.Desk));
        beat.Disabled = previous != null;
        var timing = Columns(lines,10);
        var delay = StudyOptions(timing,"print-delay",T("Release","Когда продавать"),T("As printed","Сразу из печати"),
            T("Hold for two days","Отложить на два дня"));
        delay.SetItemId(1,2);
        var day = _world.CurrentDate;
        var writers = SerialIssue.Volunteers(_world,career,day)
            .Where(l => SerialIssue.Available(_world,career,l,day) &&
                !((career.Press.Publication ?? []).Any(i => i.Series?.Plan.Letter == l.Id))).ToArray();
        var column = StudyOptions(timing,"print-column",T("Guest writer","Пригласить автора"),T("Write alone","Без соавтора"));
        foreach (var writer in writers) column.AddItem($"{writer.Byline}   /   {MatchDate(writer.Day)}   ·   2");
        column.Disabled = writers.Length == 0;
        var pages = SerialIssue.BackPages(career,report,day).ToArray();
        var second = StudyOptions(lines,"print-page",T("Second article","Второй материал"),
            T("One article","Один материал"));
        foreach (var page in pages) second.AddItem($"{MatchDate(page.Played)}   /   {page.Match}   ·   1");
        second.Visible = pages.Length != 0;
        var terms = T("The name and focus stay until closure. First setup 2, editing 1 per issue. A second article costs 1.",
            "Название и тема сохранятся до закрытия. Запуск 2, редактура каждого номера 1. Ещё один материал стоит 1.");
        var preview = OverviewLabel(lines,"",17,Ink);
        void Change()
        {
            preview.Text = terms;
            if (column.Selected > 0) preview.Text += "\n" + ReaderLine(writers[column.Selected-1]) +
                T("   ·   Column fee 2","   ·   Гонорар за колонку 2");
            else if (writers.Length == 0)
                preview.Text += T("\nNo available reader letters.","\nПока нет доступных писем читателей.");
            if (second.Selected > 0) preview.Text += "\n" + pages[second.Selected-1].Copy;
            refresh();
        }
        active.Toggled += yes => { lines.Visible = yes; Change(); if (yes) title.GrabFocus(); };
        title.TextChanged += _ => refresh();
        foreach (var picker in new[]{beat,delay,column,second}) picker.ItemSelected += _ => Change();
        preview.Text = terms;
        return () => active.ButtonPressed ? new SeriesPlan(title.Text.Trim().Normalize(),(PressDesk)beat.Selected,
            delay.GetSelectedId(),column.Selected > 0 ? writers[column.Selected-1].Id : null,
            second.Selected > 0 ? pages[second.Selected-1].Post.Id : null) : null;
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
        EditorialLabel(sheet,T("Zines and match goods","Фанзины и товары к матчу"),28,Ink).Name = "print-heading";
        Rule(sheet,Burgundy,2);
        if (last != null)
        {
            var owner = career.Press.Reports.Single(r => r.Fixture == last.Fixture);
            var active = journal.Where(r => r.Fixture == last.Fixture).ToArray();
            var identity = last.Deed != null ? CharacterName(last.Deed.Successor) : last.Closed ? T("Closed","Закрыто") : owner.Byline;
            BoldLabel(sheet,$"{identity}   /   {MatchDate(owner.Played)}   /   {owner.Match}",17,Burgundy);
            OverviewLabel(sheet,PrinterReceipt(active[0].Contract),16,MutedInk).Name = "print-supplier-receipt";
            if (active[0].Contract?.Shop is { } slip)
            {
                var current = StandPrinter.Book(_world,career,journal,_world.CurrentDate);
                var payment = T($"Job received +{Money(slip.Received)} · Supplies −{Money(slip.Materials)}",
                    $"Оплата заказа +{Money(slip.Received)} · Материалы −{Money(slip.Materials)}");
                var record = OverviewLabel(sheet,payment+"\n"+PrintStandAccounts(current)+"\n"+PrintStandHours(current),17,Ink);
                record.Name = "print-stand-till";
                record.SetMeta("orders",current.Orders);
                record.SetMeta("cash",(double)current.Cash);
            }
            if (last.Trade is { } product)
                OverviewLabel(sheet,TradeName(product.Plan.Line) + "   /   " + TradeTerms(product,owner),16,Ink).Name="print-trade-receipt";
            if (last.Series != null) PrintSeriesProof(sheet,last.Series,"print-series-receipt");
            var sold = active.Sum(e => e.Sold);
            var gross = active.Sum(e => e.Revenue);
            var royalties=active.Sum(r=>r.Royalty);
            var cost = active[0].Expense;
            var ownerNet = gross-cost-royalties-(last.Deed?.Payment(career,last)?.Amount ?? 0);
            if (last.Cover is { } joint)
            {
                JointPrintProof(sheet,joint,"print-cover-proof");
                OfferCoverCredit(sheet,career,owner,"print-portfolio");
                OverviewLabel(sheet,T($"Paid to co-author · {Money(royalties)}",$"Соавтору выплачено · {Money(royalties)}"),16,MutedInk)
                    .Name="print-share-total";
            }
            BoldLabel(sheet,T($"Till {Money(last.Till)}    /    Reputation {last.Reputation}/4",
                $"Касса {Money(last.Till)}    /    Репутация {last.Reputation}/4"),18,Ink).Name = "print-till";
            OverviewLabel(sheet,T($"Sold {sold}/{last.Quantity} · Stock {last.Stock} · Price {Money(last.Price)}",
                $"Продано {sold}/{last.Quantity} · Остаток {last.Stock} · Цена {Money(last.Price)}"),17,Ink);
            var accounts=OverviewLabel(sheet,T($"Sales {Money(gross)} · Costs {Money(cost)} · Your net {Money(ownerNet)}",
                $"Выручка {Money(gross)} · Расходы {Money(cost)} · Ваш итог {Money(ownerNet)}"),17,Ink);
            accounts.Name = "print-accounts";
            accounts.SetMeta("cost",(double)cost);
            accounts.SetMeta("owner_net",(double)ownerNet);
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
            if (last.Deed is { } signed)
            {
                var stage = last.Due == null ? T("Settled","Расчёт завершён") : T("Stock pending","Идёт продажа остатка");
                var share = last.Deed.Payment(career,last)?.Amount ?? 0;
                var terms = T($"Stall handed over on {MatchDate(signed.Signed)} · {stage}\n{signed.Inventory} copies · returned to you {Money(signed.Settled)}",
                    $"Дело передано {MatchDate(signed.Signed)} · {stage}\nПередано {signed.Inventory} экз. · вам выплачено {Money(signed.Settled)}");
                if (last.Closed) terms += T($" · successor received {Money(share)}",$" · преемнику {Money(share)}");
                OverviewLabel(sheet,terms,17,Ink).Name="print-deed";
            }
            else if (!last.Closed)
            {
                if (_simulator.StallSuccessor() is { } next)
                {
                    var consent = new VBoxContainer { Visible=false };
                    var name = CharacterName(next.Reader);
                    RoomLink(sheet,T($"Stall offer · {name}",$"Предложение о передаче · {name}"),
                        () => consent.Visible = !consent.Visible).Name="print-transfer-offer";
                    sheet.AddChild(consent);
                    OverviewLabel(consent,T(
                        $"You take {Money(last.Till)} now. {name} takes the stall, equipment and {last.Stock} copies until {MatchDate(last.Due!.Value)}. The remaining sales go to them after royalties. Author credits stay. You cannot undo the transfer.",
                        $"Вы заберёте {Money(last.Till)}. {name} получит место, инструмент и {last.Stock} экз. до {MatchDate(last.Due!.Value)}. Остаток выручки за вычетом доли автора достанется преемнику. Авторство сохранится. Передачу нельзя отменить."),17,Ink);
                    var sign=AddButton(consent,T("Hand over the stall · 1 h","Передать дело · 1 ч"),
                        () => Do(() => _simulator.TransferStall(next.Reader)));
                    sign.Name="print-transfer-sign";
                    SetAvailability(sign,_simulator.PersonalFreeHours(_world.CurrentDate)<1 ? T("No free hour.","Нет свободного часа.") : null);
                }
                var finish = new VBoxContainer { Visible = false };
                RoomLink(sheet,last.Trade == null ? T("Close publication","Закрыть издание") : T("Close business","Закрыть дело"),() => finish.Visible = !finish.Visible).Name = "print-close";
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
                if (record.Trade is { } work)
                    OverviewLabel(lines,TradeName(work.Plan.Line) + "   /   " + TradeTerms(work,report),16,Ink);
                if (record.Series != null) PrintSeriesProof(lines,record.Series,"print-series-ledger");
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
                    if (entry.Deed?.Payment(career,entry) is { } proceeds)
                        OverviewLabel(lines,CharacterName(entry.Deed.Successor)+"  /  +"+Money(proceeds.Amount),16,Ink);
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
                OverviewLabel(sheet,T($"Owner · {article.Byline} · Savings {Money(_world.PersonalBalance(career.CharacterId))}",
                    $"Владелец · {article.Byline} · Личные {Money(_world.PersonalBalance(career.CharacterId))}"),17,Ink);
                var choices = Columns(sheet,9);
                var business = new OptionButton { Name="print-business", FitToLongestItem=false,
                    SizeFlagsHorizontal=SizeFlags.ExpandFill, AccessibilityName=T("Business","Своё дело") };
                business.AddItem(T("My own zine","Свой фанзин"),0);
                foreach (var line in Enum.GetValues<PrintTrade>())
                {
                    bool ok = TradeBatch.Available(article,line);
                    business.AddItem(TradeName(line) + (ok ? "" : T(" · share a photo first"," · нужен снимок в посте")),1+(int)line);
                    business.SetItemDisabled(business.ItemCount-1,!ok);
                }
                var site = new OptionButton { Name="print-site", FitToLongestItem=false,
                    SizeFlagsHorizontal=SizeFlags.ExpandFill, AccessibilityName=T("Premises","Помещение") };
                site.AddItem(T("Home desk","Дома"),0);
                site.AddItem(T("Station kiosk · extra footfall","Киоск у вокзала · больше людей"),1);
                choices.AddChild(business);
                choices.AddChild(site);
                choices.Visible = last is not { Closed:false, Series:not null };
                if (last is { Closed:false, Trade:{ } existing } && TradeBatch.Available(article,existing.Plan.Line))
                {
                    business.Select((int)existing.Plan.Line+1);
                    site.Select((int)existing.Plan.Site);
                }
                TradePlan Trade() => business.Selected<=0 ? null : new((PrintTrade)(business.Selected-1),(TradePremises)site.Selected);
                var editorial = new VBoxContainer();
                sheet.AddChild(editorial);
                CheckButton coverChoice=null;
                if (JointCover.Offer(_world,career,article.Fixture) is { } artwork)
                {
                    JointPrintProof(editorial,artwork,"print-cover-preview");
                    coverChoice=new CheckButton {Name="print-joint",Text=T("Issue with our artwork","Выпустить с нашим эскизом")};
                    editorial.AddChild(coverChoice);
                    OverviewLabel(editorial,T($"Opening stall · up to {artwork.OpeningReach} more buyers. Your share is 75% before costs.",
                        $"Первая продажа · до {artwork.OpeningReach} дополнительных покупателей. Вам останется 75% до вычета затрат."),16,MutedInk);
                }
                bool Joint() => Trade()==null && coverChoice?.ButtonPressed == true;
                Action refresh = null;
                var series = BuildSeriesControl(editorial,career,article,last,() => refresh?.Invoke());
                SeriesPlan Issue() => Trade()==null ? series() : null;
                var printers = Enum.GetValues<PrintSupplier>().Where(p =>
                    p != PrintSupplier.StandPress || StandPrinter.Available(_world)).ToArray();
                if (!printers.Contains(_printSupplier)) _printSupplier = PrintSupplier.CopyShop;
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
                var stand = OverviewLabel(sheet,"",17,Ink);
                stand.Name = "print-stand-status";
                var invoice = OverviewLabel(sheet,"",17,Ink);
                invoice.Name = "print-invoice";
                var forecast = OverviewLabel(sheet,"",17,Ink);
                var breakeven = BoldLabel(sheet,"",17,Ink);
                var household = _simulator.PreviewHousehold();
                var warning = OverviewLabel(sheet,"",16,Burgundy);
                var order = AddButton(sheet,"",() => Do(() => _simulator.OrderPublication(article.Fixture,_printRun,_coverPrice,_printSupplier,Joint(),Issue(),Trade())));
                order.Name = "print-order";
                void Quote()
                {
                    var trade = Trade();
                    editorial.Visible = trade == null;
                    site.Visible = trade != null;
                    var plan = Issue();
                    if (plan != null && !SerialIssue.ValidName(plan.Title))
                    {
                        stand.Visible = invoice.Visible = forecast.Visible = breakeven.Visible = false;
                        warning.Text = T("Give the periodical a name of 2–36 characters.","Введите название издания от 2 до 36 знаков.");
                        warning.Show();
                        foreach (var shop in printers) supplier.SetItemText(supplier.GetItemIndex((int)shop),PrinterName(shop));
                        order.Text = T("Order","Заказать");
                        SetAvailability(order,warning.Text);
                        return;
                    }
                    var quotes = printers.ToDictionary(shop => shop,
                        shop => _simulator.QuotePublication(article.Fixture,_printRun,_coverPrice,shop,Joint(),plan,trade));
                    foreach (var (shop,quote) in quotes)
                    {
                        var details = !IndependentPublication.CanSupply(shop,_printRun) || quote.Delivery == null ? "" :
                            $"   /   {Money(quote.Cost)}   /   {MatchDate(quote.Delivery.Value)}";
                        if (quote.Shop is { } district && (!district.Open || district.Capacity < _printRun))
                            details = district.Open ? T($" · up to {district.Capacity}",$" · до {district.Capacity}") : T(" · closed"," · закрыто");
                        supplier.SetItemText(supplier.GetItemIndex((int)shop),PrinterName(shop) + details);
                    }
                    var offer = quotes[_printSupplier];
                    stand.Visible = offer.Shop != null;
                    if (offer.Shop is { } state)
                    {
                        stand.Text = PrintStandHours(state)+"\n"+PrintStandAccounts(state);
                        stand.SetMeta("cash",(double)state.Cash);
                        stand.SetMeta("capacity",state.Capacity);
                        stand.SetMeta("open",state.Open);
                        stand.SetMeta("reserve",state.Reserve);
                    }
                    var available = offer.Block != PrintBlock.TradeCapacity && IndependentPublication.CanSupply(_printSupplier,_printRun) &&
                        (offer.Shop == null || offer.Shop.Open && offer.Shop.Capacity >= _printRun);
                    invoice.Visible = forecast.Visible = breakeven.Visible = available;
                    invoice.Text = T($"Setup {Money(offer.Setup)} · Printer {Money(offer.Printer)} · Stall {Money(offer.Stall)} · Total {Money(offer.Cost)}",
                        $"Запуск {Money(offer.Setup)} · Печать {Money(offer.Printer)} · Место {Money(offer.Stall)} · Всего {Money(offer.Cost)}");
                    if (offer.Trade is { } businessTerms) invoice.Text += "\n" + TradeTerms(businessTerms,article);
                    if (offer.Contract is { Discount: > 0 } contract)
                        invoice.Text += T($" · includes repeat discount {Money(contract.Discount)}",
                            $" · учтена скидка за повторный заказ {Money(contract.Discount)}");
                    else if (offer.Contract != null && offer.Shop == null)
                        invoice.Text += T($"\nReorder here within {IndependentPublication.RepeatDays} days of delivery for a discount.",
                            $"\nСкидка за повторный заказ здесь в течение {IndependentPublication.RepeatDays} дней после доставки.");
                    var when = offer.Delivery is { } first ? $"{MatchDate(first)} + {MatchDate(first.AddDays(IndependentPublication.StallDays))}" : "";
                    var sales = offer.Low == offer.High ? offer.High.ToString() : $"{offer.Low}–{offer.High}";
                    forecast.Text = T($"Recent correspondents {offer.Readers} · Copies sold in 28 days {offer.RecentSales}\nStalls {when}. Unsold copies are recycled. No refunds.",
                        $"Ответили читатели {offer.Readers} · Продано за 28 дней {offer.RecentSales}\nПродажи {when}. Остаток списывается без возврата.");
                    if (offer.Series is { } selected)
                    {
                        invoice.Text += T($"\nIssue {selected.Number}   ·   Editorial costs included {Money(selected.Cost)}",
                            $"\nНомер {selected.Number}   ·   В том числе на редакцию {Money(selected.Cost)}");
                        forecast.Text += T($"\nOpening demand from the issue plan {selected.Reach:+0;-0;0}",
                            $"\nВлияние плана на первый день продаж {selected.Reach:+0;-0;0}");
                    }
                    var needed = (int)Math.Ceiling(offer.Cost / (_coverPrice * (Joint() ? 1m-JointCover.Fraction : 1m)));
                    breakeven.Text = T($"Expected sales {sales} · Break-even {needed}",$"Прогноз продаж {sales} · Окупаемость {needed} экз.");
                    if (household != null && offer.Required > 0 && household.Remaining < offer.Required)
                        breakeven.Text += T("\nPossible household shortfall ","\nНа быт может не хватить ") +
                            Money(offer.Required - household.Remaining + household.Shortfall);
                    breakeven.AddThemeColorOverride("font_color",offer.High < needed ? Burgundy : Ink);
                    forecast.Name = "print-estimate";
                    var hours = offer.Trade?.Labour ?? 2;
                    order.Text = T("Order · personal cost ","Заказать · из личных ") + Money(offer.Required) + T($" · {hours} h",$" · {hours} ч");
                    if (!available) order.Text = T("Choose a smaller run","Уменьшите тираж");
                    if (offer.Shop is { Open:false }) order.Text = T("Choose a different printer","Выберите другую типографию");
                    var reason = offer.Block switch
                    {
                        PrintBlock.ShopClosed => T("No private orders today.","Сегодня частные заказы не принимают."),
                        PrintBlock.ShopStock => T("Not enough paper for this run.","Не хватает бумаги на такой тираж."),
                        PrintBlock.Capacity => T("Express takes at most 20 copies.","Срочно можно напечатать до 20 экземпляров."),
                        PrintBlock.Morning => T("Letters arrive the next morning.","Отклики проверяют наутро."),
                        PrintBlock.Stale => T("This match is over four weeks old.","Со дня матча прошло больше четырёх недель."),
                        PrintBlock.Rest => T("Days to next order · ","До нового заказа, дней · ") +
                            (IndependentPublication.Interval + journal.Last(r => r.Action == PrintAction.Order).Day.DayNumber - _world.CurrentDate.DayNumber),
                        PrintBlock.Time => T($"Free hours needed · {hours}",$"Нужно свободных часов · {hours}"),
                        PrintBlock.TradeCapacity => T($"Run limit · {TradeBatch.Capacity(trade)}",$"Предел тиража · {TradeBatch.Capacity(trade)}"),
                        PrintBlock.Funds => T("Insufficient personal savings.","Не хватает личных денег."),
                        null => null,
                        _ => T("Print run unavailable.","Тираж недоступен.")
                    };
                    warning.Text = reason ?? "";
                    warning.Visible = reason != null;
                    SetAvailability(order,reason);
                }
                refresh = Quote;
                business.ItemSelected += _ => Quote();
                site.ItemSelected += _ => Quote();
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
