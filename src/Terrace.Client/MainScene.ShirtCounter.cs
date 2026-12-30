using System;
using System.Linq;
using System.Collections.Generic;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private ShirtClaim _shirtClaim;

    private string ShirtLabel(ShirtClaim claim) => claim switch
    {
        ShirtClaim.Replica => BiographyText("Replica","Реплика"),
        ShirtClaim.PlayerIssued => BiographyText("Player issue","Выдана игроку"),
        ShirtClaim.MatchWorn => BiographyText("Match worn","Из игры"),
        ShirtClaim.Prototype => BiographyText("Prototype","Прототип"),
        _ => BiographyText("Period original","Архивный оригинал")
    };

    private string ShirtHeadline(ShirtSlip slip) => (slip.Action == ShirtAction.Purchase
        ? BiographyText("Shirt purchase","Покупка футболки") : BiographyText("Kit register search","Поиск в реестре формы"))
        + " · " + slip.Piece.Mark();

    private string ShirtVerdict(ShirtFinding finding) => finding switch
    {
        ShirtFinding.Supported => BiographyText("Consistent with the records","Документы согласуются"),
        ShirtFinding.Contradicted => BiographyText("Conflicting records","Документы противоречат словам продавца"),
        ShirtFinding.Inconclusive => BiographyText("Insufficient evidence","Недостаточно данных"),
        _ => BiographyText("Unchecked","Без проверки")
    };

    private string KitHeadline(KitReport report) => BiographyText("Club register","Клубная ведомость") +
        "   /   " + _world.Clubs[report.Player.Club].Name + "   ·   №" + report.Player.Number;

    private string KitConclusion(KitReport report) => report.Status switch
    {
        KitDisposition.Used => BiographyText("The player appeared. The return book lists this serial as worn.",
            "Игрок вышел на поле. В книге возврата этот серийный номер отмечен как игровой."),
        KitDisposition.Spare when report.Played => BiographyText("The player appeared, but this serial was an unused spare.",
            "Игрок вышел на поле. Эта футболка осталась запасной."),
        KitDisposition.Spare => BiographyText("The player did not appear. This shirt was issued and remained unused.",
            "Игрок не выходил на поле. Выданная футболка осталась запасной."),
        KitDisposition.Unconfirmed => BiographyText("The player appeared. The return book lacks a serial. Match use is unconfirmed.",
            "Игрок вышел на поле. В книге возврата нет серийного номера. Использование в матче не подтверждено."),
        _ => BiographyText("The issue and squad number agree. This document only proves issue.",
            "Номер игрока совпадает с ведомостью. Документ подтверждает только выдачу формы.")
    };

    private string ShirtEvidence(ShirtInspection item) => item.Kit != null ? KitConclusion(item.Kit) : item.Trace?.Document?.Source switch
    {
        ShirtSource.NoRecord => BiographyText("No matching serial in the maker’s surviving files.",
            "В сохранившихся записях фабрики такого номера нет."),
        ShirtSource.RetailInvoice => BiographyText("A shop invoice lists this serial as a retail replica.",
            "В накладной магазина этот номер указан как серийная реплика."),
        ShirtSource.EquipmentIssue when item.Piece.Claim == ShirtClaim.MatchWorn =>
            BiographyText("The player collected the shirt. No record confirms it was worn in this match.",
                "Игрок получил футболку. Сведений, что он выходил в ней на поле, нет."),
        ShirtSource.EquipmentIssue => BiographyText("The kit manager recorded the serial on a player issue sheet.",
            "В ведомости экипировщика отмечена выдача футболки с этим номером игроку."),
        ShirtSource.SampleBook => BiographyText("The serial appears in the sample book before the production run.",
            "Образец с таким номером внесён в журнал до начала выпуска тиража."),
        ShirtSource.OriginalRun => BiographyText("The maker’s original dispatch book lists this serial and season.",
            "В книге отгрузок фабрики совпадают серийный номер и сезон."),
        _ => BiographyText("The stamp links you to the match. A register search can still leave the seller’s claim open.",
            "Штамп подтверждает ваше посещение. Даже в реестре фабрики может не оказаться нужных сведений.")
    };

    private void BuildShirtCounter(VBoxContainer page, PersonalCareer career, Character supporter)
    {
        var admissions = career.TicketStubs(_world).Reverse().ToList();
        if (admissions.Count == 0) return;
        var index = Math.Max(0,admissions.FindIndex(t => t.Id == _ticketChoice));
        var ticket = admissions[index];
        var item = _simulator.InspectShirt(ticket.Id,_shirtClaim);
        var piece = item.Piece;
        var game = _world.Fixtures.Single(f => f.Id == ticket.Fixture);
        // The ticket records the side attended. A later change of allegiance
        // does not change the shirt's club or redraw it in new colours.
        var club = _world.Clubs[ticket.Away ? game.AwayClubId : game.HomeClubId];
        var claims = Columns(page,4);
        void Select(Guid selected, ShirtClaim choice)
        {
            _ticketChoice = selected;
            _shirtClaim = choice;
            ReadPaper(_journalDesk,"shirt-counter");
            FocusCareer("shirt-choice-" + choice);
        }
        var sold = (career.ShirtTransfers??[]).Select(t=>t.Serial).ToHashSet();
        var held = (career.ShirtSlips ?? []).Where(s => s.Action == ShirtAction.Purchase && !sold.Contains(s.Piece.Serial))
            .Reverse().ToArray();
        var ownedTickets = held.Select(s => s.Ticket).ToHashSet();
        foreach (var claim in Enum.GetValues<ShirtClaim>())
        {
            var label = ShirtLabel(claim);
            if (held.Any(s => s.Ticket == ticket.Id && s.Piece.Claim == claim)) label += " ✓";
            var button = RoomLink(claims,label,() => Select(ticket.Id,claim),arrow:false);
            button.Name = "shirt-choice-" + claim;
            button.ToggleMode = true;
            button.SetPressedNoSignal(claim == _shirtClaim);
            StyleIndexEntry(button);
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        }

        var row = Columns(page,12);
        var lot = DocumentSurface(row,"ticket",Sheet,1.08f,18,14);
        var file = DocumentSurface(row,"receipt",Newsprint,1,18,14);
        var front = Columns(lot);
        CareerKicker(front,BiographyText("Turnstile   /   Kit dealer","Турникет   /   Магазин формы"),Burgundy)
            .SizeFlagsHorizontal = SizeFlags.ExpandFill;
        if (admissions.Count > 1)
        {
            var match = new OptionButton { Name = "shirt-match", FitToLongestItem = false, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            foreach (var visit in admissions)
            {
                bool acquired = ownedTickets.Contains(visit.Id);
                match.AddItem(LongDate(visit.Acquired) + (acquired ? " ✓" : ""));
            }
            front.AddChild(match);
            match.Select(index);
            match.ItemSelected += n => Select(admissions[(int)n].Id,_shirtClaim);
        }
        else BoldLabel(front,LongDate(ticket.Acquired),19,Ink).AutowrapMode = TextServer.AutowrapMode.Off;
        Rule(lot,Burgundy,2);
        var face = Columns(lot,12);
        ShirtDrawing(face,piece,club.Id);
        var card = ColumnBody(face);
        var team = Columns(card,10);
        ClubPrint(team,club,60);
        var imprint = ColumnBody(team);
        CareerKicker(imprint,BiographyText("Seller’s claim","Со слов продавца"),MutedInk);
        EditorialLabel(imprint,ShirtLabel(piece.Claim),26,Ink);
        OverviewLabel(card,ClubTableName(club.Id) + "   /   " + piece.Season,19,Burgundy);
        BoldLabel(card,"№ " + piece.Mark(),20,Ink).Name = "shirt-serial";
        PrintLine(card,BiographyText("Condition","Сохранность"),$"{piece.Condition(item.On)} / 100");
        Rule(lot,RuleInk,1);
        CareerKicker(lot,BiographyText("Ownership   /   shop intake","Владельцы   /   приём в магазин"),Burgundy);
        PrintLine(lot,LongDate(ticket.Acquired),BiographyText("Turnstile","Турникет"));
        if (item.Purchase is { } buy)
            PrintLine(lot,LongDate(buy.On),supporter.Name + "   /   " + Money(piece.Ask)).Name = "shirt-owner";
        else PrintLine(lot,BiographyText("Asking price","Цена продавца"),Money(piece.Ask));
        if (item.Transfer is { } sale)
            PrintLine(lot,LongDate(sale.On),BiographyText("Turnstile · purchased for ","Турникет · выкуп за ")+Money(sale.Paid))
                .Name="shirt-dealer-title";
        Rule(lot,RuleInk,1);
        string score = game.Result is { } result ? $"   {result.HomeGoals}–{result.AwayGoals}" : "";
        MemberPrint(lot,"shirt-match-photo",StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(_world.GroundIdOf(game)?.Value)),
            LongDate(ticket.Acquired),FixtureLabel(game)+score,89,22);
        RoomLink(lot,BiographyText("Open the match ticket","К билету на матч"),() =>
        {
            _ticketChoice = ticket.Id;
            ReadPaper(_journalDesk,"ticket-box");
            FocusCareer("stub-shirts");
        }).Name = "shirt-ticket";

        CareerKicker(file,BiographyText("Hemline   /   Manufacturer’s register","Кромка   /   Реестр фабрики"),Burgundy);
        Rule(file,Burgundy,2);
        BoldLabel(file,ShirtVerdict(item.Finding),23,Ink).Name = "shirt-finding";
        if (item.Trace is { } checkedAt)
        {
            var batch = checkedAt.Document!.Batch is { } id
                ? $"{checkedAt.Document.Season}   /   {id.ToString("N")[..8].ToUpperInvariant()}" : "—";
            PrintLine(file,LongDate(checkedAt.On),batch);
        }
        OverviewLabel(file,ShirtEvidence(item),18,Ink);
        if (item.Kit is { } kit)
        {
            SeasonLink(file,KitHeadline(kit),"kit-record",() => OpenLifeSource(kit.Record));
            SeasonLink(file,PlayerLabel(kit.Player),"kit-player",() =>
            {
                SelectCourtPage(false);
                _sportBook = kit.Player.Figure();
                ReadPaper(_journalDesk,"sport");
                FocusCareer("sport-book-people");
            });
        }
        else if (item.Trace?.Document?.Source == ShirtSource.EquipmentIssue && item.Transfer == null)
        {
            var label = BiographyText("Check the club return book · 1 h", "Сверить с книгой возврата клуба · 1 ч");
            var enquiry = SeasonLink(file,label,"kit-check",() => RunCareerAction(() =>
                KitConclusion(_simulator.CheckKitRoom(item)),"kit-record"));
            if (!item.CanCheckKit)
            {
                var why = item.Counter != null ? BiographyText("Available at the home club","Доступно в городе клуба")
                    : BiographyText("You need one free hour","Нужен свободный час");
                SetAvailability(enquiry,why);
                OverviewLabel(file,why,17,Burgundy);
            }
        }
        Rule(file,RuleInk,1);
        var (low,high) = item.Guide;
        PrintLine(file,BiographyText("Guide only · no guaranteed sale","Ориентир без гарантии продажи"),
            Money(low) + " – " + Money(high)).Name = "shirt-guide";
        OverviewLabel(file,item.Market == null ? BiographyText("No ticket auction result yet.","Итога торгов за билет пока нет.")
            : item.Market.Buyer == null ? BiographyText("Less interest. Ticket unsold.","Спрос ниже. Билет не продан.")
            : BiographyText("More interest. Ticket sold for ","Спрос выше. Билет продан за ") + Money(item.Market.Amount),17,MutedInk);
        if (item.Transfer == null && item.Shelf.Recent > 0)
        {
            var count = item.Shelf.Recent;
            var reset = item.Shelf.ReviewOn is { } day
                ? BiographyText("   ·   Review from ","   ·   Пересмотр с ")+MatchDate(day) : "";
            var note = OverviewLabel(file,BiographyText(
                $"Bought in this category in 90 days · {count}. ",
                $"Куплено в этой категории за 90 дней · {count}. ")+
                (count == 1 ? BiographyText("Lower estimate for a similar item.","Похожую вещь оценивают ниже.")
                    : BiographyText("No more space on the rack.","На полке нет места."))+reset,17,Burgundy);
            note.Name = "shirt-supply";
            note.SetMeta("recent",count);
            if (item.Trace?.Document is { } doc)
            {
                var normal = ShirtTransfer.Price(piece,item.On,doc,ticket,item.Market);
                note.SetMeta("normal",normal);
                if (normal > 0 && count == 1 && _simulator.ShirtOffer(ticket.Id,piece.Claim) is { Reason:null } bid)
                    note.Text += BiographyText("   ·   Offer with and without stock ","   ·   Выкуп сейчас и без запаса ")+
                        Money(bid.Price)+" / "+Money(normal);
            }
        }
        if (item.Finding == ShirtFinding.Contradicted)
            OverviewLabel(file,item.Owner == null
                ? BiographyText("Listing withdrawn.","Продавец снял вещь с продажи.")
                : BiographyText("The shirt stays with you. No refund.","Футболка остаётся у вас. Возврата денег нет."),18,Burgundy);
        Rule(file,RuleInk,1);
        PrintLine(file,BiographyText("Personal funds · free time","Личные деньги · свободное время"),
            Money(item.Balance) + "   /   " + CareerUi("hours-short",item.Hours));
        ShirtActions(file,item);
        if (item.Purchase != null || item.Trace != null)
        {
            Rule(file,RuleInk,1);
            var receipts = Columns(file,8);
            void History(ShirtSlip slip, string label)
            {
                if (slip == null) return;
                RoomLink(receipts,label + "   /   " + Money(slip.Piece.Due(slip.Action)),() =>
                {
                    _storyOwner = career.CharacterId;
                    _storyFilter = StoryKind.Life;
                    _storySelection = slip.Record;
                    ReadPaper(_journalDesk,"career-path");
                    FocusCareer("career-path-events");
                }).Name = "shirt-record-" + slip.Action;
            }
            History(item.Trace,BiographyText("Search receipt","Чек проверки"));
            History(item.Purchase,BiographyText("Purchase receipt","Чек покупки"));
        }
        SecondHandTable(file,item);
        if (held.Length > 0) ShirtCollection(page,held,career,item,Select);
    }

    private string SaleTitle(ShirtTransfer sale)=>BiographyText("Shirt sold","Продажа футболки")+" · "+
        sale.Serial.ToString("N")[..8].ToUpperInvariant();

    private void SecondHandTable(VBoxContainer file,ShirtInspection item)
    {
        if (item.Purchase==null) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        Rule(file,RuleInk,1);
        if (item.Transfer is { } past)
        {
            if (past.Comparison is { } source && _world.Career?.ShirtTransfers?.Find(t=>t.Receipt==source) is { } prior)
            {
                var note = OverviewLabel(file,T("Previous intake in this category · ","Прежняя покупка в этой категории · ")+
                    LongDate(prior.On)+T("   /   Reduced offer","   /   Сниженная цена выкупа"),17,Burgundy);
                note.Name = "shirt-comparable";
                note.SetMeta("prior",source.Value.ToString("D"));
                RoomLink(file,T("Earlier receipt · ","Прежний чек · ")+prior.Serial.ToString("N")[..8].ToUpperInvariant(),
                    ()=>SectionJournal(source)).Name="shirt-prior-sale";
            }
            RoomLink(file,SaleTitle(past)+"   /   +"+Money(past.Paid),()=>SectionJournal(past.Receipt))
                .Name="shirt-sale-source";
            return;
        }
        var offer=_simulator.ShirtOffer(item.Ticket.Id,item.Piece.Claim);
        if (offer==null) return;
        var book=offer.Book;
        CareerKicker(file,T("SECOND-HAND TABLE    /    WED & SAT","СКУПКА    /    СР И СБ"),Burgundy);
        var head=PrintLine(file,T("Buying fund","Касса скупки"),Money(book.Cash));
        head.Name="shirt-till";
        head.TooltipText=T($"Opening {TurnstileBook.Capital} · match stalls +{book.Gates} · primary sales +{book.Margin} · pitch −{book.Space} · purchases −{book.Outlay}",
            $"На старте {TurnstileBook.Capital} · матчи +{book.Gates} · продажи +{book.Margin} · место −{book.Space} · закупки −{book.Outlay}");
        if (offer.Reason!=null)
        {
            var reason=offer.Reason switch
            {
                ResaleBlock.SameDay=>T("No same-day resale.","В день покупки приёма нет."),
                ResaleBlock.Unchecked=>T("A register search is required before resale.","Перед продажей нужен поиск по реестру."),
                ResaleBlock.Contradicted=>T("Conflicting paperwork. No offer.","Документы расходятся. Приёма нет."),
                ResaleBlock.Local=>T("Only in person in the club’s city.","Только лично в городе клуба."),
                ResaleBlock.Stocked=>T("Two similar shirts already accepted. Keep it or return after review.",
                    "Две похожие футболки уже приняли. Оставьте вещь у себя или вернитесь после пересмотра."),
                ResaleBlock.Booked=>T("Today’s intake is full.","Сегодня больше не принимают."),
                ResaleBlock.Closed=>T("The table is closed today.","Сегодня прилавок закрыт."),
                ResaleBlock.NoHour=>T("You need a free hour.","Нужен свободный час."),
                _=>T("Buying suspended. The next home match may replenish the fund.",
                    "Не хватает денег на закупку. Следующий домашний матч может пополнить кассу.")
            };
            OverviewLabel(file,reason,17,MutedInk).Name="shirt-refusal";
            return;
        }
        var actions=ColumnBody(file);
        var review=ColumnBody(file);
        review.Hide();
        string price=Money(offer.Price);
        RoomLink(actions,T($"Review sale · {price} · 1 h",$"Условия продажи · {price} · 1 ч"),()=>
        {
            actions.Hide();
            ClearChildren(review);
            review.Show();
            OverviewLabel(review,T("The shop takes the shirt. Your match admission and old receipts remain in the journal.",
                "Футболка перейдёт магазину. В дневнике останутся посещение и прежние чеки."),17,Ink);
            var total = item.Piece.Ask + ShirtPiece.ResearchFee;
            var net = offer.Price-total;
            var difference = PrintLine(review,T("Net after purchase and search","Итог с учётом покупки и проверки"),
                (net>0?"+":"")+Money(net));
            difference.Name = "shirt-net";
            difference.SetMeta("net",net);
            PrintLine(review,T("After sale","После продажи"),Money(item.Balance+offer.Price));
            var buttons=Columns(review,8);
            var cancel=RoomLink(buttons,T("Keep it","Оставить себе"),()=>
            {
                review.Hide();
                actions.Show();
                FocusCareer("shirt-sell");
            });
            cancel.Name="shirt-keep";
            RoomLink(buttons,T("Sell for ","Продать за ")+price,()=>RunCareerAction(()=>
            {
                var receipt=_simulator.SellShirt(offer);
                _ticketChoice=item.Ticket.Id;
                return SaleTitle(receipt)+" · +"+price;
            },"shirt-sale-source")).Name="shirt-sell-confirm";
            cancel.GrabFocus();
        }).Name="shirt-sell";
    }

    private void ShirtPair(VBoxContainer target, ShirtInspection viewed, Guid other, Button origin)
    {
        ClearChildren(target);
        string T(string en,string ru)=>BiographyText(en,ru);
        (ShirtInspection Current,ShirtInspection Owned) pair;
        try { pair = _simulator.CompareShirts(viewed,other); }
        catch (InvalidOperationException)
        {
            ReadPaper(_journalDesk,"shirt-counter");
            return;
        }
        var close = RoomLink(target,T("Back to collection","К списку коллекции"),() =>
        {
            ClearChildren(target);
            target.Hide();
            origin.GrabFocus();
        },arrow:false);
        close.Name = "shirt-pair-close";
        var row = Columns(target,16);
        void Card(ShirtInspection entry,string key,string title)
        {
            var side = ColumnBody(row);
            side.Name = "shirt-pair-"+key;
            var stub = entry.Ticket;
            var match = _world.Fixtures.Single(f=>f.Id==stub.Fixture);
            var team = _world.Clubs[stub.Away ? match.AwayClubId : match.HomeClubId];
            var piece = entry.Piece;
            side.SetMeta("serial",piece.Serial.ToString("D"));
            side.SetMeta("club",team.Id.Value.ToString("D"));
            var item = Columns(side,12);
            ShirtDrawing(item,piece,team.Id);
            var record = ColumnBody(item);
            CareerKicker(record,title+"   /   "+piece.Mark(),Burgundy);
            EditorialLabel(record,ShirtLabel(piece.Claim),24,Ink);
            OverviewLabel(record,ClubTableName(team.Id)+"   /   "+piece.Season,18,Ink);
            OverviewLabel(record,ShirtVerdict(entry.Finding),17,MutedInk);
            var score = match.Result is { } result ? $"   {result.HomeGoals}–{result.AwayGoals}" : "";
            OverviewLabel(side,MatchDate(stub.Acquired)+"   /   "+FixtureLabel(match)+score,17,Ink);
            PrintLine(side,T("Condition","Сохранность"),$"{piece.Condition(entry.On)} / 100");
            if (entry.Purchase is { } purchase)
                PrintLine(side,MatchDate(purchase.On)+T("   ·   Paid","   ·   Куплено"),Money(piece.Ask));
            else PrintLine(side,T("Asking price","Цена продавца"),Money(piece.Ask));
            if (entry.Trace is { } trace)
                PrintLine(side,MatchDate(trace.On)+T("   ·   Search","   ·   Проверка"),Money(ShirtPiece.ResearchFee));
            else PrintLine(side,T("Search","Проверка"),"—");
            if (entry.Transfer is { } sale)
                PrintLine(side,MatchDate(sale.On)+T("   ·   Sold","   ·   Продано"),Money(sale.Paid));
            else if (entry.Finding != ShirtFinding.Contradicted)
                PrintLine(side,T("Estimate only","Ориентир"),Money(entry.Guide.Low)+" – "+Money(entry.Guide.High));
            else PrintLine(side,T("Withdrawn","Снято с продажи"),"—");
            OverviewLabel(side,ShirtEvidence(entry),17,MutedInk);
        }
        Card(pair.Current,"current",T("Selected","Выбрано"));
        row.AddChild(new VSeparator { MouseFilter=MouseFilterEnum.Ignore });
        Card(pair.Owned,"owned",T("In my collection","В коллекции"));
        target.Show();
        close.GrabFocus();
    }

    private void ShirtCollection(VBoxContainer page, ShirtSlip[] owned, PersonalCareer career, ShirtInspection viewed,
        Action<Guid,ShirtClaim> select)
    {
        const int pageSize = 3;
        var evidence = career.ShirtSlips!.Where(s => s.Action == ShirtAction.Trace)
            .ToDictionary(s => s.Piece.Serial,s => s.Piece.Assess(s.Document,career.KitProof(s.Piece.Serial)));
        ShirtFinding Finding(ShirtSlip s) => evidence.GetValueOrDefault(s.Piece.Serial);
        var uncertain = owned.Where(s => Finding(s) != ShirtFinding.Supported).ToArray();
        var shelf = DocumentSurface(page,"receipt",Newsprint);
        var heading = Columns(shelf);
        CareerKicker(heading,BiographyText($"My collection   /   {owned.Length}",$"Личная коллекция   /   {owned.Length} шт."),Burgundy)
            .SizeFlagsHorizontal = SizeFlags.ExpandFill;
        bool filter = false;
        int offset = 0;
        Button prev = null, next = null;
        var list = ColumnBody(shelf);
        var pair = ColumnBody(shelf);
        pair.Name = "shirt-comparison";
        pair.Hide();
        var toggle = RoomLink(heading,BiographyText("Without supporting records","Без подтверждения"),() =>
        {
            filter = !filter;
            offset = 0;
            Refresh();
        },arrow:false);
        toggle.Name = "shirt-unconfirmed";
        toggle.ToggleMode = true;
        prev = RoomLink(heading,"←",() => { offset -= pageSize; Refresh(); },arrow:false);
        next = RoomLink(heading,"→",() => { offset += pageSize; Refresh(); },arrow:false);
        prev.Name = "shirt-newer";
        next.Name = "shirt-older";
        void Refresh()
        {
            ClearChildren(pair);
            pair.Hide();
            ClearChildren(list);
            var entries = filter ? uncertain : owned;
            prev.Visible = next.Visible = entries.Length > pageSize;
            prev.Disabled = offset == 0;
            next.Disabled = offset + pageSize >= entries.Length;
            if (entries.Length == 0)
                OverviewLabel(list,BiographyText("All owned shirts have supporting records.",
                    "На все футболки в коллекции найдены подтверждающие документы."),18,Ink);
            foreach (var slip in entries.Skip(offset).Take(pageSize))
            {
                Rule(list,RuleInk,1);
                var line = Columns(list);
                var label = LongDate(slip.On) + "   /   " + ShirtLabel(slip.Piece.Claim) + "   № " + slip.Piece.Mark();
                var link = RoomLink(line,label,() => select(slip.Ticket,slip.Piece.Claim));
                link.Name = "shirt-owned-" + slip.Piece.Mark();
                link.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                PrintLine(ColumnBody(line),ShirtVerdict(Finding(slip)),$"{slip.Piece.Condition(_world.CurrentDate)} / 100");
                if (viewed.Piece.Serial != slip.Piece.Serial)
                {
                    Button compare = null;
                    compare = RoomLink(line,BiographyText("Compare","Сравнить"),
                        ()=>ShirtPair(pair,viewed,slip.Piece.Serial,compare),arrow:false);
                    compare.Name = "shirt-compare-"+slip.Piece.Mark();
                }
            }
        }
        Refresh();
    }

    private void ShirtActions(VBoxContainer file, ShirtInspection item)
    {
        var options = ColumnBody(file);
        var review = ColumnBody(file);
        review.Hide();
        string focus = "shirt-choice-" + item.Piece.Claim;
        foreach (var action in Enum.GetValues<ShirtAction>())
        {
            if (item.Block(action) is ShirtBlock.Done or ShirtBlock.Withdrawn) continue;
            bool buying = action == ShirtAction.Purchase;
            string label = buying ? BiographyText("Buy shirt","Купить футболку") : BiographyText("Check the register","Проверить реестр");
            int cost = item.Piece.Due(action);
            label += "   /   " + Money(cost) + BiographyText(" · 1 h"," · 1 ч");
            if (item.Block(action) is { } blocked)
            {
                string reason = blocked switch
                {
                    ShirtBlock.Elsewhere => BiographyText("Return to the club’s city","Вернитесь в город клуба"),
                    ShirtBlock.Adult => BiographyText("Adults only","Только с 18 лет"),
                    ShirtBlock.NoTime => BiographyText("No free hour","Нет свободного часа"),
                    _ => BiographyText("Insufficient funds","Не хватает денег")
                };
                OverviewLabel(options,label + "   ·   " + reason,18,MutedInk);
                continue;
            }
            var key = "shirt-" + action;
            RoomLink(options,label,() =>
            {
                options.Hide();
                ClearChildren(review);
                review.Show();
                OverviewLabel(review,buying
                    ? BiographyText("Final sale. No refund if the claim fails.","При покупке вы принимаете риск. Возврата денег нет.")
                    : BiographyText("Search fee applies even if the files are missing.","Поиск оплачивается, даже если записей не окажется."),18,Ink);
                PrintLine(review,BiographyText("Balance afterwards","Останется на счёте"),Money(item.Balance-cost));
                var buttons = Columns(review);
                var submit = RoomLink(buttons,label,() => RunCareerAction(() =>
                {
                    var slip = _simulator.ConfirmShirt(item,action);
                    _ticketChoice = item.Ticket.Id;
                    return ShirtHeadline(slip);
                },focus),arrow:false);
                submit.Name = "shirt-confirm";
                PrimaryStyle(submit);
                var cancel = RoomLink(buttons,BiographyText("Cancel","Отмена"),() =>
                {
                    review.Hide();
                    options.Show();
                    FocusCareer(key);
                },arrow:false);
                cancel.Name = "shirt-cancel";
                cancel.GrabFocus();
            }).Name = key;
        }
    }

    // A native catalogue diagram, not a purported match photograph. Use the same
    // inks, number type and ticket stock as the rest of the club's printed records.
    private void ShirtDrawing(Container parent, ShirtPiece piece, ClubId club)
    {
        var drawing = new Control { Name = "shirt-diagram", CustomMinimumSize = new Vector2(196,196),
            MouseFilter = MouseFilterEnum.Ignore, AccessibilityName = BiographyText("Kit drawing","Схема формы") };
        parent.AddChild(drawing);
        var palette = TerraceDesign.PaletteFor(club);
        var cloth = TerracePresentation.FieldInkFor(club) switch
        {
            "yellow" => TerracePresentation.AccentFor(club),
            "black_white" or "burgundy" => palette.Deep,
            _ => palette.Accent
        };
        var trim = TerraceDesign.RelativeLuminance(cloth) > .42f ? Ink : new Color("f5ead0");
        drawing.Draw += () =>
        {
            drawing.DrawSetTransform(Vector2.Zero,0,Vector2.One * 1.25f);
            Vector2[] cut = [new(59,10),new(42,14),new(5,37),new(22,67),new(38,59),new(35,145),
                new(121,145),new(118,59),new(134,67),new(151,37),new(114,14),new(97,10),
                new(89,18),new(67,18),new(59,10)];
            drawing.DrawColoredPolygon(cut[..^1],cloth);
            drawing.DrawPolyline(cut,Ink,2,true);
            drawing.DrawPolyline([new(57,12),new(67,22),new(89,22),new(99,12)],trim,5,true);
            drawing.DrawLine(new(10,36),new(25,63),trim,5,true);
            drawing.DrawLine(new(146,36),new(131,63),trim,5,true);
            drawing.DrawLine(new(37,139),new(119,139),trim,2);
            drawing.DrawString(_displayFont,new(36,100),piece.Number.ToString(UiCulture),
                HorizontalAlignment.Center,84,55,trim);
            drawing.DrawString(_figureFont,new(37,124),piece.Season.ToString(UiCulture),
                HorizontalAlignment.Center,82,16,trim);
        };
    }
}
