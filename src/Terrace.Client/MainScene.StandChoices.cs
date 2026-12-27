using System;
using System.Collections.Generic;
using Godot;
using Terrace.Application;
using Terrace.Core;

public partial class MainScene
{
    // Keep stable names for the closed control, navigation and accessibility.
    // The popup compares groups only when a club has more than one choice.
    private readonly Dictionary<string,string> _chooserNames=new();

    private void CompareStands()
    {
        if (_simulator==null || !_organizationSelector.Visible) return;
        var peers=_simulator.SharedClubDirectory();
        var menu=_organizationSelector.GetPopup();
        string T(string en,string ru)=>BiographyText(en,ru);
        for (int i=0;i<menu.ItemCount;i++)
        {
            var key=_organizationSelector.GetItemMetadata(i).AsString();
            if (!Guid.TryParse(key,out var value) || !peers.TryGetValue(new(value),out var row)) continue;
            var name=_chooserNames.TryGetValue(key,out var stored) ? stored : menu.GetItemText(i);
            _chooserNames[key]=name;
            var club=_world.Clubs[row.Club].Name;
            var policy=row.Rule switch
            {
                PolicyPosition.For=>T("Neutral stand","Нейтралитет"),
                PolicyPosition.Against=>T("Appeals by vote","Обращения по решению группы"),
                _=>row.Principle!=null ? RegionalPrinciples.Render(row.Principle,_russian) : ""
            };
            var system=GovernanceLabel(row.Governance);
            var identity=policy=="" ? system : policy;
            var under=row.Separated is { } split ? T("Independent since ","Отделились ")+MatchDate(split) :
                row.Founded is { } start ? T("Founded ","Основана ")+MatchDate(start) :
                row.FirstVisit is { } first ? T("First match ","Первый матч ")+MatchDate(first) : system;
            var tally=T($"Home {row.Home} · away {row.Away} · full displays {row.Displays}",
                $"Дома {row.Home} · выезды {row.Away} · полные показы {row.Displays}");
            var pieces=new List<string>{name,club};
            if (row.Closed) pieces.Add(T("Dissolved","Расформирована"));
            else pieces.Add(identity);
            if (identity!=under || row.Closed) pieces.Add(under);
            var full=string.Join("    /    ",pieces);
            menu.SetItemTooltip(i,full+"\n"+system+" · "+tally);
            // Bound the popup itself on small displays and preserve long
            // authored names in full in the normal item and tooltip.
            var font=menu.GetThemeFont("font");
            int size=menu.GetThemeFontSize("font_size");
            float remaining=GetViewportRect().Size.X-_organizationSelector.GetGlobalRect().Position.X-84;
            while(pieces.Count>1 && font.GetStringSize(full,HorizontalAlignment.Left,-1,size).X>remaining)
            {
                pieces.RemoveAt(pieces.Count-1);
                full=string.Join("    /    ",pieces);
            }
            menu.SetItemText(i,full);
        }
    }

    private void RestoreStandNames()
    {
        var menu=_organizationSelector.GetPopup();
        for(int i=0;i<menu.ItemCount;i++)
        {
            var key=_organizationSelector.GetItemMetadata(i).AsString();
            if (!_chooserNames.TryGetValue(key,out var name)) continue;
            menu.SetItemText(i,name);
            menu.SetItemTooltip(i,"");
        }
        _chooserNames.Clear();
    }
}
