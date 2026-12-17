using Godot;
using Terrace.Core;

public partial class MainScene
{
    private string GuestVoteLine(GuestPetition motion)
    {
        var votes=BiographyText($"Support {motion.Support} · required {motion.Required}",$"За {motion.Support} · нужно {motion.Required}");
        if(!motion.Mandate) return votes+BiographyText(" · motion defeated, no fee"," · отклонено, без расходов");
        return votes+BiographyText($" · requested {motion.Requested} · answer {OverviewDate(motion.Due)}",
            $" · запросили {motion.Requested} · ответ {OverviewDate(motion.Due)}");
    }

    private string GuestLetter(GuestAnswer answer) => answer.Reason switch
    {
        GuestRuling.ExtraPlaces=>BiographyText($"Host released {answer.Added} to the paid queue. Check the passenger list.",
            answer.Added==1 ? "Клуб выделил ещё одно место. Первым идёт тот, кто раньше оплатил поездку." :
                "Клуб выделил ещё два места. Первыми идут те, кто раньше оплатил поездку."),
        GuestRuling.Withdrawn=>BiographyText("Application closed after the booking was cancelled.",
            "Бронь отменена. Клуб снял заявку с рассмотрения."),
        GuestRuling.QueueCleared=>BiographyText("Fewer people now need places than requested. The host closed the file.",
            "К утру мест требовалось меньше, чем запрашивали. Клуб закрыл заявку."),
        GuestRuling.TooLate=>BiographyText("The host needs two days after review to move seats. The original queue stands.",
            "Клубу нужно два дня после рассмотрения. Прежняя очередь сохраняется."),
        _=>BiographyText("The host cannot release the whole request. Your place in the queue is unchanged.",
            "У хозяев нет резерва на всю заявку. Очередь сохраняется.")
    };

    private void GuestRepresentation(VBoxContainer sheet,Organization group,Fixture fixture)
    {
        if(!_world.GuestSectors.TryGetValue(fixture.Id,out var pool)) return;
        if(pool.Petition is { } motion)
        {
            if(motion.Owner!=group.Id) return;
            var text=motion.Answer is { } letter ? GuestLetter(letter) : GuestVoteLine(motion);
            OverviewLabel(sheet,text,18,TerraceDesign.Focus).Name="guest-review-result";
            return;
        }
        if(_simulator.PreviewGuestMotion(group.Id,fixture.Id,1) is not { } ask) return;
        var pair=_simulator.PreviewGuestMotion(group.Id,fixture.Id,2);
        var notice=fixture.Date.DayNumber-ask.Day.DayNumber;
        var terms=BiographyText("One vote. Only a passed motion costs money. Tomorrow the host grants the whole request or declines. The fee stays paid.",
            "Голосуем один раз. Сбор спишут только при одобрении. Завтра хозяева примут заявку целиком или откажут. Сбор не вернут.");
        if(notice<3) terms+=BiographyText(" The host’s two-day deadline will have passed.",
            " На момент ответа до матча останется меньше двух дней. Клуб уже не успеет.");
        else if(pair!=null && pool.Capacity==6) terms+=BiographyText(" A pair needs two paid groups and four days left at review. One seat needs two days.",
            " Для пары нужны брони двух групп и четыре дня до игры на момент ответа. Для одного места хватит двух дней.");
        else if(pool.Capacity==4) terms+=BiographyText(" This ground can spare one place with four days left at review.",
            " Здесь возможен один дополнительный билет, если на момент ответа до игры есть четыре дня.");
        if(pool.Availability(ask.Day).Protected>0)
            terms+=BiographyText($" An unsold ticket goes to the queue on {OverviewDate(pool.Release)}.",
                $" Если личный билет не купят, {OverviewDate(pool.Release)} он перейдёт в очередь.");
        OverviewLabel(sheet,terms,17,TerraceDesign.Text).Name="guest-review-terms";
        var row=Columns(sheet,8);
        void Offer(Terrace.Simulation.GuestMotion offer)
        {
            var name=offer.Requested==1 ? BiographyText("Vote for one place","Голосовать за место") :
                BiographyText("Vote for a pair","Голосовать за пару");
            var button=SeasonLink(row,name+" · −"+Money(offer.Fee),"guest-review-"+offer.Requested,()=>
                RunCultureAction(()=>GuestVoteLine(_simulator.PutGuestMotion(offer))));
            button.SizeFlagsHorizontal=SizeFlags.ExpandFill;
            if(!offer.Affordable) SetAvailability(button,BiographyText("Insufficient group cash.","Недостаточно денег в кассе."));
        }
        Offer(ask);
        if(pair!=null) Offer(pair);
    }

    private void GuestPlaces(VBoxContainer paper, Fixture fixture, OrganizationId? group = null)
    {
        if (_simulator.GuestTickets(fixture.Id, group) is not { } pool) return;
        var line = BiographyText($"Guest allocation · {pool.Remaining} of {pool.Capacity} open",
            $"Гостевая квота · свободно {pool.Remaining} из {pool.Capacity}");
        if (fixture.Result != null)
            line = BiographyText($"Guest allocation · {pool.Claimed} of {pool.Capacity} issued",
                $"Гостевая квота · выдано {pool.Claimed} из {pool.Capacity}");
        if (!group.HasValue && pool.Personal)
            line += BiographyText(" · your ticket issued", " · ваш билет оформлен");
        else if (pool.Returned > 0) line += BiographyText(" · group places returned", " · места группы возвращены");
        else if (pool.Allocated > 0)
        {
            line += BiographyText($" · group holds {pool.Allocated}", $" · у группы {pool.Allocated}");
            if (pool.Waiting > 0) line += fixture.Result == null
                ? BiographyText($" · waiting {pool.Waiting}", $" · в очереди {pool.Waiting}")
                : BiographyText($" · unfilled {pool.Waiting}", $" · не получили {pool.Waiting}");
        }
        else if (pool.Protected > 0)
            line += BiographyText($" · 1 for individuals until {OverviewDate(pool.Release)}",
                $" · одно место для личной покупки до {OverviewDate(pool.Release)}");
        else if (group.HasValue && pool.Remaining > 0)
            line += BiographyText(" · entry included", " · вход включён");
        OverviewLabel(paper, line, 17, pool.OpenTo(group) == 0 && pool.Allocated == 0 && !pool.Personal ? Burgundy : Ink)
            .Name = group.HasValue ? "guest-group-places" : "guest-individual-places";
    }
}
