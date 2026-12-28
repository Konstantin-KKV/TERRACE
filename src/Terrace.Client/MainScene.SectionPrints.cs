using Godot;
using System;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private string SectionOutcome(SectionPrint paid) => paid.Result switch
    {
        SectionDisplay.Shown=>BiographyText("Displayed in the hall","Показ в зале состоялся"),
        SectionDisplay.Football=>BiographyText("Missed · football took priority","Показ отменён · совпал с футболом"),
        SectionDisplay.Unavailable=>BiographyText("Missed · delegate unavailable","Показ сорван · участник выбыл"),
        SectionDisplay.Closed=>BiographyText("Missed · group dissolved","Показ сорван · группа распалась"),
        _=>BiographyText("Paid · awaiting setup","Оплачено · ждём игры")
    };

    private SectionPrint SectionPayment(OrganizationId owner,FinancialTransaction entry)
    {
        if (entry?.Category!=SectionPrint.DebitType || entry.Destination is not { } target ||
            !target.StartsWith("Section/",StringComparison.Ordinal) || !Guid.TryParseExact(target[8..],"N",out var match)) return null;
        return _world.SectionPrints.FirstOrDefault(p=>p.Owner==owner && p.Match==match);
    }

    private SectionPrint SectionHistory(OrganizationId owner,EventId id)
    {
        var related=_world.History.FirstOrDefault(h=>h.Id==id)?.RelatedEntityIds;
        return related?.ToArray() is [var group,var match,..] && owner.Value==group
            ? _world.SectionPrints.FirstOrDefault(p=>p.Owner==owner && p.Match==match) : null;
    }

    private string SectionDescription(SectionPrint p,bool settled)
    {
        var game=SportingSociety.For(_world,_world.Organizations[p.Owner].ClubId).Fixture(_world.RandomSeed,p.Game,p.Day);
        var label=SectionTitle(p.Game)+"   /   "+game.Section.Hall+"   /   "+MatchDate(p.Day);
        return settled ? label+$"   /   {game.Home}–{game.Away}\n"+SectionOutcome(p)+"   ·   "+CharacterName(p.Volunteer)
            : label+"\n"+BiographyText($"Paid {Money(p.Cost)} · approval {p.Support}/{p.Seats} · {CharacterName(p.Signer)}",
                $"Оплачено {Money(p.Cost)} · за {p.Support} из {p.Seats} · {CharacterName(p.Signer)}");
    }

    private ReceiptPaper SectionReceipt(SectionPrint p) => new("section",ArchiveKind(SectionPrint.OrderedType),
        SectionTitle(p.Game)+"   /   "+MatchDate(p.Day)+"   /   "+CharacterName(p.Volunteer)+"\n"+
        _simulator.GetStandDesign(p.Design).Name+"   /   r"+p.Revision+"\n"+
        BiographyText($"Paper {p.Cells} · ticket {Money(p.Ticket)} · total {Money(p.Cost)}",
            $"Бумага {p.Cells} · билет {Money(p.Ticket)} · всего {Money(p.Cost)}"));

    private void BuildSectionDesk(VBoxContainer board,OrganizationId owner,ProjectPage selection,Guid? justPaid=null)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var group=_world.Organizations[owner];
        var society=SportingSociety.For(_world,group.ClubId);
        var ledger=_world.SectionPrints.Where(p=>p.Owner==owner).OrderByDescending(p=>p.Ordered).ToArray();
        var dates=_simulator.GroupSectionCalendar(owner).Where(f=>selection?.Drawing!=null && ledger.All(p=>p.Match!=f.Id)).ToArray();
        var row=Columns(board,20);
        row.SizeFlagsVertical=SizeFlags.ExpandFill;
        var list=ColumnBody(row);
        list.AddThemeConstantOverride("separation",14);
        var paper=Panel(row,PaperStyle(Sheet,RuleInk,22,18),1);
        paper.AddThemeConstantOverride("separation",12);
        BoldLabel(list,T("SPORTING SOCIETY   /   GROUP","СПОРТОБЩЕСТВО   /   ГРУППА"),23,TerraceDesign.Text);
        SectionAvailability(list,()=>
        {
            ClearChildren(board);
            BuildSectionDesk(board,owner,selection,justPaid);
            (board.FindChild("project-section-mode",true,false) as Button)?.GrabFocus();
        },true);
        var menu=StudyOptions(list,"project-section-event",T("Upcoming dates and receipts","Афиша и оплаченные заказы"));
        menu.ClipText=true;
        foreach (var date in dates) menu.AddItem(MatchDate(date.Day)+"   /   "+SectionTitle(date.Section.Game)+"   /   "+date.Section.Hall);
        foreach (var paid in ledger)
            menu.AddItem(T("Paid","Оплачено")+"   /   "+MatchDate(paid.Day)+"   /   "+SectionTitle(paid.Game));
        if (justPaid is { } id) menu.Select(dates.Length+Array.FindIndex(ledger,p=>p.Match==id));
        if (menu.ItemCount==0)
        {
            menu.Hide();
            OverviewLabel(paper,_world.SectionsPausedOn!=null
                ? T("Group printing is paused. Resume to see forthcoming dates.",
                    "Печать для секций приостановлена. Возобновите заявки, чтобы увидеть ближайшие даты.")
                : T("No section games in the next 35 days.","В ближайшие 35 дней игр секций нет."),20,Ink);
            return;
        }
        var centre=new CenterContainer { SizeFlagsVertical=SizeFlags.ExpandFill };
        list.AddChild(centre);
        var grid=new GridContainer();
        centre.AddChild(grid);
        var title=OverviewLabel(list,"",21,TerraceDesign.Text);
        title.Name="project-section-source";
        OverviewLabel(list,T("One paper copy and a hall ticket. The print team needs a week between games. No refund if the delegate misses the setup.",
            "Бумажная копия и билет в зал. Между показами нужна неделя. Если участник не сможет прийти, расходы не вернутся."),18,TerraceDesign.Text);

        void Show(int index)
        {
            ClearChildren(paper);
            var paid=index<dates.Length ? null : ledger[index-dates.Length];
            var fixture=paid==null ? dates[index] : society.Fixture(_world.RandomSeed,paid.Game,paid.Day);
            var section=fixture.Section;
            var drawing=paid==null ? selection.Drawing : _simulator.GetStandDesign(paid.Design);
            var edition=drawing.Revisions[(paid?.Revision??selection.Number)-1];
            var art=ReadRevisionProof(drawing,edition);
            DrawCultureGrid(grid,art.Terms.Pattern,(y,x)=>art.Letters[y,x],Math.Min(40,Math.Min(550/edition.Columns,285/edition.Rows)));
            title.Text=drawing.Name+"   /   r"+edition.Number+"   /   "+MatchDate(fixture.Day);
            BoldLabel(paper,SectionTitle(section.Game)+"   /   "+section.Hall,24,Burgundy);
            OverviewLabel(paper,(society.SharedName ?? _world.Clubs[group.ClubId].Name)+"  –  "+section.Opponent+
                (paid?.Result!=null ? $"    {fixture.Home}–{fixture.Away}" : ""),20,Ink);
            Rule(paper,RuleInk,1);
            var body=ColumnBody(paper);
            body.AddThemeConstantOverride("separation",10);
            if (paid!=null)
            {
                OverviewLabel(body,MatchDate(paid.Ordered)+"   /   "+T("Paid by ","Заказ оплатила группа ")+OrganizationName(owner),19,Ink);
                OverviewLabel(body,T("Delegate","Ответственный")+"   /   "+CharacterName(paid.Volunteer),19,Ink);
                Budget(body,paid);
                BoldLabel(body,SectionOutcome(paid),22,Burgundy).Name="project-section-record";
                return;
            }
            if (section.Local is {} local)
            {
                var until=MatchDate(fixture.Day.AddDays(-section.PreparationDays));
                OverviewLabel(body,T(local.En,local.Ru)+"  "+T($"Send artwork by {until}.",$"Эскиз принимают до {until}."),
                    17,Ink).Name="project-section-deadline";
            }
            var members=_simulator.SectionVolunteers(owner,fixture.Day);
            var member=StudyOptions(body,"project-section-member",T("Delegate","Ответственный"));
            member.ClipText=true;
            foreach (var person in members) member.AddItem(T("Delegate","Ответственный")+"   /   "+CharacterName(person));
            if (members.Count==0)
            {
                member.AddItem(T("No delegate available","Нет свободного участника"));
                member.Disabled=true;
            }
            var terms=ColumnBody(body);
            terms.AddThemeConstantOverride("separation",10);
            void Quote()
            {
                ClearChildren(terms);
                var review=_simulator.ReviewSectionPrint(owner,fixture.Id,drawing.Id,edition.Number,
                    members.Count==0 ? default : members[member.Selected]);
                var offer=review.Terms;
                Budget(terms,offer);
                var why=review.Limit switch
                {
                    SectionLimit.Authority=>T("Resolve the leadership or mandate dispute first.","Сначала решите вопрос о руководстве и полномочиях."),
                    SectionLimit.Edition=>T("Choose an active original design without imported images.","Выберите активный эскиз без импортированных изображений."),
                    SectionLimit.Preparation=>T("The hall has closed its print run.","Зал уже закрыл приём эскизов."),
                    SectionLimit.Hall=>T("Sold out.","В зале нет свободных мест."),
                    SectionLimit.Football=>T("Football has priority that day.","День уже отдан футболу."),
                    SectionLimit.Calendar=>T("The group has another commitment.","У группы уже есть обязательства."),
                    SectionLimit.Workshop=>T("Leave seven days between section jobs.","Между показами секций нужна неделя."),
                    SectionLimit.Volunteer=>T("No local print or logistics worker is free.","Нет свободного участника с опытом подготовки."),
                    SectionLimit.Money=>T("Not enough group funds.","Не хватает денег в кассе группы."),
                    SectionLimit.Vote=>T("Rejected · preserve football and material funds.","Отказ · сохраняем деньги на футбол и материалы."),
                    _=>T("Approved · paid from group funds only.","Одобрено · оплата только из кассы группы.")
                };
                if (review.ReturningCrew is { } prior)
                    why+="  "+T($"Two halls · {MatchDate(prior.Second.Day)}. No extra remake reserve.",
                        $"Два зала · {MatchDate(prior.Second.Day)}. Запас на переделку не нужен.");
                OverviewLabel(terms,why,19,Burgundy).Name="project-section-reason";
                var pay=AddButton(terms,T("Print and pay","В печать и оплатить")+"   /   "+Money(offer.Cost),()=>
                {
                    _simulator.CommissionSectionPrint(review);
                    ClearChildren(board);
                    BuildSectionDesk(board,owner,selection,offer.Match);
                });
                pay.CustomMinimumSize=new Vector2(0,46);
                pay.Name="project-section-pay";
                pay.Disabled=review.Limit!=null;
            }
            member.ItemSelected+=_=>Quote();
            Quote();
        }

        void Budget(VBoxContainer page,SectionPrint p)
        {
            OverviewLabel(page,T($"Paper {p.Cells}   +   ticket {Money(p.Ticket)}   /   total {Money(p.Cost)}",
                $"Бумага {p.Cells}   +   билет {Money(p.Ticket)}   /   всего {Money(p.Cost)}"),21,Ink);
            OverviewLabel(page,T("Group funds","Касса группы")+$"   /   {Money(p.Treasury)}  →  {Money(p.Treasury-p.Cost)}",19,Ink);
            var margin=p.Treasury-p.Cost-p.FootballReserve;
            OverviewLabel(page,T($"Football reserve {Money(p.FootballReserve)}   /   margin {Signed(margin)}",
                $"На футбол {Money(p.FootballReserve)}   /   остаток {Signed(margin)}"),19,Ink);
            Rule(page,RuleInk,1);
            if (p.Seats==0) return;
            string council=p.Rule switch
            {
                GovernanceKind.SingleLeader=>T("Leader","Лидер"),
                GovernanceKind.Democratic=>T("Assembly","Собрание"),
                _=>T("Council","Совет")
            };
            OverviewLabel(page,council+T($"   /   {p.Support} of {p.Seats} for · {p.Required} required",
                $"   /   за {p.Support} из {p.Seats} · нужно {p.Required}"),19,Ink);
            OverviewLabel(page,T("Chair","Ведущий")+"   /   "+CharacterName(p.Signer),19,Ink);
        }
        menu.ItemSelected+=n=>Show((int)n);
        Show(menu.Selected);
        menu.GrabFocus();
    }
}
