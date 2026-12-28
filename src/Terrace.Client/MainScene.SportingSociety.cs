using Godot;
using System;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private bool _sectionsOpen;
    private SectionGame? _sectionFilter;
    private Guid? _selectedGame;

    private string SectionTitle(SectionGame game) => game switch
    {
        SectionGame.IceHockey=>BiographyText("Ice hockey","Хоккей"),
        SectionGame.Basketball=>BiographyText("Basketball","Баскетбол"),
        SectionGame.Volleyball=>BiographyText("Volleyball","Волейбол"),
        _=>BiographyText("Handball","Гандбол")
    };

    private string SectionMessage(SectionEntry status) => status switch
    {
        SectionEntry.Present=>BiographyText("I was there","Посещение подтверждено"),
        SectionEntry.Football=>BiographyText("At the football match","На футболе"),
        SectionEntry.Away=>BiographyText("Out of town","В другом городе"),
        SectionEntry.Unwell=>PresentationSettingsDialog.BriefNotices ? BriefAbsence() : BiographyText("Missed through illness","Пропуск по здоровью"),
        _=>BiographyText("Schedule changed","Не хватило времени")
    };

    private string SocietyBlock(SectionBlock? reason) => reason switch
    {
        SectionBlock.Held=>BiographyText("Ticket in hand","Билет куплен"),
        SectionBlock.Football=>BiographyText("Already committed to football","День уже отдан футболу"),
        SectionBlock.Away=>BiographyText("You will be travelling","В этот день вы в пути"),
        SectionBlock.Busy=>BiographyText("Other duties on this date","На эту дату есть обязательства"),
        SectionBlock.Money=>BiographyText("Personal funds are short","Не хватает личных средств"),
        SectionBlock.Time=>BiographyText("Not enough time after work","Не хватает времени после работы"),
        SectionBlock.Health=>BiographyText("You need rest","Нужен отдых"),
        SectionBlock.Full=>BiographyText("Sold out","Мест нет"),
        SectionBlock.Location=>BiographyText("Tickets for local residents only","Только для жителей города"),
        _=>null
    };

    private void SocietySwitch(Container parent,bool open)
    {
        var title=open ? BiographyText("Support the other sections","На трибуны других секций")
            : BiographyText("Back to training and cup","К занятиям и кубку");
        RoomLink(parent,title,()=>
        {
            _sectionsOpen=open;
            ReadPaper(_journalDesk,"sport");
            FocusCareer(open ? "society-filter" : "society-switch");
        }).Name="society-switch";
    }

    private void SectionAvailability(Container host,Action refresh,bool workshop)
    {
        bool paused=_world.SectionsPausedOn!=null;
        var title=paused ? BiographyText("Resume section bookings","Возобновить заявки секций")
            : BiographyText("Pause section bookings in this campaign","Приостановить заявки секций в кампании");
        var toggle=AddButton(host,title,()=>
        {
            _simulator.SetSocietyEnabled(paused);
            refresh();
        });
        toggle.Name=workshop?"project-section-mode":"society-mode";
        toggle.AutowrapMode=TextServer.AutowrapMode.WordSmart;
        toggle.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        toggle.TooltipText=BiographyText("Affects personal tickets, introductions and group printing. Paid dates still count. Football is unchanged.",
            "Для личных билетов, знакомств и печати группы. Оплаченные даты сохраняются. Футбол остаётся доступен.");
        toggle.AccessibilityDescription=toggle.TooltipText;
        if (paused)
            OverviewLabel(host,BiographyText("Only existing orders and tickets remain. Paid dates are still reserved.",
                "Остались оформленные заказы и билеты. Оплаченные даты по-прежнему заняты."),17,
                workshop?TerraceDesign.Text:Burgundy).Name=workshop?"project-section-paused":"society-paused";
    }

    private void BuildSociety(VBoxContainer page,PersonalCareer career,SportingSociety society)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var row=Columns(page,10);
        var dates=DocumentSurface(row,"document",Sheet,1,16,12);
        var view=DocumentSurface(row,"fanzine",Newsprint,1.35f,16,12);
        CareerKicker(dates,T("SPORTING SOCIETY    /    35 DAYS","СПОРТОБЩЕСТВО    /    35 ДНЕЙ"),Burgundy);
        var name=society.SharedName ?? _world.Clubs[society.Club].Name;
        EditorialLabel(dates,name,28,Ink).Name="society-name";
        SocietySwitch(dates,false);
        SectionAvailability(dates,()=>
        {
            _sectionFilter=null;
            _selectedGame=null;
            ReadPaper(_journalDesk,"sport");
            FocusCareer("society-mode");
        },false);
        var filter=new OptionButton{Name="society-filter",SizeFlagsHorizontal=SizeFlags.ExpandFill,
            AccessibilityName=T("Section","Секция")};
        filter.AddItem(T("All sections","Все секции"));
        foreach (var section in society.Sections) filter.AddItem(SectionTitle(section.Game));
        filter.Select(_sectionFilter is { } sport ? 1+society.Sections.ToList().FindIndex(s=>s.Game==sport) : 0);
        filter.ItemSelected+=index=>
        {
            _sectionFilter=index==0 ? null : society.Sections[(int)index-1].Game;
            _selectedGame=null;
            ReadPaper(_journalDesk,"sport");
            FocusCareer("society-filter");
        };
        dates.AddChild(filter);
        bool Included(SectionGame game)=>_sectionFilter==null || game==_sectionFilter;
        var offers=_simulator.SocietyCalendar().Where(o=>Included(o.Game.Section.Game)).ToArray();
        var past=(career.SectionPasses??[]).Where(p=>p.Result!=null && Included(p.Game)).OrderByDescending(p=>p.Day).ToArray();
        var selection=_selectedGame;
        if (!offers.Any(o=>o.Game.Id==selection) && !past.Any(p=>p.Match==selection))
            selection=offers.FirstOrDefault(o=>o.Block==SectionBlock.Held)?.Game.Id ?? offers.FirstOrDefault()?.Game.Id ?? past.FirstOrDefault()?.Match;
        void Select(Guid id,string control)
        {
            _selectedGame=id;
            ReadPaper(_journalDesk,"sport");
            FocusCareer(control);
        }
        foreach (var offer in offers)
        {
            var day=offer.Game.Day;
            var mark=offer.Block==SectionBlock.Held ? T(" · Paid"," · Оплачен") :
                offer.Football!=null ? T(" · Football"," · Футбол") : "";
            var key=$"society-date-{day:yyyyMMdd}";
            var link=RoomLink(dates,$"{day:dd.MM}   /   {SectionTitle(offer.Game.Section.Game)}{mark}",()=>Select(offer.Game.Id,key),false);
            link.Name=key;
            link.ToggleMode=true;
            link.SetPressedNoSignal(selection==offer.Game.Id);
            StyleIndexEntry(link);
        }
        PrintLine(dates,T("Personal funds","Личные средства"),Money(_world.PersonalBalance(career.CharacterId)));
        if (past.Length>0)
        {
            Rule(dates,Ink,2);
            var visits=past.Count(p=>p.Result.Entry==SectionEntry.Present);
            BoldLabel(dates,T($"Ticket book   /   attended {visits} of {past.Length}",$"Корешки   /   посещено {visits} из {past.Length}"),18,Ink);
            var book=new OptionButton{Name="society-history",SizeFlagsHorizontal=SizeFlags.ExpandFill,FitToLongestItem=false,
                AccessibilityName=T("Previous games","Прошедшие игры")};
            book.AddItem(T("Find a ticket","Найти билет"));
            foreach (var pass in past) book.AddItem($"{pass.Day:dd.MM.yyyy}   /   {SectionTitle(pass.Game)}   {pass.Result.Home}–{pass.Result.Away}");
            book.Select(Array.FindIndex(past,p=>p.Match==selection)+1);
            book.ItemSelected+=i=>Select(i==0 ? Guid.Empty : past[(int)i-1].Match,"society-history");
            dates.AddChild(book);
        }
        var quote=offers.FirstOrDefault(o=>o.Game.Id==selection);
        var stub=past.FirstOrDefault(p=>p.Match==selection);
        if (quote==null && stub==null)
        {
            EditorialLabel(view,T("Ticket book","Книжка билетов"),25,Ink);
            OverviewLabel(view,_world.SectionsPausedOn!=null
                ? T("New bookings are paused. Resume to see the next 35 days. Football and training continue.",
                    "Новые заявки на паузе. Возобновите их, чтобы увидеть афишу на 35 дней. Футбол и занятия продолжаются.")
                : T("No tickets for this section.","Для этой секции билетов нет."),19,Burgundy);
            return;
        }
        var game=quote?.Game ?? society.Fixture(_world.RandomSeed,stub.Game,stub.Day);
        var hall=game.Section;
        CareerKicker(view,$"{SectionTitle(hall.Game).ToUpper(UiCulture)}    /    {MatchDate(game.Day)}",Burgundy);
        EditorialLabel(view,$"{name} — {hall.Opponent}",25,Ink);
        SectionGround(view,game,stub?.Result);
        PrintLine(view,hall.Hall,T($"Capacity {hall.Capacity}",$"Мест {hall.Capacity}"));
        var custom=hall.Local is {} local ? T(local.En,local.Ru) : hall.Tradition switch
        {
            SectionTradition.Scarves=>T("Scarves behind the goal for the opening face-off.","Шарфы за воротами перед первым вбрасыванием."),
            SectionTradition.Clappers=>T("Folded programmes set the rhythm at free throws.","В такт штрафным хлопают сложенными программками."),
            SectionTradition.Ribbons=>T("Ribbons along the baseline for set point.","Ленты вдоль лицевой линии на сетболе."),
            _=>T("The corner drum marks each save.","Барабан в углу отмечает каждый сейв.")
        };
        OverviewLabel(view,custom,18,Ink).Name="society-custom";
        Rule(view,Ink,2);
        if (stub?.Result is { } report)
        {
            var line=BoldLabel(view,T($"{report.Home}–{report.Away}    /    Crowd {report.Gate}",$"{report.Home}–{report.Away}    /    Зрители {report.Gate}"),23,Ink);
            line.Name="society-score";
            line.SetMeta("match",game.Id.ToString());
            OverviewLabel(view,SectionMessage(report.Entry)+"    /    −"+Money(stub.Cost),19,Burgundy).Name="society-entry";
            ProgrammeExchange(view,career,stub);
            return;
        }
        var recent=_simulator.SectionResults(hall.Game);
        if (recent.Count>0)
        {
            Rule(dates,Ink,2);
            int occupancy=(int)Math.Round(recent.Average(f=>100.0*f.Gate/hall.Capacity));
            BoldLabel(dates,T($"Recent home games   /   {occupancy}% full on average",
                $"Дома   /   в среднем занято {occupancy}% мест"),18,Ink).Name="society-form";
            foreach (var result in recent)
            {
                var title=$"{result.Day:dd.MM.yy}     {result.Home}–{result.Away}    /    "+T($"Crowd {result.Gate}",$"Зрители {result.Gate}");
                var key=$"society-result-{result.Day:yyyyMMdd}";
                if (past.Any(p=>p.Match==result.Id))
                    RoomLink(dates,title+T("    · My ticket","    · Мой билет"),()=>Select(result.Id,"society-history")).Name=key;
                else
                    OverviewLabel(dates,title,18,Ink).Name=key;
            }
        }
        var free=_simulator.PersonalFreeHours(game.Day);
        PrintLine(view,T("Time in the hall","Время в зале"),T($"{hall.Hours} h    /    {free} h free",$"{hall.Hours} ч    /    свободно {free} ч"));
        if (quote.Football is { } fixture)
        {
            var match=_world.Fixtures.Single(f=>f.Id==fixture);
            var pair=_world.Clubs[match.HomeClubId].Name+" — "+_world.Clubs[match.AwayClubId].Name;
            OverviewLabel(view,T($"Football overlaps · {pair}. Only one place on this date.",
                $"В это же время футбол · {pair}. Выберите одну трибуну."),18,Burgundy).Name="society-conflict";
        }
        if (quote.Block==SectionBlock.Held)
        {
            BoldLabel(view,SocietyBlock(quote.Block)+"   /   −"+Money(hall.Price),19,Burgundy).Name="society-paid";
            return;
        }
        var pay=RoomLink(view,T("Buy from personal funds · ","Купить из личных · ")+Money(hall.Price),()=>
            RunCareerAction(()=>
            {
                _selectedGame=_simulator.BuySocietyTicket(quote).Match;
                return SocietyBlock(SectionBlock.Held);
            },$"society-date-{game.Day:yyyyMMdd}"));
        pay.Name="society-buy";
        var reason=SocietyBlock(quote.Block);
        SetAvailability(pay,reason);
        OverviewLabel(view,reason??T("Non-refundable. The group plans without you that day.",
            "Без возврата. В этот день группа рассчитывает на состав без вас."),17,reason==null ? MutedInk : Burgundy);
    }

    private void SectionGround(Container view,SectionFixture game,SectionReport report)
    {
        var plan=new Control{Name="society-hall",CustomMinimumSize=new Vector2(0,218),
            SizeFlagsHorizontal=SizeFlags.ExpandFill,MouseFilter=Control.MouseFilterEnum.Ignore,
            AccessibilityName=game.Section.Hall};
        view.AddChild(plan);
        plan.Draw+=()=>
        {
            var size=plan.Size;
            var zoom=Math.Min(1.48f,Math.Min(size.Y/142f,size.X/320f));
            var middle=new Vector2(size.X/(zoom*2),71);
            var ice=game.Section.Game==SectionGame.IceHockey;
            var paint=ice ? Ink : Newsprint;
            plan.DrawRect(new Rect2(Vector2.Zero,size),Ink);
            plan.DrawSetTransform(new Vector2(0,(size.Y-142*zoom)/2),0,new Vector2(zoom,zoom));
            var box=new Rect2(middle.X-119,21,238,100);
            var radius=ice ? 24 : 0;
            using var field=new StyleBoxFlat{BgColor=ice ? new Color("cfdbd6") : new Color("985737")};
            field.SetCornerRadiusAll(radius);
            plan.DrawStyleBox(field,box);
            for (int i=0;i<60;i++)
            {
                var place=report!=null && i*game.Section.Capacity<report.Gate*60;
                var tone=place ? TerraceDesign.Focus : TerraceDesign.Rule;
                var x=box.Position.X-29+i*5;
                foreach (var y in new[]{5,12,126,133}) plan.DrawRect(new Rect2(x,y,4,4),tone);
            }
            plan.DrawLine(middle-Vector2.Down*50,middle+Vector2.Down*50,paint,2);
            if (game.Section.Game!=SectionGame.Volleyball)
                plan.DrawArc(middle,15,0,Mathf.Tau,40,ice ? Burgundy : paint,2,true);
            foreach (var sign in new[]{-1,1})
            {
                if (ice || game.Section.Game==SectionGame.Volleyball)
                {
                    var x=middle.X+sign*(ice ? 42 : 34);
                    plan.DrawLine(new Vector2(x,21),new Vector2(x,121),ice ? new Color("516b8a") : paint,2);
                }
                if (ice)
                    foreach (var y in new[]{46,96})
                        plan.DrawArc(new Vector2(middle.X+sign*84,y),12,0,Mathf.Tau,32,Burgundy,1,true);
                else if (game.Section.Game==SectionGame.Basketball)
                {
                    var end=middle+Vector2.Right*sign*93;
                    plan.DrawRect(new Rect2(end-new Vector2(25,13),new Vector2(50,26)),paint,false,1);
                    plan.DrawArc(end-Vector2.Right*sign*25,13,0,Mathf.Tau,32,paint,1,true);
                }
                else if (game.Section.Game==SectionGame.Handball)
                    plan.DrawArc(middle+Vector2.Right*sign*119,32,sign*Mathf.Pi/2,sign*Mathf.Pi/2+Mathf.Pi,40,paint,2,true);
            }
        };
    }
}
