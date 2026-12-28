using System;
using System.Linq;
using Godot;
using Terrace.Application;
using Terrace.Core;

public partial class MainScene
{
    private void ShowSeasonDifference(Container page,SeasonStatement a,SeasonStatement b)
    {
        BoldLabel(page,BiographyText("What the group achieved","Что удалось группе"),20,Burgundy);
        Rule(page,Ink,2);
        var table=new GridContainer { Columns=3, Name="season-comparison-table" };
        page.AddChild(table);
        table.AddThemeConstantOverride("h_separation",15);
        table.AddThemeConstantOverride("v_separation",4);
        void Row(string key,string metric,string before,string after)
        {
            var title=BoldLabel(table,metric,17,Ink);
            title.SizeFlagsHorizontal=SizeFlags.ExpandFill;
            foreach(var (suffix,value) in new[]{("previous",before),("selected",after)})
            {
                var cell=BoldLabel(table,value,17,suffix=="previous"?Ink:Burgundy);
                cell.Name="compare-"+key+"-"+suffix;
                cell.HorizontalAlignment=HorizontalAlignment.Right;
                cell.AutowrapMode=TextServer.AutowrapMode.Off;
            }
        }
        void Count(string key,string label,Func<SeasonStatement,int> value)=>
            Row(key,label,value(a).ToString(),value(b).ToString());
        string Dates(SeasonStatement s)=>$"{s.From:dd.MM.yyyy}\n{s.Through:dd.MM.yyyy}";
        Row("range",BiographyText("From / through","Начало / конец"),Dates(a),Dates(b));
        Count("visits",BiographyText("Match visits","Посещений матчей"),s=>s.Visits);
        Count("away",BiographyText("Away days attended","Выездов с явкой"),s=>s.Count(SeasonLineKind.Away));
        Count("stories",BiographyText("Stories collected","Собрано историй"),s=>s.Stories);
        Count("parcels",BiographyText("Food parcels","Наборов помощи"),s=>s.Parcels);
        Count("copies",BiographyText("Fanzines printed","Экземпляров фанзина"),s=>s.Copies);
        Count("hours",BiographyText("Event crew hours","Часов добровольцев"),s=>s.CrewHours);
        Count("missed",BiographyText("Missed events","Срывов встреч"),s=>s.Count(SeasonLineKind.MissedMeeting));
        Count("join",BiographyText("Joined","Вступили"),s=>s.Count(SeasonLineKind.Join));
        Count("leave",BiographyText("Left","Ушли"),s=>s.Count(SeasonLineKind.Leave));
        Row("net",BiographyText("Net ordinary cash","Изменение общей кассы"),
            Signed(a.Income-a.Spending),Signed(b.Income-b.Spending));
        Rule(page,Ink,2);
        OverviewLabel(page,BiographyText("Each supporter counts once per match. Only completed event shifts count. Restricted funds are separate.",
            "Посещения считаются по людям на каждом матче. Учтены отработанные смены. Целевые фонды отдельно."),16,MutedInk);
    }

