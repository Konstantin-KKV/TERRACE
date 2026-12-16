using Godot;
using System.Linq;
using Terrace.Core;

public partial class MainScene
{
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
        foreach (var item in list) contacts.AddItem(CharacterName(item.Contact)+"   /   "+_world.Organizations[item.Circle].Name);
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
            var sectionList=string.Join(", ",System.Enum.GetValues<SectionGame>()
                .Where(g=>g!=pass.Game && SectionExchange.Interest(_world.Characters[choice.Contact],g)).Select(SectionTitle));
            var reason=CareerRestrictionText(choice.Blocked);
            lead.Text=reason ?? (once ? sectionList.Length>0
                ? T("Also follows ", "Другие интересы · ")+sectionList : T("Exchange programmes after the game.","Можно обменяться программками.")
                : T("You met at another section. A joint shift costs energy and counts as volunteering.",
                    "Вы познакомились на другой секции. Смена отнимет силы и пойдёт в зачёт волонтёрства."));
            meet.Text=(once ? T("Swap programmes","Обменяться программками") : T("Work together","Выйти вместе в мастерскую"))
                +T($" · {choice.Hours} h",$" · {choice.Hours} ч")+"   →";
            SetAvailability(meet,reason);
            meet.SetMeta("shift",!once);
        }
        contacts.ItemSelected+=_=>Terms();
        Terms();
    }
}
