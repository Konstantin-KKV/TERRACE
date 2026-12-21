using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private VBoxContainer _standRota=null!;

    private string DutyHeading(string kind)=>kind switch
    {
        StandRelief.Opened=>BiographyText("A break from match duties","Пауза в работе на матчах"),
        StandRelief.Helped=>BiographyText("Workshop cover","Подмена в мастерской"),
        StandRelief.Deferred=>BiographyText("Banner moved","Перенос баннера"),
        StandRelief.Reviewed=>BiographyText("Duty review","Проверка состава"),
        StandRelief.Ended=>BiographyText("End of the break","Пауза закончилась"),
        _=>""
    };

    private string DutyText(StandRelief duty,string kind)
    {
        var who=CharacterName(duty.Member);
        var title=_simulator.GetBanner(duty.Cloth).Name;
        var review=MatchDate(duty.ReviewOn());
        var back=MatchDate(duty.ReturnOn());
        return kind switch
        {
            StandRelief.Opened=>BiographyText(
                $"{who} asked to sit out group matchdays after the cup. The crew for “{title}” is one person short. Review on {review}.",
                $"{who} берёт паузу после кубка. Для баннера «{title}» не хватает одного человека. Состав пересмотрят {review}."),
            StandRelief.Helped=>BiographyText($"Covered a workshop shift for {who} · 3 h · {title}",
                $"Подмена в мастерской · {who} · 3 ч · «{title}»"),
            StandRelief.Deferred when duty.Move is { } move=>BiographyText(
                $"“{title}” moved to {MatchDate(_world.Fixtures.First(f=>f.Id==move.Target).Date)}. No extra fee. Both match bookings stand.",
                $"«{title}» перенесли на {MatchDate(_world.Fixtures.First(f=>f.Id==move.Target).Date)} без доплаты. Обе брони на матчи в силе."),
            StandRelief.Reviewed=>BiographyText($"{who} can take group duties again from {back}.",
                $"{who} снова сможет участвовать в работе группы на матчах с {back}."),
            StandRelief.Ended=>BiographyText($"{who} finished the break. Membership and attendance are checked separately.",
                $"{who} · пауза завершена. Состав группы и явка проверяются отдельно."),
            _=>""
        };
    }

    private void DutyCard(VBoxContainer parent,StandRelief duty,string prefix)
    {
        var first=_world.Fixtures.First(f=>f.Id==duty.First);
        var latest=duty.Closed??duty.Review??duty.Move?.Record??duty.Notice;
        var kind=duty.Closed!=null ? StandRelief.Ended : duty.Review!=null ? StandRelief.Reviewed :
            duty.Move!=null ? StandRelief.Deferred : StandRelief.Opened;
        BoldLabel(parent,DutyHeading(kind),18,Burgundy).Name=prefix+"-heading";
        OverviewLabel(parent,DutyText(duty,kind),17,Ink).Name=prefix+"-detail";
        if (duty.Closed==null && duty.Review==null)
        {
            if (duty.Move==null && first.Date>_world.CurrentDate)
            {
                var ready=_simulator.AvailableCarriers(duty.Group,duty.First,duty.Cloth);
                int needed=BannerCatalog.CarriersFor(_simulator.GetBanner(duty.Cloth).WidthMetres);
                var later=_simulator.LaterBannerDates(duty.Notice);
                var advice=BiographyText("The cloth stays rolled if the team is short. To move it, confirm another match with enough carriers. A personal traveller must sign up separately.",
                    "Если людей не хватит, баннер не поднимут. Для переноса нужна другая оплаченная игра с полным составом. В личной карьере нужно отдельно записаться на выезд.");
                OverviewLabel(parent,MatchDate(first.Date)+"   /   "+BiographyText("Carriers","Несут баннер")+
                    $"   {ready} / {needed}"+(later.Count==0 ? "\n"+advice : ""),17,Ink);
                foreach(var f in later)
                    RoomLink(parent,BiographyText("Move at no extra cost","Перенести без доплаты")+"   /   "+MatchDate(f.Date),
                        ()=>RunCultureAction(()=>
                        {
                            _simulator.DeferStandBanner(duty.Notice,f.Id);
                            return DutyHeading(StandRelief.Deferred);
                        })).Name=prefix+"-move-"+f.Date.ToString("yyyyMMdd");
            }
            if (duty.Cover==null && _world.Career==null)
            {
                var mate=CharacterName(_world.StandDebates.Single(d=>d.Latest().Record==duty.CupResult).Latest().People[0]);
                OverviewLabel(parent,BiographyText($"{mate} can cover a shift under Personal career → Work and match.",
                    $"{mate} может подменить в мастерской. Личная карьера → Работа и матч."),17,Ink);
            }
        }
        RoomLink(parent,BiographyText("Read group minutes","Открыть запись группы"),()=>OpenArchiveRecord(latest)).Name=prefix+"-minutes";
    }

    private string WorkshopTrail(BannerArtifact cloth,BannerProvenanceEntry step)
    {
        if (!_russian) return step.Note;
        if (step.Kind==BannerProvenanceKind.Created)
            return $"Автор — {CharacterName(cloth.CreatorId)}. На хранении — {FiledPlace(cloth.StorageLocation)}.";
        if (step.Kind==BannerProvenanceKind.Deferred &&
            _world.StandBreaks.FirstOrDefault(b=>b.Move?.Record==step.HistoryId) is { } transfer)
            return DutyText(transfer,StandRelief.Deferred);
        if (step.Kind is BannerProvenanceKind.Booked or BannerProvenanceKind.NotDisplayed &&
            _world.History.FirstOrDefault(h=>h.Id==step.HistoryId) is { } receipt &&
            _world.Fixtures.FirstOrDefault(f=>f.Id.Value==receipt.RelatedEntityIds.ElementAtOrDefault(2)) is { } fixture)
            return $"{MuseumTrailStep(step.Kind)} · {MatchDate(fixture.Date)} · {FixtureLabel(fixture)}";
        if (cloth.Appearances.FirstOrDefault(a=>a.HistoryId==step.HistoryId) is { } shown)
            return $"Поднят на трибуне · {shown.Ground} · износ {shown.Wear} · состояние {shown.ConditionAfter}/100";
        return MuseumTrailStep(step.Kind);
    }

    private void ShowCarrierShortage(VBoxContainer ticket,Organization group,Fixture fixture)
    {
        if (_world.StandBreaks.LastOrDefault(b=>b.Group==group.Id && b.First==fixture.Id) is not { } duty) return;
        var cloth=_simulator.GetBanner(duty.Cloth);
        if (duty.Move!=null)
        {
            OverviewLabel(ticket,DutyText(duty,StandRelief.Deferred),17,Ink).Name="ticket-duty-moved";
            return;
        }
        if (!cloth.Bookings.Any(q=>q.HistoryId==duty.Booking)) return;
        int ready=_simulator.AvailableCarriers(group.Id,fixture.Id,cloth.Id);
        int required=BannerCatalog.CarriersFor(cloth.WidthMetres);
        if (ready>=required) return;
        var link=RoomLink(ticket,$"{cloth.Name}   /   {ready}"+BiographyText(" of "," из ")+required+
            BiographyText(" · Check carriers"," · Проверить состав"),()=>
        {
            OpenBannerShelf();
            SelectItem(_bannerPicker,cloth.Id.Value);
            SelectItem(_bannerFixture,fixture.Id.Value);
            ShowBanner();
            _campaignScroll.EnsureControlVisible(_standRota);
        });
        link.Name="ticket-duty-short";
        link.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        link.AutowrapMode=TextServer.AutowrapMode.WordSmart;
        static void SelectItem(OptionButton field,System.Guid target)
        {
            for(int i=0;i<field.ItemCount;i++)
                if (field.GetItemMetadata(i).AsString()==target.ToString()) {field.Select(i);break;}
        }
    }

    private void OfferWorkshopCover(GridContainer grid)
    {
        if (_simulator.WorkshopCover() is not { } duty) return;
        var blocked=_simulator.PersonalActivityUnavailableReason(PersonalActionKind.Volunteer);
        var cost=_simulator.CareerPractice().HasWorkshopRoutine ? 3 : 6;
        var date=MatchDate(duty.ReviewOn());
        var person=CharacterName(duty.Member);
        CareerActionRow(grid,"act-cover",BiographyText("Cover a workshop shift · 3 h","Подменить в мастерской · 3 ч"),
            blocked,()=>
            {
                _simulator.TakeWorkshopCover(duty.Notice);
                return DutyHeading(StandRelief.Helped);
            },BiographyText($"Health −{cost}. {person} can return at the review on {date}. This uses today's volunteer shift.",
                $"Здоровье −{cost}. {person} сможет вернуться при пересмотре состава {date}. Займёт сегодняшнюю смену волонтёра."));
    }
}
