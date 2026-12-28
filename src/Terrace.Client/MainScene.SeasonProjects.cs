using System;
using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private string SeasonTitle(SeasonPath path,CareerAim aim) => path switch
    {
        SeasonPath.Road=>BiographyText("The travelling three","Снова в дорогу"),
        SeasonPath.Gate=>BiographyText("The old gate","Старые ворота"),
        SeasonPath.End=>BiographyText("First regulars","Первые завсегдатаи"),
        SeasonPath.Rotation=>BiographyText("A change of hands","Передать смену"),
        SeasonPath.Letters=>BiographyText("Berlin readings","Берлинские чтения"),
        SeasonPath.Personal=>AimTitle(aim),
        _=>BiographyText("A room of our own","Снова вместе")
    };

    private string SeasonEntry(EventId paper)
    {
        var note=_world.SeasonNotes.FirstOrDefault(n=>n.Paper().Id==paper);
        if(note==null) return BiographyText("Two seasons","Два сезона");
        var status=note.Action switch
        {
            ChapterAction.Begin=>BiographyText("Started","Начало"),
            ChapterAction.Pause=>BiographyText("Paused","Пауза"),
            ChapterAction.Resume=>BiographyText("Resumed","Возвращение"),
            ChapterAction.Leave=>BiographyText("Set aside","Отложено насовсем"),
            _=>BiographyText("Filed","В архиве")
        };
        var days=note.Receipts.Select(id=>_world.History.First(e=>e.Id==id).Date);
        return string.Join("   /   ",new[]{SeasonTitle(note.Path,note.Aim),status}.Concat(days.Select(d=>d.ToString("dd.MM.yyyy"))));
    }

    private string SeasonBrief(SeasonProject arc) => arc.Path switch
    {
        SeasonPath.Road when arc.Receipts.Length==0=>BiographyText(
            "Get at least two together for a story evening or a paid trip. Take a returning supporter away next season.",
            "Соберите двоих на вечер историй или оплатите выезд. В следующем сезоне возьмите одного из них на выезд."),
        SeasonPath.Road=>BiographyText("Pay for at least two away, including someone from the first season.",
            "Оплатите выезд хотя бы для двоих. Один должен быть из первого состава."),
        SeasonPath.End=>BiographyText("Fund one match each season with at least two there, including a returning supporter.",
            "Соберите хотя бы двоих на оплаченный матч в каждом сезоне. Один участник должен прийти оба раза."),
        SeasonPath.Rotation=>BiographyText("Put a named worker on a completed project each season. Give someone else a turn next year.",
            "Назначьте исполнителя и проведите встречу. В следующем сезоне дайте смену другому."),
        SeasonPath.Gate when arc.Receipts.Length==0=>BiographyText("Wait for the ruling. Next season, bring people home or gather memories of the old ground.",
            "Дождитесь решения. В следующем сезоне верните людей на трибуну или соберите воспоминания о старом поле."),
        SeasonPath.Gate when arc.LostGate=>BiographyText("The gate was lost. Hold a story evening in the second season.",
            "Ворота не сохранили. Во втором сезоне проведите вечер историй."),
        SeasonPath.Gate=>BiographyText("The gate stayed. Get the group to a home game in the second season.",
            "Ворота сохранили. Во втором сезоне соберите группу на домашнем матче."),
        SeasonPath.Personal=>arc.Aim switch
        {
            CareerAim.Collecting=>BiographyText("Keep tickets or programmes from different games, one each season.","В каждом сезоне сохраните билет или программку с разных матчей."),
            CareerAim.Photography=>BiographyText("Develop photos from different games, one each season.","Проявите снимки с разных матчей, по одному в каждом сезоне."),
            CareerAim.Press=>BiographyText("Publish a report or edit a different issue each season.","Каждый сезон публикуйте репортаж или редактируйте новый номер."),
            CareerAim.Artwork=>BiographyText("Deliver an accepted design each season.","В каждом сезоне сдайте по принятому заказчиком эскизу."),
            CareerAim.Community=>BiographyText("Work a volunteer shift each season.","Выйдите на волонтёрскую смену в каждом сезоне."),
            _=>BiographyText("Attend a local sports session each season.","Поучаствуйте в местных играх каждый сезон.")
        },
        _=>BiographyText("Hold a story evening each season with at least one returning reader.",
            "Проведите вечер историй в каждом сезоне. Хотя бы один участник должен прийти оба раза.")
    };

    private void SeasonDesk(VBoxContainer page,SeasonProject arc)
    {
        var row=Columns(page);
        var body=new VBoxContainer {SizeFlagsHorizontal=SizeFlags.ExpandFill};
        row.AddChild(body);
        var state=arc.State switch
        {
            SeasonState.Proposed=>BiographyText("Optional","По желанию"),
            SeasonState.Paused=>BiographyText("Paused · dates still run","Пауза · сроки идут"),
            SeasonState.Filed=>BiographyText("Filed","В архиве"),
            SeasonState.Ready=>BiographyText("Both dates recorded","Обе даты собраны"),
            SeasonState.Left=>BiographyText("Set aside","Оставлено"),
            SeasonState.Expired=>BiographyText("Missed the season","Срок истёк"),
            _=>arc.Receipts.Length==0?BiographyText("First season","Первый сезон"):BiographyText("First date recorded","Первая дата есть")
        };
        var tint=arc.Personal?Ink:TerraceDesign.Text;
        var title=SeasonTitle(arc.Path,arc.Aim);
        var start=arc.Deadline.Year-2;
        SpreadLabel(body,$"{title}    /    {start}–{start+2}    /    {state}",18,
            arc.Personal?Burgundy:TerraceDesign.Text,false,true).Name="season-title";
        if(arc.State is not (SeasonState.Filed or SeasonState.Left or SeasonState.Expired or SeasonState.Ready))
        {
            var limit=arc.Receipts.Length==0?arc.Deadline.AddYears(-1):arc.Deadline;
            var next=arc.Deadline.AddYears(-1).AddDays(1);
            var range=arc.Receipts.Length!=0 && arc.AsOf<next
                ? "  "+next.ToString("dd.MM.yyyy")+" – " : BiographyText("  By ","  По ");
            SpreadLabel(body,SeasonBrief(arc)+range+limit.ToString("dd.MM.yyyy"),16,tint);
        }
        foreach(var id in arc.Receipts)
        {
            var stamp=_world.History.First(h=>h.Id==id).Date.ToString("dd.MM.yyyy");
            if(arc.Personal) SpreadLabel(body,stamp,16,tint);
            else RoomLink(row,stamp,()=>OpenArchiveRecord(id));
        }
        foreach(var action in new[]{ChapterAction.Begin,ChapterAction.File,ChapterAction.Pause,ChapterAction.Resume,ChapterAction.Leave})
        {
            if(!arc.Permits(action)) continue;
            var caption=action switch
            {
                ChapterAction.Begin=>BiographyText("Start","Начать"),
                ChapterAction.Pause=>BiographyText("Pause","Пауза"),
                ChapterAction.Resume=>BiographyText("Resume","Продолжить"),
                ChapterAction.Leave=>BiographyText("End for good","Закрыть навсегда"),
                _=>BiographyText("File both","В архив")
            };
            string Change()=>SeasonEntry(_simulator.ChangeStoryProject(arc,action).Paper().Id);
            var button=RoomLink(row,caption,()=>
            {
                if(arc.Personal) RunCareerAction(Change,"career-direction-picker");
                else RunCultureAction(Change);
            },false);
            button.SizeFlagsVertical=SizeFlags.ShrinkCenter;
            button.Name="season-"+action.ToString().ToLowerInvariant();
        }
    }
}
