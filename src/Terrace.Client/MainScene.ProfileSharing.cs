using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private string InterestLabel(CareerAim aim) => aim switch
    {
        CareerAim.Community=>BiographyText("Volunteering","Волонтёрство"),
        CareerAim.Photography=>BiographyText("Photography","Фотография"),
        CareerAim.Artwork=>BiographyText("Design","Дизайн"),
        CareerAim.Press=>BiographyText("Reporting","Журналистика"),
        CareerAim.LocalSport=>BiographyText("Amateur sport","Любительский спорт"),
        CareerAim.Collecting=>BiographyText("Collecting","Коллекционирование"),
        _=>throw new ArgumentOutOfRangeException(nameof(aim))
    };

    private void BuildProfileSharing(VBoxContainer page,PersonalCareer career)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var sheet=DocumentSurface(page,"membership_card",Sheet,1,18,12);
        var row=Columns(sheet,22);
        var languages=ColumnBody(row);
        var hobbies=ColumnBody(row);
        var print=ColumnBody(row);
        var selected=career.Sharing;
        var names=new List<(string Term,Button Toggle)>();
        var papers=new List<(string Term,Button Toggle)>();
        var cultures=new List<(string Term,Button Toggle)>();
        var subjects=new List<(CareerAim Aim,Button Toggle)>();
        var buttons=new List<Button>();
        BoldLabel(languages,T("LANGUAGES","ЯЗЫКИ"),18,Burgundy);
        BoldLabel(hobbies,T("INTERESTS","ИНТЕРЕСЫ"),18,Burgundy);
        BoldLabel(print,T("IN THE MEMBERSHIP BOOK","В СПИСКЕ УЧАСТНИКОВ"),18,Burgundy);
        var current=DisclosedProfile(career.CharacterId);
        OverviewLabel(print,current.Length>0?current:T("No disclosures.","Открытых сведений нет."),18,Ink).Name="sharing-current";
        Rule(print,RuleInk,1);
        OverviewLabel(print,T("Only applied choices appear beside your name. Contacts, address, family and appointments remain private.",
            "Изменения видны после применения. Адрес, родные, знакомства и встречи остаются личными."),17,MutedInk);
        OverviewLabel(print,T("Change place under In my own words and views under My views. Blank entries stay unknown.",
            "Место можно открыть в разделе «О себе», взгляды — в разделе «Моя позиция». Пустые поля не публикуются."),17,MutedInk);
        var save=RoomLink(print,T("Apply changes","Применить изменения"),()=>
        {
            var spoken=names.Where(n=>n.Toggle.ButtonPressed).Select(n=>n.Term).ToArray();
            var fields=subjects.Where(s=>s.Toggle.ButtonPressed).Select(s=>s.Aim).ToArray();
            RunCareerAction(()=>
            {
                var legal=papers.Where(n=>n.Toggle.ButtonPressed).Select(n=>n.Term).ToArray();
                var links=cultures.Where(n=>n.Toggle.ButtonPressed).Select(n=>n.Term).ToArray();
                _simulator.SetBookVisibility(spoken.Length+fields.Length+legal.Length+links.Length==0?null:new ProfileSharing(spoken,fields)
                {
                    Citizenships=legal.Length==0 ? null : legal,
                    Cultures=links.Length==0 ? null : links
                });
                return T("Visibility applied. Save the campaign to keep this change.","Видимость изменена. Сохраните игру, чтобы запомнить выбор.");
            });
        });
        save.Name="sharing-save";
        save.Disabled=true;
        Button Choice(VBoxContainer col,string key,string title,bool open)
        {
            var button=AddButton(col,"",()=>{});
            button.Name="sharing-"+key;
            button.ToggleMode=true;
            button.ButtonPressed=open;
            button.AutowrapMode=TextServer.AutowrapMode.WordSmart;
            void Label(bool value)=>button.Text=title+"  /  "+(value?T("Public","Открыто"):T("Private","Для себя"));
            button.Toggled+=value=>
            {
                Label(value);
                save.Disabled=!buttons.Any(b=>b.ButtonPressed!=b.GetMeta("saved").AsBool());
            };
            button.SetMeta("saved",open);
            Label(open);
            buttons.Add(button);
            return button;
        }
        foreach (var name in career.Identity?.Languages??[])
        {
            var button=Choice(languages,"language-"+names.Count,name,selected?.Languages.Contains(name)==true);
            if (name.Any(c=>char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format))
            {
                button.Disabled=true;
                button.TooltipText=T("Edit hidden formatting first.","Сначала уберите скрытые знаки форматирования.");
            }
            names.Add((name,button));
        }
        if (names.Count==0)
            OverviewLabel(languages,T("List your languages under Profile and signature first.","Сначала добавьте языки в разделе «Профиль и подпись»."),17,Ink);
        foreach (var field in career.InterestExamples().Select(i=>i.Aim).Distinct().Order())
            subjects.Add((field,Choice(hobbies,"interest-"+field,InterestLabel(field),selected?.Interests.Contains(field)==true)));
        if (subjects.Count==0)
            OverviewLabel(hobbies,T("A finished project, volunteer shift, collected ticket or training session will appear here.",
                "Здесь появятся занятия после первого проекта, волонтёрской смены, билета в коллекции или тренировки."),17,Ink);
        Rule(languages,RuleInk,1);
        BoldLabel(languages,T("CITIZENSHIPS","ГРАЖДАНСТВА"),18,Burgundy);
        foreach (var name in career.Identity?.Citizenships??[])
        {
            var button=Choice(languages,"citizenship-"+papers.Count,name,selected?.Citizenships?.Contains(name)==true);
            if (name.Any(c=>char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format))
            {
                button.Disabled=true;
                button.TooltipText=T("Edit hidden formatting first.","Сначала уберите скрытые знаки форматирования.");
            }
            papers.Add((name,button));
        }
        if (papers.Count==0)
            OverviewLabel(languages,T("Unspecified · Profile and signature","Не указаны · Профиль и подпись"),17,Ink);
        Rule(hobbies,RuleInk,1);
        BoldLabel(hobbies,T("CULTURES","КУЛЬТУРЫ"),18,Burgundy);
        var description=career.CurrentDescription;
        foreach (var term in description.Cultures)
            cultures.Add((term,Choice(hobbies,"culture-"+cultures.Count,term,
                description.ShareCultures || selected?.Cultures?.Contains(term)==true)));
        if (cultures.Count==0)
            OverviewLabel(hobbies,T("Unspecified · In my own words","Не указаны · О себе"),17,Ink);
        if (buttons.Count>0)
            RoomLink(print,T("Clear all four lists","Снять отметки в четырёх списках"),()=>
            {
                foreach (var button in buttons) button.ButtonPressed=false;
            },arrow:false).Name="sharing-clear";
    }
}
