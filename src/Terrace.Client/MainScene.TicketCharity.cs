using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private Guid _ticketChoice;
    private StubReserve _stubRule;
    private CourtPurpose _stubPurpose;
    private Guid _purposeStub;

    private string CourtUse(CourtPurpose choice) => choice switch
    {
        CourtPurpose.Football => BiographyText("Football","Футбол"),
        CourtPurpose.Fitness => BiographyText("Fitness","ОФП"),
        _ => BiographyText("Either","Любое")
    };

    private string StubHeadline(PersonalCareer career, EventId id)
    {
        if (career.Charity.Grants.Find(g => g.Record == id) is { } seat)
            return BiographyText("Sponsored session", "Занятие за счёт фонда") + " · " + Money(seat.Paid(career.Charity.Venue));
        var lot = career.Charity.Auctions.First(a => a.Registration == id || a.Result?.Record == id);
        return lot.Registration == id ? BiographyText("Ticket offered for charity", "Билет на благотворительных торгах")
            : lot.Result.Buyer == null ? BiographyText("Ticket unsold", "Билет не продан")
            : BiographyText("Paid to the court fund", "Зачислено в фонд площадки") + " · " + Money(lot.Result.Amount);
    }

    private void BuildTicketCharity(VBoxContainer page, PersonalCareer career, Character supporter)
    {
        var list = _simulator.PersonalTickets();
        if (list.Count == 0) return;
        int index = list.ToList().FindIndex(t => t.Stub.Id == _ticketChoice);
        if (index < 0) index = Math.Max(0, list.ToList().FindIndex(t => t.Latest is { Result: null }));
        var entry = list[index];
        var stub = entry.Stub;
        if (_purposeStub != stub.Id)
        {
            _purposeStub = stub.Id;
            _stubPurpose = CourtPurpose.AnyClass;
        }
        var today = _world.CurrentDate;
        var fund = career.Charity;
        var game = _world.Fixtures.Single(f => f.Id == stub.Fixture);
        var stamp = _world.PassportStamps.Single(s => s.CharacterId == supporter.Id && s.HistoryId == stub.Stamp);
        var row = Columns(page,12);
        var box = DocumentSurface(row,"ticket",Sheet,1.15f,18,14);
        var book = DocumentSurface(row,"receipt",Newsprint,1,18,14);
        void Choose(int n, StubReserve rule, string key)
        {
            _ticketChoice = list[n].Stub.Id;
            _stubRule = rule;
            ReadPaper(_journalDesk,"ticket-box");
            FocusCareer(key);
        }
        var tabs = Columns(box);
        var heading = CareerKicker(tabs,BiographyText($"Stubs   /   {index+1} of {list.Count}",$"Корешки   /   {index+1} из {list.Count}"),Burgundy);
        heading.Name = "stub-heading";
        heading.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        if (list.Count > 1)
        {
            var choice = new OptionButton { Name = "stub-choose", FitToLongestItem = false, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            foreach (var item in list)
            {
                var place = item.Owner == supporter.Id ? BiographyText("Mine","У меня") : BiographyText("Transferred","Передан");
                choice.AddItem($"{MatchDate(item.Stub.Acquired)}  /  {place}");
            }
            tabs.AddChild(choice);
            choice.Select(index);
            choice.ItemSelected += n => Choose((int)n,StubReserve.Open,"stub-choose");
        }
        string score = game.Result is { } result ? $"   {result.HomeGoals}–{result.AwayGoals}" : "";
        MemberPrint(box,"stub-picture",StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(_world.GroundIdOf(game)?.Value)),
            $"{MatchDate(stub.Acquired)}   /   {Terrace.Application.PilotNames.Ground(_world.GroundIdOf(game), stamp.Ground).In(_russian)}",FixtureLabel(game)+score,128,26);
        PrintLine(box,BiographyText("Used admission","Использованный билет"),"№ " + stub.Id.ToString("N")[..10].ToUpperInvariant());
        PrintLine(box,BiographyText("Condition","Сохранность"),$"{stub.Condition(today)} / 100");
        OverviewLabel(box,stub.Away
            ? BiographyText("Away package and stamp. Ticket issuer unconfirmed.","Оплачен выезд, есть штамп. Кто выпустил билет, неизвестно.")
            : BiographyText("Home ticket. Personal order and match stamp on file.","Домашний билет. Сохранились личный заказ и штамп матча."),18,Ink);
        if (stub.FirstVisit)
            BoldLabel(box,BiographyText("First visit to this ground","Первый матч на этом стадионе"),18,Burgundy);
        PrintLine(box,LongDate(stub.Acquired),CharacterName(stub.FirstOwner));
        if (entry.Latest?.Result?.Buyer is { } buyer)
            PrintLine(box,LongDate(entry.Latest.Ends()),CharacterName(buyer),Burgundy).Name = "stub-owner";
        var links = Columns(box);
        RoomLink(links,BiographyText("Original order","Личный заказ"),() =>
        {
            _storyOwner = career.CharacterId;
            _storyFilter = StoryKind.Matches;
            _storySelection = career.Trips.Single(t => t.Id == stub.Admission).BookedId;
            ReadPaper(_journalDesk,"career-path");
        }).Name = "stub-order";
        RoomLink(links,BiographyText("Find stamp","Найти штамп"),() =>
        {
            ReadPaper(_journalDesk,"travel-book");
            _showStoryStamp?.Invoke(stub.Fixture);
        }).Name = "stub-passport";

        RoomLink(links,BiographyText("Shirts","Футболки"),() =>
        {
            _ticketChoice = stub.Id;
            ReadPaper(_journalDesk,"shirt-counter");
            FocusCareer("shirt-choice-" + _shirtClaim);
        }).Name = "stub-shirts";
        if (TicketGiftDesk(box,book,entry,career)) return;
        var club = _world.Clubs[supporter.ClubAffinity];
        CareerKicker(book,BiographyText("Local charity auction","Благотворительные торги"),Burgundy);
        EditorialLabel(book,BiographyText("A place on the court","Место на площадке"),27,Ink);
        OverviewLabel(book,BiographyText(
            $"The {AtlasCityLabel(club.City)} fund pays only for local residents’ places in staffed classes.",
            $"{AtlasCityLabel(club.City)} · Фонд оплачивает местным жителям только занятия с тренером."),18,Ink);
        var rate = _world.EconomyAt(club.Id,today).Materials;
        PrintLine(book,BiographyText("Fees today · football / fitness","Сегодня · футбол / подготовка"),
            Money(CourtSlot.Cost(CourtClass.Football,rate)) + " / " + Money(CourtSlot.Cost(CourtClass.Fitness,rate)));
        PrintLine(book,BiographyText("Received / spent","Поступило / оплачено"),
            Money(fund?.Received() ?? 0m) + " / " + Money(fund?.Spent() ?? 0m));
        PrintLine(book,BiographyText("Restricted balance","Остаток фонда"),Money(fund?.Balance() ?? 0m),Burgundy).Name = "stub-balance";
        if (fund != null && fund.Auctions.Exists(a => a.Purpose != CourtPurpose.AnyClass))
        {
            var amounts = Enum.GetValues<CourtPurpose>().Select(p => CourtUse(p) + " " + Money(fund.Balance(p)));
            OverviewLabel(book,string.Join("    /    ",amounts),17,Ink).Name="stub-accounts";
        }
        Rule(book,Ink,2);
        if (entry.Latest is { } lot)
        {
            var bids = lot.Offers(_world.RandomSeed,today,fund.Auctions).OrderByDescending(b => b.Amount).ThenBy(b => b.On).ToList();
            var status = lot.Result == null ? BiographyText("Closes","Торги до")
                : lot.Result.Buyer == null ? BiographyText("Unsold","Не продан") : BiographyText("Transferred","Передан");
            BoldLabel(book,status + "   /   " + LongDate(lot.Ends()),20,Burgundy).Name = "stub-lot";
            PrintLine(book,BiographyText("Classes funded","На какие занятия"),CourtUse(lot.Purpose)).Name="stub-purpose";
            PrintLine(book,BiographyText("Reserve","Минимум"),Money(stub.Floor(lot.Listed,lot.Reserve)));
            PrintLine(book,BiographyText("Offers / highest","Ставок / лучшая"),bids.Count == 0 ? "0 / —" : $"{bids.Count} / {Money(bids[0].Amount)}");
            if (lot.Result?.Buyer != null)
                PrintLine(book,BiographyText("Credited to project","Зачислено в фонд"),Money(lot.Result.Amount)).Name = "stub-credit";
            if (bids.Count > 0 && entry.Block != null)
            {
                Rule(book,RuleInk,1);
                CareerKicker(book,BiographyText("Highest offers","Лучшие ставки"),Burgundy);
                foreach (var bid in bids.Take(3))
                    PrintLine(book,OverviewDate(bid.On) + "   /   " + CharacterName(bid.Collector),Money(bid.Amount));
            }
        }
        if (entry.Block == null)
        {
            BoldLabel(book,BiographyText("Fund a place","Оплатить место на занятии"),18,Ink);
            var uses = Columns(book);
            foreach (var target in Enum.GetValues<CourtPurpose>())
            {
                string key = "stub-use-" + target;
                var button = RoomLink(uses,CourtUse(target),() =>
                {
                    _stubPurpose = target;
                    Choose(index,_stubRule,key);
                },arrow:false);
                button.Name = key;
                button.ToggleMode = true;
                button.SetPressedNoSignal(_stubPurpose == target);
                StyleIndexEntry(button);
                button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            }
            PrintLine(book,BiographyText("Guide only","Ориентир цены"),Money(stub.Estimate(today)));
            BoldLabel(book,BiographyText("Minimum offer","Минимальная ставка"),18,Ink);
            var rules = Columns(book);
            foreach (var choice in Enum.GetValues<StubReserve>())
            {
                var key = "stub-rule-" + choice;
                var button = RoomLink(rules,Money(stub.Floor(today,choice)),() => Choose(index,choice,key),arrow:false);
                button.Name = key;
                button.ToggleMode = true;
                button.SetPressedNoSignal(_stubRule == choice);
                StyleIndexEntry(button);
                button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            }
            OverviewLabel(book,BiographyText(
                "Three days. If sold, the stub goes to the buyer. All proceeds stay in the chosen account until it can pay for a place. You keep the stamp.",
                "Торги идут три дня. При продаже корешок получит покупатель. Вся выручка останется на выбранном счёте, пока не хватит на место. Штамп останется у вас."),17,Ink);
            var submit = RoomLink(book,BiographyText("Offer from ","Выставить от ") + Money(stub.Floor(today,_stubRule)) +
                BiographyText(" · 1 h"," · 1 ч"),() => RunCareerAction(() =>
            {
                _simulator.OfferTicketForCharity(stub.Id,_stubRule,_stubPurpose);
                _stubPurpose = CourtPurpose.AnyClass;
                _ticketChoice = stub.Id;
                _stubRule = StubReserve.Open;
                return BiographyText("Ticket listed.","Билет выставлен.");
            },"stub-order"));
            submit.Name = "stub-offer";
            PrimaryStyle(submit);
        }
        else if (entry.Block != StubBlock.Transferred && entry.Latest is not { Result: null })
            OverviewLabel(book,entry.Block switch
            {
                StubBlock.Cooling => BiographyText("Offer again from ","Повторно выставить с ") + LongDate(entry.Latest.Ends().AddDays(StubAuction.Wait)),
                StubBlock.Adult => BiographyText("Only adults can list items.","Выставлять лоты можно с 18 лет."),
                StubBlock.Elsewhere => BiographyText("Return to your home court.","Вернитесь в город клуба."),
                StubBlock.NoHour => BiographyText("One free hour needed.","Нужен свободный час."),
                StubBlock.Calendar => BiographyText("No closing date.","Нет даты закрытия."),
                _ => BiographyText("Another lot is still open.","Дождитесь закрытия другого лота.")
            },18,Burgundy);
        if (fund is { Grants.Count: > 0 })
        {
            Rule(box,RuleInk,1);
            PrintLine(box,BiographyText("Places paid for","Оплачено мест"),fund.Grants.Count.ToString(UiCulture)).Name = "stub-places";
            foreach (var seat in fund.Grants.AsEnumerable().Reverse().Take(3))
            {
                var slot = CourtSlot.At(fund.Venue,seat.Day)!.Value;
                PrintLine(box,MatchDate(seat.Day) + "   /   " + CourtTitle(slot.Class),
                    CourtUse(seat.Purpose) + "   ·   " + Money(seat.Paid(fund.Venue)));
            }
        }
    }
}
