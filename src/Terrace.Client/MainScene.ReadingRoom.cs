using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private bool _readingRoomOpen;

    private string ReadingDecision(RoomDecision code) => code switch
    {
        RoomDecision.Open => BiographyText("The room is open. The cooperative paid the contractor 42.",
            "Зал открыт. Кооператив перечислил подрядчику 42."),
        RoomDecision.NoSession => BiographyText("No qualifying evening. The group received 42 back.",
            "Нет подтверждённой встречи. В кассу вернулось 42."),
        RoomDecision.InsufficientDues => BiographyText("Dues fell short. The group received 42 back.",
            "Не хватило членских взносов. В кассу вернулось 42."),
        _ => BiographyText("Group closed. The 42 deposit was returned.","Группа закрылась. Залог 42 возвращён.")
    };

    private void ShowReadingRoom(bool show)
    {
        _readingRoomOpen = show;
        RefreshInstitutions();
        FocusIntakeTarget(_institutions.FindChild(show ? "room-back" : "room-open",true,false) as Control);
    }

    private void BuildReadingRoom(VBoxContainer parent, Organization group, SupporterTrust trust)
    {
        var row = Columns(parent,9);
        var place = DocumentSurface(row,"ticket",Sheet,.94f,16,12);
        var term = DocumentSurface(row,"document",Newsprint,1.14f,16,12);
        MemberPrint(place,"room-site",TerraceKitArt.Photo("hq_native"),"NORTH BANK",
            BiographyText("The reading room","Читальный зал"),90,23);
        RoomLink(place,BiographyText("Back to the trust","К объединению"),() => ShowReadingRoom(false),arrow:false)
            .Name = "room-back";
        var project = _world.NorthRoom;
        if (project == null && _simulator.RoomProject(group.Id) is { } offer)
        {
            PrintLine(place,BiographyText("Treasury","Касса"),Money(offer.Cash));
            PrintLine(place,BiographyText("Survey / reserved","Обследование / резерв"),"8 / 42");
            PrintLine(place,BiographyText("Decision","Решение"),LongDate(offer.ReviewOn()));
            EditorialLabel(term,BiographyText("Reopen the old room","Вернуть зал под трибуной"),22,Burgundy);
            OverviewLabel(term,BiographyText(
                "After filing, hold a story evening with at least one founder. Collect 40 in ordinary dues by 30 June. A refusal returns 42. The survey costs 8 either way.",
                "После заявки проведите вечер историй с участием хотя бы одного учредителя. До 30 июня соберите 40 членскими взносами. При отказе вернут 42. Обследование стоит 8 при любом исходе."),17,Ink);
            OverviewLabel(term,BiographyText(
                "Six seats, two evenings per season at 18 instead of 35. Three bookings cover the 50. A separate trial evening at the ordinary rate costs another 35.",
                "Шесть мест, два вечера за сезон по 18 вместо 35. За три встречи экономия покроет 50 на ремонт и обследование. Отдельный пробный вечер обойдётся ещё в 35."),17,Burgundy);
            var apply = RoomLink(term,BiographyText("Apply and set aside 50","Подать заявку и внести 50"),() =>
                RunCultureAction(() =>
                {
                    _simulator.ApplyForRoom(offer);
                    return BiographyText("Survey ordered. The works deposit is held.","Обследование заказано. Средства на ремонт зарезервированы.");
                }));
            apply.Name = "room-apply";
            if (offer.ReviewOn().DayNumber - offer.Date.DayNumber < 30 || offer.Cash < 50)
            {
                apply.Disabled = true;
                OverviewLabel(term,offer.Cash < 50 ? BiographyText("Treasury below 50.","В кассе меньше 50.") :
                    BiographyText("The next filing period starts on 1 July.","Приём заявок возобновится 1 июля."),17,Burgundy);
            }
            return;
        }
        if (project == null) return;
        PrintLine(place,BiographyText("Filed","Заявка"),LongDate(project.Filed));
        PrintLine(place,BiographyText("Decision","Решение"),LongDate(project.ReviewOn()));
        var report = project.Outcome;
        var evidence = report == null ? project.Evidence(_world,trust) : (Result:report.Decision,Session:report.Session,Dues:report.Dues);
        PrintLine(place,BiographyText("Dues","Членские взносы"),Money(evidence.Dues)+" / 40");
        if (project.Outcome is { } result)
        {
            BoldLabel(term,ReadingDecision(result.Decision),18,Burgundy).Name = "room-decision";
            RoomLink(place,BiographyText("Open the ruling","Решение комиссии"),() => OpenArchiveRecord(result.Entry))
                .Name = "room-receipt";
            if (result.Decision != RoomDecision.Open) return;
            PrintLine(term,BiographyText("Used this season","Встречи в этом сезоне"),project.Used(_world,_world.CurrentDate)+" / 2");
            var last = _world.CommunityEvents.LastOrDefault(e => project.Nights.Contains(e.Id) && e.Outcome != null);
            if (last?.Outcome is { } done)
            {
                PrintLine(term,MatchDate(last.EventDate)+BiographyText(" · present"," · пришли"),done.Participants.Count+" / 6");
                RoomLink(term,BiographyText("Report from the room","Отчёт о встрече"),() => OpenArchiveRecord(done.HistoryId))
                    .Name = "room-report";
            }
        }
        else
        {
            BoldLabel(term,BiographyText("Works deposit · 42","Резерв на ремонт · 42"),20,Burgundy).Name = "room-held";
            if (evidence.Session is { } session)
            {
                OverviewLabel(term,BiographyText("A founder attended. Check your dues at season end.",
                    "Учредитель был на встрече. Проверьте сумму взносов в конце сезона."),18,Ink);
                RoomLink(term,BiographyText("Founding evening","Первый вечер"),() => OpenArchiveRecord(session))
                    .Name = "room-witness";
                return;
            }
            OverviewLabel(term,BiographyText("Hold a story evening before July with a trust founder. The ordinary rate applies.",
                "Проведите вечер историй до июля с участием учредителя. До открытия действует обычная цена."),17,Ink);
        }
        var pending = _world.CommunityEvents.FirstOrDefault(e => e.OrganizationId == group.Id &&
            e.Kind == CommunityEventKind.Culture && e.Outcome == null);
        if (pending != null)
        {
            PrintLine(term,BiographyText("Booked","Назначено"),LongDate(pending.EventDate)).Name = "room-booked";
            return;
        }
        if (_simulator.NextReading(group.Id) is not { } night)
        {
            OverviewLabel(term,BiographyText("No dates available in the next 30 days.",
                "На ближайшие 30 дней нет доступных дат."),17,Ink);
            return;
        }
        PrintLine(term,BiographyText("Expected / minimum","Ожидается / минимум"),night.Expected+" / 2");
        var book = RoomLink(term,MatchDate(night.EventDate)+BiographyText(" · Hold a story evening · "," · Вечер историй · ")+Money(night.Cost),
            () => RunCultureAction(() =>
            {
                _simulator.BookReading(night);
                return BiographyText("Story evening booked.","Вечер историй назначен.");
            }));
        book.Name = night.InRoom ? "room-book" : "room-trial";
        book.Disabled = group.Cash < night.Cost;
        if (book.Disabled) OverviewLabel(term,BiographyText("Insufficient ordinary cash.","Недостаточно денег в кассе."),17,Burgundy);
    }
}
