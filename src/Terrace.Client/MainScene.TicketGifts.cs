using Godot;
using System;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private string GiftHeading(TicketGift gift) => BiographyText("Ticket donated to ", "Билет передан в музей группы ") + OrganizationName(gift.Group);

    private bool TicketGiftDesk(VBoxContainer card, VBoxContainer terms, StubInspection entry, PersonalCareer career)
    {
        if (entry.Donation is { } past)
        {
            PrintLine(card,LongDate(past.On),OrganizationName(past.Group),Burgundy).Name = "stub-museum-owner";
            CareerKicker(terms,BiographyText("Gift receipt","Дарственная"),Burgundy);
            EditorialLabel(terms,OrganizationName(past.Group),26,Ink);
            PrintLine(terms,BiographyText("Accession","Поступление"),LongDate(past.On));
            PrintLine(terms,BiographyText("Condition on transfer","Состояние при передаче"),$"{past.Stub.Condition(past.On)} / 100");
            PrintLine(terms,BiographyText("Payment","Оплата"),Money(0));
            Rule(terms,RuleInk,1);
            OverviewLabel(terms,BiographyText(
                "The group owns the stub and decides when to exhibit it. Your personal order, stamp and notes stay private.",
                "Корешок принадлежит группе. Она выбирает, когда его выставить. Заказ, штамп и ваши заметки остались в личном архиве."),18,Ink);
            RoomLink(terms,BiographyText("My record","Запись в биографии"),() =>
            {
                _storyOwner = career.CharacterId;
                _storyFilter = StoryKind.Life;
                _storySelection = past.Receipt;
                ReadPaper(_journalDesk,"career-path");
            }).Name = "stub-donation-record";
            return true;
        }

        if (entry.Owner != career.CharacterId || entry.Latest is { Result: null }) return false;
        var museums = _simulator.TicketMuseums(entry.Stub.Id);
        if (museums.Count == 0) return false;
        Rule(card,RuleInk,1);
        var menu = new VBoxContainer { Name = "stub-museums" };
        var review = new VBoxContainer { Name = "stub-review", Visible = false };
        card.AddChild(menu);
        terms.AddChild(review);
        CareerKicker(menu,BiographyText("Give the stub to a museum","Подарить корешок музею"),Burgundy);
        foreach (var group in museums)
        {
            var choose = RoomLink(menu,OrganizationName(group.Id),() =>
            {
                ClearChildren(review);
                menu.Hide();
                review.Show();
                var otherTerms = terms.GetChildren().OfType<Control>().Where(c => c != review && c.Visible).ToArray();
                foreach (var field in otherTerms) field.Hide();
                CareerKicker(review,BiographyText("Gift to a museum","Передача в музей"),Burgundy);
                EditorialLabel(review,OrganizationName(group.Id),26,Ink);
                PrintLine(review,BiographyText("Match date","Дата матча"),LongDate(entry.Stub.Acquired));
                PrintLine(review,BiographyText("Received on","Дата передачи"),LongDate(_world.CurrentDate));
                PrintLine(review,BiographyText("Payment","Оплата"),Money(0));
                Rule(review,RuleInk,1);
                OverviewLabel(review,BiographyText(
                    "The museum keeps the stub permanently and may exhibit it anonymously. No payment. The group receives no personal notes or order details.",
                    "Корешок навсегда перейдёт в музей. Группа сможет выставить его без имени дарителя. Записи и детали заказа останутся у вас. Оплаты нет."),18,Ink);
                var actions = Columns(review);
                var cancel = RoomLink(actions,BiographyText("Keep it","Оставить себе"),() =>
                {
                    review.Hide();
                    foreach (var field in otherTerms) field.Show();
                    menu.Show();
                    FocusCareer("stub-gift-" + group.Id.Value.ToString("N"));
                },arrow:false);
                cancel.Name = "stub-keep";
                var give = RoomLink(actions,BiographyText("Donate · 1 h","Передать в дар · 1 ч"),() => RunCareerAction(() =>
                {
                    var transfer = _simulator.DonateTicket(entry.Stub.Id,group.Id);
                    _ticketChoice = transfer.Stub.Id;
                    _stubRule = StubReserve.Open;
                    return GiftHeading(transfer);
                },"stub-donation-record"));
                give.Name = "stub-donate";
                PrimaryStyle(give);
                FocusCareer("stub-keep");
            });
            choose.Name = "stub-gift-" + group.Id.Value.ToString("N");
        }
        return false;
    }

    private string MuseumStubLabel(MuseumTicket ticket) =>
        BiographyText("Ticket · ","Билет · ") + MatchDate(ticket.Used);

    private void ShowMuseumTicket(MuseumTicket ticket)
    {
        var match = _world.Fixtures.Single(f => f.Id == ticket.Fixture);
        var (ground,city) = _world.VenueOf(match);
        var shown = _simulator.MuseumExhibitionsOf(ticket.Owner).Any(s => s.ClosedOn == null && s.ArtifactIds.Contains(ticket.Id));
        _museumTitle.Text = MuseumStubLabel(ticket);
        _museumKicker.Text = BiographyText("MEMBER GIFT","ДАР УЧАСТНИКА");
        _museumProvenance.Text = ticket.Away
            ? BiographyText("Away package · issuer uncertain","Выезд · эмитент билета неизвестен")
            : BiographyText("Home ticket · attendance confirmed","Домашний билет · посещение подтверждено");
        _museumCustody.Text = OrganizationName(ticket.Owner) + "   /   " +
            (shown ? BiographyText("On display","На выставке") : BiographyText("In storage","В хранилище"));
        var caseFile = DocumentSurface(_museumPlate,"ticket",Sheet,1,16,10);
        var image = StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(_world.GroundIdOf(match)?.Value));
        var print = MemberPrint(caseFile,"museum-gift-print",image,MatchDate(ticket.Used),FixtureLabel(match),124,25);
        print.GetParent().SetMeta("fixture_id",match.Id.Value.ToString("N"));
        var score = match.Result is { } result ? $"{result.HomeGoals}–{result.AwayGoals}" : "";
        PrintLine(caseFile,ground + " · " + AtlasCityLabel(city),score);
        PrintLine(caseFile,BiographyText("Condition","Сохранность"),$"{ticket.Condition(_world.CurrentDate)} / 100");
        PrintLine(caseFile,BiographyText("Inventory","Опись"),"№ " + ticket.Id.ToString("N")[..10].ToUpperInvariant());
        var open = RoomLink(caseFile,BiographyText("Match report","Открыть матч"),() => OpenMatchday(match.Id));
        open.Name = "museum-gift-match";
        SetMuseumPaper(ticket.Owner,ticket.Accession,ticket.Acquired,BiographyText("Gift receipt","Приём дара"));
        MuseumHeading(BiographyText("How it arrived","Как поступил билет"));
        OverviewLabel(_museumBody,BiographyText(
            $"A member used this ticket on {LongDate(ticket.Used)}. It entered the collection on {LongDate(ticket.Acquired)} in condition {ticket.Condition(ticket.Acquired)}/100.",
            $"Участник побывал на матче {LongDate(ticket.Used)}. Музей принял билет {LongDate(ticket.Acquired)}. Сохранность при передаче {ticket.Condition(ticket.Acquired)}/100."),18,Ink);
    }
}
