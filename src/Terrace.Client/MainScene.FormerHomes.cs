using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using Terrace.Core;

public partial class MainScene
{
    private Func<SelfDescription,SelfDescription> EarlierAddresses(VBoxContainer page,PersonalCareer career,Action edited)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var current=career.CurrentDescription;
        var birth=_world.Characters[career.CharacterId].BirthDate.Year;
        var through=career.StartedOn.Year-1;
        var fold=new FoldableContainer {Name="former-homes",Folded=true,
            Title=T("Names and earlier homes · private","Имя и прежние адреса · личное")};
        page.AddChild(fold);
        var paper=new VBoxContainer();
        fold.AddChild(paper);
        var personal=Columns(paper,12);
        LineEdit NameField(string key,string prompt,string text,int limit)
        {
            var cell=new LineEdit {Name="private-"+key,PlaceholderText=prompt,AccessibilityName=prompt,Text=text??"",
                MaxLength=limit,SizeFlagsHorizontal=SizeFlags.ExpandFill};
            cell.TextChanged+=_=>edited();
            personal.AddChild(cell);
            return cell;
        }
        var given=NameField("given",T("Private given name","Имя в дневнике"),current.PrivateNames?.Given,36);
        var family=NameField("family",T("Family name","Фамилия"),current.PrivateNames?.Family,36);
        var hometown=NameField("hometown",T("Hometown","Родной город"),current.PrivateNames?.Hometown,SupporterIdentity.MaximumTerm);
        personal=Columns(paper,12);
        var english=NameField("en",T("Full name in English","Полное имя на английском"),current.PrivateNames?.InEnglish,73);
        var russian=NameField("ru",T("Full name in Russian","Полное имя на русском"),current.PrivateNames?.InRussian,73);
        var familyFirst=AddButton(personal,"",()=>{});
        familyFirst.Name="private-order";
        familyFirst.ToggleMode=true;
        familyFirst.ButtonPressed=current.PrivateNames?.FamilyFirst==true;
        var sample=OverviewLabel(paper,"",17,Ink);
        sample.Name="private-name-preview";
        PersonalNames Proposed()
        {
            var en=english.Text.Trim();
            var ru=russian.Text.Trim();
            var names=PersonalNames.Optional(given.Text.Trim(),family.Text.Trim(),hometown.Text.Trim());
            if (en.Length+ru.Length==0 && !familyFirst.ButtonPressed) return names;
            return (names??new("","","")) with {FamilyFirst=familyFirst.ButtonPressed,
                InEnglish=en.Length==0?null:en,InRussian=ru.Length==0?null:ru};
        }
        void Preview()
        {
            bool two=given.Text.Trim().Length!=0 && family.Text.Trim().Length!=0;
            familyFirst.Disabled=!two;
            if (!two) familyFirst.SetPressedNoSignal(false);
            familyFirst.Text=familyFirst.ButtonPressed ? T("Family name first","Сначала фамилия") : T("Given name first","Сначала имя");
            var draft=Proposed();
            if (draft?.Valid()==false)
                sample.Text=T("Enter a name before adding a spelling. Use letters and name punctuation.",
                    "Сначала укажите имя или фамилию. Для вариантов используйте буквы и знаки в составе имени.");
            else if (draft is {Full.Length:>0})
                sample.Text=T("Original · ","Исходное имя · ")+draft.Full+"    /    EN · "+draft.ForReader(false)+"    /    RU · "+draft.ForReader(true);
            else sample.Text=T("Optional spellings appear only in your personal journal. Your public signature stays separate.",
                "Варианты имени используются в личном дневнике. Публичная подпись задаётся отдельно.");
        }
        foreach(var cell in new[]{given,family,english,russian}) cell.TextChanged+=_=>Preview();
        familyFirst.Toggled+=_=>{Preview();edited();};
        Preview();
        var header=Columns(paper,12);
        var label=BoldLabel(header,T("Country of origin","Страна происхождения"),17,Burgundy);
        label.AutowrapMode=TextServer.AutowrapMode.Off;
        var origin=new LineEdit {Name="former-origin",MaxLength=SupporterIdentity.MaximumTerm,
            AccessibilityName=label.Text,Text=current.OriginCountry??"",PlaceholderText=T("Optional","По желанию"),
            SizeFlagsHorizontal=SizeFlags.ExpandFill};
        origin.TextChanged+=_=>edited();
        header.AddChild(origin);
        OverviewLabel(paper,T($"Former homes in order, from {birth} to {through}. Give whole years without overlaps. Leave gaps if unsure.",
            $"Где вы жили с {birth} по {through} год. Укажите годы по порядку, без пересечений. Неизвестные периоды можно пропустить."),17,MutedInk);
        var rows=new VBoxContainer();
        paper.AddChild(rows);
        var homes=new List<(LineEdit Start,LineEdit End,LineEdit Town,LineEdit Country)>();
        Button append=null;
        int next=0;
        void Add(FormerHome saved)
        {
            var n=next++;
            var row=Columns(rows,8);
            LineEdit Field(string key,string hint,string text,bool year)
            {
                var cell=new LineEdit {Name=$"former-{key}-{n}",PlaceholderText=hint,AccessibilityName=hint,Text=text??"",
                    MaxLength=year?4:SupporterIdentity.MaximumTerm,SizeFlagsHorizontal=year?SizeFlags.Fill:SizeFlags.ExpandFill,
                    CustomMinimumSize=new Vector2(year?112:120,40)};
                cell.TextChanged+=_=>edited();
                row.AddChild(cell);
                return cell;
            }
            var item=(Field("from",T("From","С года"),saved?.From.ToString(),true),
                Field("until",T("Through","По год"),saved?.Until.ToString(),true),
                Field("city",T("City","Город"),saved?.City,false),
                Field("country",T("Country","Страна"),saved?.Country,false));
            homes.Add(item);
            var remove=RoomLink(row,T("Remove","Убрать"),()=>
            {
                edited();
                homes.Remove(item);
                rows.RemoveChild(row);
                row.QueueFree();
                append.Disabled=false;
            },arrow:false);
            remove.Name="former-remove-"+n;
            append.Disabled=homes.Count>=SupporterIdentity.MaximumEntries;
            if (saved==null) { edited(); item.Item1.GrabFocus(); }
        }
        append=RoomLink(paper,T("Add a former home","Добавить место жительства"),()=>Add(null));
        append.Name="former-add";
        foreach (var home in current.PreviousHomes??[]) Add(home);
        OverviewLabel(paper,T("This is a private recollection. It does not grant citizenship, local access or match stamps.",
            "Личное воспоминание. Оно не даёт гражданства, доступа к местным встречам или отметок о матчах."),16,MutedInk);
        return data=>
        {
            var name=origin.Text.Trim();
            var places=new List<FormerHome>();
            foreach (var (start,end,city,country) in homes)
            {
                int.TryParse(start.Text,out var from);
                int.TryParse(end.Text,out var until);
                places.Add(new(from,until,city.Text.Trim(),country.Text.Trim()));
            }
            return data with {OriginCountry=name.Length==0?null:name,PreviousHomes=places.Count==0?null:places.ToArray(),
                PrivateNames=Proposed()};
        };
    }
}
