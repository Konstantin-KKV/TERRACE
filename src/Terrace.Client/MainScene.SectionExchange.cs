using Godot;
using System.Linq;
using Terrace.Core;

public partial class MainScene
{
    private string ExchangeHeading(SectionExchange e) =>
        (e.Introduction==null ? BiographyText("Programme exchange","Обмен программками")
            : BiographyText("Joint workshop shift","Общая смена в мастерской"))+" · "+CharacterName(e.Contact);

    private string SectionHeading(SectionPass pass,EventId id) => SectionTitle(pass.Game)+" · "+
        (pass.Receipt==id ? BiographyText("Ticket bought","Билет куплен")+" · "+Money(pass.Cost)
            : SectionMessage(pass.Result.Entry));

    private void SectionJournal(EventId id)
    {
        _storyOwner=_world.Career.CharacterId;
        _storyFilter=StoryKind.All;
        _storySelection=id;
        ReadPaper(_journalDesk,"career-path");
        FocusCareer("career-path-events");
    }

    private void SectionProof(Container note,Container links,PersonalCareer career,SectionPass pass,
        EventId id,SectionExchange exchange)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        PrintLine(note,SectionTitle(pass.Game),LongDate(pass.Day));
        if (exchange!=null)
        {
            PrintLine(note,CharacterName(exchange.Contact),OrganizationName(exchange.Circle));
            var hours=exchange.Introduction==null
                ? career.Commitments.Single(c=>c.RecordId==exchange.Action).Hours
                : career.Activities.Single(a=>a.RecordId==exchange.Action).Hours;
            SeasonLink(links,T("Time spent","Затрачено времени")+" · "+CareerUi("hours-short",hours),
                "section-action-source",()=>SectionJournal(exchange.Action));
            if (exchange.Introduction is { } first)
                SeasonLink(links,T("First meeting","Знакомство"),"section-intro-source",()=>SectionJournal(first));
        }
        else if (pass.Result is { } result && result.Record==id)
        {
            PrintLine(note,$"{result.Home}–{result.Away}",T("Attendance","Зрители")+" · "+result.Gate);
            PrintLine(note,T("Entry","Посещение"),SectionMessage(result.Entry));
        }
        SeasonLink(links,T("Original ticket","Исходный билет"),"section-ticket-source",()=>
        {
            _sectionsOpen=true;
            _sectionFilter=null;
            _selectedGame=pass.Match;
            VisitStorySource("sport");
        });
    }

    private void AnnualSectionTickets(Container page,int year)
    {
        var career=_world.Career;
        if (career.SectionPasses is not { Count:>0 } all) return;
        var receipts=all.Where(p=>p.Bought.Year==year).ToArray();
        var games=all.Where(p=>p.Day.Year==year && p.Result!=null).ToArray();
        var meetings=(career.SectionFriends??[]).Where(e=>e.Day.Year==year).ToArray();
        if (receipts.Length+games.Length+meetings.Length==0) return;
        var attended=games.Count(p=>p.Result.Entry==SectionEntry.Present);
        var cost=Money(receipts.Sum(p=>p.Cost));
        var title=BiographyText($"Other sections   /   attended {attended} of {games.Length}   ·   paid {cost}",
            $"Другие секции   /   посещено {attended} из {games.Length}   ·   оплачено {cost}");
        BoldLabel(page,title,18,Ink).Name="section-annual-totals";
        var line=Columns(page,10);
        var picker=new OptionButton{Name="section-year-list",FitToLongestItem=false,ClipText=true,
            SizeFlagsHorizontal=SizeFlags.ExpandFill,SizeFlagsStretchRatio=2,AccessibilityName=title};
        line.AddChild(picker);
        var entries=meetings.Select(e=>(e.Day,e.Receipt,ExchangeHeading(e)))
            .Concat(games.Select(p=>(p.Day,p.Result.Record,SectionHeading(p,p.Result.Record))))
            .Concat(receipts.Select(p=>(p.Bought,p.Receipt,SectionHeading(p,p.Receipt))))
            .OrderByDescending(item=>item.Item1).ToArray();
        foreach (var (day,_,text) in entries)
        {
            var name=MatchDate(day)+"   /   "+text;
            picker.AddItem(name);
            picker.SetItemTooltip(picker.ItemCount-1,name);
        }
        SeasonLink(line,BiographyText("My journal","В дневник"),"section-year-source",
            ()=>SectionJournal(entries[picker.Selected].Item2));
    }

    private void ProgrammeExchange(Container page,PersonalCareer career,SectionPass pass)
    {
        if (pass.Result?.Entry!=SectionEntry.Present) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        if (career.SectionFriends?.SingleOrDefault(e=>e.Match==pass.Match) is { } finished)
        {
            Rule(page,RuleInk,1);
            var what=finished.Introduction==null ? T("Programme exchange","Обмен программками")
                : T("Joint workshop shift","Общая смена в мастерской");
            BoldLabel(page,what+"   /   "+OverviewDate(finished.Day),18,Ink).Name="section-contact-filed";
            OverviewLabel(page,CharacterName(finished.Contact)+"  ·  "+_world.Organizations[finished.Circle].Name,18,Burgundy);
            return;
        }
        var end=pass.Day.AddDays(System.Math.Min(SectionExchange.Days,System.DateOnly.MaxValue.DayNumber-pass.Day.DayNumber));
        if (end<_world.CurrentDate) return;
        var list=_simulator.SectionContacts(pass.Match);
        Rule(page,RuleInk,1);
        var until=MatchDate(end);
        if (list.Count==0)
        {
            OverviewLabel(page,T($"No one is free to meet today. Ticket holders can ask through {until}.",
                $"Сегодня никто не может встретиться. По этому билету можно искать компанию до {until}."),17,MutedInk)
                .Name="section-contact-empty";
            return;
        }
        CareerKicker(page,T("HOLD ON TO YOUR TICKET   /   THROUGH ","ПО БИЛЕТУ   /   ДО ")+until,Burgundy);
        var contacts=new OptionButton{Name="section-contact",FitToLongestItem=false,ClipText=true,
            SizeFlagsHorizontal=SizeFlags.ExpandFill,AccessibilityName=T("Who to meet","С кем встретиться")};
        foreach (var item in list)
        {
            var group=_world.Organizations[item.Circle];
            var football=group.ClubId==_world.PrimaryClub(career.CharacterId) ? "" : "  ·  "+_world.Clubs[group.ClubId].Name;
            contacts.AddItem(CharacterName(item.Contact)+"   /   "+group.Name+football);
        }
        page.AddChild(contacts);
        var lead=OverviewLabel(page,"",17,Ink);
        var meet=RoomLink(page,"",()=>
        {
            var offer=list[contacts.Selected];
            RunCareerAction(()=>
            {
                _simulator.AcceptSectionContact(offer);
                _selectedGame=pass.Match;
                return CharacterName(offer.Contact)+" · "+SectionTitle(pass.Game);
            },"society-history");
        });
        meet.Name="section-answer";
        void Terms()
        {
            var choice=list[contacts.Selected];
            var once=choice.Intro==null;
            var host=_world.Organizations[choice.Circle];
            var sectionList=string.Join(", ",SportingSociety.For(_world,host.ClubId).Sections
                .Where(s=>s.Game!=pass.Game && SectionExchange.Hosts(_world.Characters[choice.Contact],s))
                .Select(s=>SectionTitle(s.Game)));
            var reason=CareerRestrictionText(choice.Blocked);
            lead.Text=reason ?? (once ? sectionList.Length>0
                ? T("Also follows ", "Другие интересы · ")+sectionList : T("Exchange programmes after the game.","Можно обменяться программками.")
                : T("You met at another section. A joint shift costs energy and counts as volunteering.",
                    "Вы познакомились на другой секции. Смена отнимет силы и пойдёт в зачёт волонтёрства."));
            if (host.ClubId!=_world.PrimaryClub(career.CharacterId))
                lead.Text+=T(" Your football club stays the same."," Ваш футбольный клуб не изменится.");
            meet.Text=(once ? T("Swap programmes","Обменяться программками") : T("Work together","Выйти вместе в мастерскую"))
                +T($" · {choice.Hours} h",$" · {choice.Hours} ч")+"   →";
            SetAvailability(meet,reason);
            meet.SetMeta("shift",!once);
        }
        contacts.ItemSelected+=_=>Terms();
        Terms();
    }
}