    private Action<int> ShowSeasonStatement(VBoxContainer sheet,VBoxContainer page,int requested,Action<int> followReview)
    {
        ClearChildren(sheet);
        var owner=GetSelectedOrganization().Id;
        var first=LifeChapter.Season(SeasonStatement.FirstDay(_world,owner));
        var last=LifeChapter.Season(_world.CurrentDate);
        var bar=Columns(sheet);
        var picker=new OptionButton {Name="season-review-year"};
        bar.AddChild(picker);
        for(int yr=last;yr>=first;yr--) picker.AddItem($"{yr} / {yr+1}",yr);
        picker.Select(last-Math.Clamp(requested,first,last));
        RoomLink(bar,BiographyText("Monthly cashbook","Касса по месяцам"),()=>ComparisonBook(page));
        var detail=ColumnBody(sheet);
        bool comparing=false;
        void Draw()
        {
            ClearChildren(detail);
            var season=picker.GetSelectedId();
            if(comparing && SeasonStatement.Compare(_world,_simulator,owner,season) is {} comparison)
            {
                RoomLink(detail,BiographyText("Back to sources","К записям сезона"),()=>
                {
                    comparing=false;
                    Draw();
                }).Name="season-return-sources";
                ShowSeasonDifference(detail,comparison.Earlier,comparison.Later);
                return;
            }
            comparing=false;
            var statement=SeasonStatement.Read(_world,_simulator,owner,season);
            var dates=$"{statement.From:dd.MM.yyyy} – {statement.Through:dd.MM.yyyy}";
            BoldLabel(detail,dates+"   /   "+(statement.Closed ? BiographyText("Closed","Завершён")
                : BiographyText("To date","На сегодня")),18,Burgundy).Name="season-review-dates";
            OverviewLabel(detail,BiographyText("Group activity across competitions · ordinary cash only",
                "Все турниры группы · только свободные деньги"),16,MutedInk);
            if(season>first && SeasonStatement.FirstDay(_world,owner).AddYears(1)<=statement.Through)
                RoomLink(detail,BiographyText("Compare with the same period last season","Сравнить с тем же периодом прошлого сезона"),()=>
                {
                    comparing=true;
                    Draw();
                }).Name="season-compare-activity";
            Rule(detail,Ink,2);
            int N(SeasonLineKind kind)=>statement.Count(kind);
            var people=statement.Lines.Where(l=>l.Kind is SeasonLineKind.Join or SeasonLineKind.Leave or
                SeasonLineKind.Role or SeasonLineKind.Control or SeasonLineKind.Unclassified).ToArray();
            var matches=statement.Lines.Where(l=>l.Kind is SeasonLineKind.Home or SeasonLineKind.Away or
                SeasonLineKind.Empty or SeasonLineKind.Cancelled).ToArray();
            var projects=statement.Lines.Where(l=>l.Kind is SeasonLineKind.Issue or SeasonLineKind.Meeting or
                SeasonLineKind.MissedMeeting or SeasonLineKind.Artwork or SeasonLineKind.Milestone).ToArray();
            var payments=statement.Lines.Where(l=>l.Financial).ToArray();
            var shifts=N(SeasonLineKind.Role)+N(SeasonLineKind.Control);
            var gap=matches.Length-N(SeasonLineKind.Home)-N(SeasonLineKind.Away);
            var done=projects.Length-N(SeasonLineKind.MissedMeeting);
            var roster=N(SeasonLineKind.Unclassified)==0 ?
                BiographyText($"Joined {N(SeasonLineKind.Join)} · Left {N(SeasonLineKind.Leave)} · Other changes {shifts}",
                    $"Вступили {N(SeasonLineKind.Join)} · Ушли {N(SeasonLineKind.Leave)} · Прочие изменения {shifts}") :
                BiographyText("Some roster changes are unclassified","Часть изменений состава не определена");
            var activity=BiographyText($"Home {N(SeasonLineKind.Home)} · Away {N(SeasonLineKind.Away)} · No turnout or cancelled {gap}",
                $"Дома {N(SeasonLineKind.Home)} · Выезды {N(SeasonLineKind.Away)} · Не пришли или отмена {gap}");
            var work=BiographyText($"Completed work {done} · Missed events {N(SeasonLineKind.MissedMeeting)}",
                $"Завершённых работ {done} · Срывов встреч {N(SeasonLineKind.MissedMeeting)}");
            var cash=BiographyText($"In {Money(statement.Income)} · Out {Money(statement.Spending)} · Net {Signed(statement.Income-statement.Spending)}",
                $"Приход {Money(statement.Income)} · Расход {Money(statement.Spending)} · Итог {Signed(statement.Income-statement.Spending)}");
            var events=_world.History.Where(h=>h.Date>=statement.From && h.Date<=statement.Through).ToDictionary(h=>h.Id.Value);
            var accounts=_ledgerEntries.ToDictionary(t=>t.Id);
            string Caption(SeasonLine line)
            {
                string subject=line.Kind switch
                {
                    SeasonLineKind.Home=>BiographyText("Home turnout","Дома"),
                    SeasonLineKind.Away=>BiographyText("Away turnout","Выезд"),
                    SeasonLineKind.Empty=>BiographyText("No turnout","Никто не пришёл"),
                    SeasonLineKind.Cancelled=>BiographyText("Cancelled","Отменено"),
                    SeasonLineKind.Issue=>BiographyText("Fanzine","Фанзин"),
                    SeasonLineKind.Meeting=>CommunityEventName(line.Activity.Value),
                    SeasonLineKind.MissedMeeting=>BiographyText("Missed · ","Срыв · ")+CommunityEventName(line.Activity.Value),
                    SeasonLineKind.Join=>BiographyText("Joined","Вступление"),
                    SeasonLineKind.Leave=>BiographyText("Left","Уход"),
                    SeasonLineKind.Income or SeasonLineKind.Payment=>Signed(line.Amount)+" · "+LedgerCategoryText(accounts[line.Source].Category),
                    _=>ArchiveKind(events[line.Source].Type)
                };
                if(line.Person is {} person) subject+=" · "+CharacterName(person);
                return line.On.ToString("dd.MM")+"   "+subject;
            }
            void Sources(string lane,string heading,SeasonLine[] entries)
            {
                BoldLabel(detail,heading,17,Ink).Name="season-review-"+lane;
                if(entries.Length==0) return;
                var band=Columns(detail,8);
                var index=new OptionButton { Name="season-sources-"+lane,FitToLongestItem=false,
                    SizeFlagsHorizontal=SizeFlags.ExpandFill,TextOverrunBehavior=TextServer.OverrunBehavior.TrimEllipsis };
                band.AddChild(index);
                foreach(var e in entries) index.AddItem(Caption(e));
                var link=RoomLink(band,BiographyText("Open","Открыть"),()=>
                {
                    var chosen=entries[index.Selected];
                    if(chosen.Financial) { OpenAccounts("receipts"); FocusPayment(chosen.Source); }
                    else OpenArchiveRecord(new EventId(chosen.Source));
                });
                link.Name="season-proof-"+lane;
                void Pick(int i)
                {
                    index.TooltipText=index.GetItemText(i);
                    link.SetMeta("source",entries[i].Source.ToString());
                }
                index.ItemSelected+=i=>Pick((int)i);
                Pick(0);
            }
            Sources("people",roster,people);
            Sources("matches",activity,matches);
            Sources("work",work,projects);
            Sources("cash",cash,payments);
        }
        void FromReview()
        {
            Draw();
            followReview(picker.GetSelectedId());
        }
        picker.ItemSelected+=_=>FromReview();
        FromReview();
        return yr=>
        {
            // A scheduled future league has no group receipts yet.
            if(yr<first || yr>last)
            {
                picker.Select(-1);
                ClearChildren(detail);
                OverviewLabel(detail,BiographyText("No group records for this period yet.",
                    "За этот период записей группы пока нет."),18,Ink);
                return;
            }
            picker.Select(last-yr);
            Draw();
        };
    }
}
