using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private string PassageText(string reason) => reason switch
    {
        CoastAgreement.Frozen => BiographyText(reason,"Ассоциации приостановили новые клубные обмены."),
        CoastAgreement.Closed => BiographyText(reason,"Новые поездки по обмену пока не разрешены."),
        CoastAgreement.Notice => BiographyText(reason,"К дате поездки приём заявок на въезд уже будет закрыт."),
        CoastAgreement.TooLate => BiographyText(reason,"Для разрешения на въезд нужно подать заявку за пять дней до матча."),
        _ => reason
    };

    private bool _coastView;

    private string GovernmentContact(CoastAgreement report) => report.Contact switch
    {
        DiplomaticContact.Cooperative => BiographyText("Cooperation","Сотрудничество"),
        DiplomaticContact.Strained => BiographyText("Strained relations","Напряжённые отношения"),
        _ => BiographyText("Regular contact","Обычные контакты")
    };

    private string Passage(VisitorRule rule) => rule switch
    {
        VisitorRule.Closed => BiographyText("New visits paused","Приём заявок закрыт"),
        VisitorRule.Permit => BiographyText("Permit · 5 days","Виза · 5 дней"),
        _ => BiographyText("Standard booking","Без визового сбора")
    };

    private string ClubAccord(CoastAgreement report) => report.ClubAccord
        ? BiographyText("In force","Действует") : BiographyText("Suspended","Приостановлено");

    private string CoastArchive(CoastAgreement report) =>
        BiographyText("Fictional agreement with Norhaven · ","Вымышленное соглашение с Норхейвеном · ") +
        MatchDate(report.Issued) + "\n" + GovernmentContact(report) + "   /   " + Passage(report.Entry) +
        BiographyText("\nClub exchange agreement · ","\nСоглашение о клубных обменах · ") + ClubAccord(report) +
        BiographyText("   /   From ","   /   С ") + MatchDate(report.Effective) + "\n" +
        BiographyText("Earlier travel bookings remain valid. A separate federation licence may still be required.",
            "Прежняя бронь транспорта сохраняется. Клубу по-прежнему может потребоваться лицензия федерации.");

    private void ShowCoastChronicle()
    {
        _coastView = true;
        _civicEdition = null;
        RefreshCivicDesk();
        OpenWorldPage(6);
    }

    private void BuildCoastPaper(CoastAgreement report)
    {
        var spread = Columns(_civicDesk,10);
        var print = WorldPhotograph(spread,"coast-print","world_station_platform",.87f,436,
            BiographyText("FICTIONAL AGREEMENT   /   TWO COASTS","ВЫМЫШЛЕННОЕ СОГЛАШЕНИЕ   /   ДВА БЕРЕГА"),
            GovernmentContact(report));
        print.Name = "coast-governments";
        print.SetMeta("source",report.Record.Value.ToString());
        var pending = report.Effective > _world.CurrentDate;
        OverviewLabel(print,BiographyText("Domestic pilot   /   Norhaven","Страна пилотной лиги   /   Норхейвен"),19,Sheet);
        OverviewLabel(print,BiographyText("Published · ","Объявлено · ") + MatchDate(report.Issued),18,Sheet);
        var desk = DocumentSurface(spread,"document",Sheet,1.13f,20,16);
        EditorialLabel(desk,(pending ? BiographyText("Notice · from ","Объявлено на ") :
            BiographyText("Terms from ","Условия с ")) + MatchDate(report.Effective),26,Burgundy).Name = "coast-date";
        if (pending && _world.CoastOn(_world.CurrentDate) is { } current)
            OverviewLabel(desk,BiographyText("Still in force · ","Пока действует · ") + Passage(current.Entry) +
                "   /   " + ClubAccord(current),17,MutedInk).Name = "coast-pending";
        PrintLine(desk,BiographyText("Visitor entry","Въезд болельщиков"),Passage(report.Entry));
        PrintLine(desk,BiographyText("Club exchange agreement","Соглашение ассоциаций"),ClubAccord(report));
        if (report.Entry == VisitorRule.Permit)
            OverviewLabel(desk,BiographyText("One fee per exchange · 18 to visit or 12 to host. Travellers must book at least five days ahead.",
                "Сбор за весь обмен · 18 за выезд или 12 за приём. Транспорт нужно оформить минимум за пять дней."),17,Ink);
        OverviewLabel(desk,BiographyText("Earlier bookings stand. The federation licence and the national match have separate rules.",
            "Прежняя бронь сохраняется. У лицензии федерации и матча сборных свои правила."),17,Ink);
        Rule(desk,Ink,2);
        BoldLabel(desk,BiographyText("SUPPORTER CONTACTS","КОНТАКТЫ БОЛЕЛЬЩИКОВ"),17,Burgundy);
        var owner = GetSelectedOrganization().Id;
        var attended = _simulator.InternationalProgramsOf(owner).Where(p => p.OrganizerId == owner &&
            p.Kind != InternationalProgramKind.NationalMatch && p.Outcome is { Participants.Count: >0 } trip &&
            trip.On < report.Issued).ToArray();
        OverviewLabel(desk,BiographyText($"Before publication · our group attended {attended.Length} exchanges. Friendships depend on shared experience.",
            $"К дате выпуска группа участвовала в обменах · {attended.Length}. Дружба зависит от совместного опыта."),17,Ink);
        var links = new HFlowContainer();
        desk.AddChild(links);
        RoomLink(links,BiographyText("Current offers","Предложения сейчас"),() => OpenWorldPage(1)).Name = "coast-offers";
        RoomLink(links,BiographyText("Archive","Архив"),() => OpenArchiveRecord(report.Record)).Name = "coast-archive";
        foreach (var source in new[]{report.OriginMandate,report.PartnerMandate})
        {
            var country = _world.CivicLife.Single(r => r.Record == source);
            RoomLink(links,CivicPlace(country.Country),() => SeeCivicPaper(country))
                .Name = country.Country == report.Origin ? "coast-local" : "coast-partner";
        }
    }

    private void ShowPassageQuote(Organization owner)
    {
        if (_world.CoastOn(_world.CurrentDate) is not { } current) return;
        var next = _world.CoastAgreements.Last();
        string Terms(CoastAgreement p) => Passage(p.Entry) + BiographyText(" · Club agreement · "," · Договор клубов · ") + ClubAccord(p);
        SeasonLink(_exchangeLead,BiographyText("Two Coasts · ","Два берега · ") + Terms(current),
            "exchange-coasts",ShowCoastChronicle);
        if (next.Effective > _world.CurrentDate)
            OverviewLabel(_exchangeLead,MatchDate(next.Effective) + "   /   " + Terms(next),18,Burgundy).Name = "coast-notice";
        if (current.Entry == VisitorRule.Permit && current.ClubAccord)
            OverviewLabel(_exchangeLead,BiographyText("Visitor fee included · 18 for a visit, 12 for hosting. Travel is separate.",
                "Сбор включён · 18 за выезд, 12 за приём. Транспорт оплачивается отдельно."),17,Ink);
        foreach (var project in _simulator.InternationalProgramsOf(owner.Id).Where(p => p.Outcome == null &&
            p.OrganizerId == owner.Id && p.Kind == InternationalProgramKind.VisitAbroad))
        {
            var game = _world.Fixtures.Single(f => f.Id == project.FixtureId);
            if (_world.CoastTravelBlock(owner.ClubId,game,_world.CurrentDate) is not { } block ||
                _simulator.CancelledMatchdayPlanFor(owner.Id,game.Id) != null) continue;
            if (_simulator.MatchdayPlanFor(owner.Id,game.Id) is { } plan)
            {
                var quote = _simulator.PreviewAwayTravelCancellation(owner.Id,game.Id);
                var amount = Money(plan.Cost);
                var refund = Money(quote.Refund);
                OverviewLabel(_exchangeLead,BiographyText($"Your paid crossing ({amount}) remains valid. A voluntary withdrawal today returns {refund}.",
                    $"Оплаченная поездка ({amount}) остаётся в силе. При добровольной отмене сегодня вернут {refund}."),18,Ink)
                    .Name = "coast-honoured";
            }
            else OverviewLabel(_exchangeLead,PassageText(block) +
                BiographyText(" The fixture stands. The exchange fee covers no travel.",
                    " Матч состоится. Оплата обмена не включает проезд."),18,Burgundy).Name = "coast-unconfirmed";
            SeasonLink(_exchangeLead,FixtureLabel(game),"coast-visit-plan",() => OpenMatchday(game.Id));
        }
    }
}
