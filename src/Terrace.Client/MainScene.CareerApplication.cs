using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    // Survives a terms preview for the same applicant. Never serialize a draft.
    private sealed class ApplicantDraft(WorldState world,CharacterId person)
    {
        public readonly WorldState Campaign=world;
        public readonly CharacterId Person=person;
        public readonly Dictionary<string,string> Text=new();
        public bool Public,Open;
        public CareerAim Aim;
        public int Portrait;
        public string Preview;
    }
    private ApplicantDraft _applicationDraft;

    private Func<CareerApplication> CareerApplicationForm(VBoxContainer sheet,Character chosen)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        if (_applicationDraft?.Campaign!=_world || _applicationDraft.Person!=chosen.Id)
            _applicationDraft=new ApplicantDraft(_world,chosen.Id)
                {Aim=_startRoute is { } suggested ? SupporterStart.Aim(suggested) : CareerAim.None};
        var draft=_applicationDraft;
        var goalLine=BoldLabel(sheet,"",19,Burgundy);
        goalLine.Name="opening-goal";
        var languageLine=OverviewLabel(sheet,"",18,Ink);
        languageLine.Name="opening-languages";
        Label warning=null;
        var fold=new FoldableContainer {Name="application-details",Folded=!draft.Open,
            Title=T("Personal details and first goal · optional","Анкета и первая цель · по желанию")};
        sheet.AddChild(fold);
        var page=new VBoxContainer();
        fold.AddChild(page);
        fold.FoldingChanged+=closed=>draft.Open=!closed;
        OverviewLabel(page,T("Private name for your journal. A public nickname also signs new reports and council entries.",
            "Личное имя видно в дневнике. Открытым прозвищем подписываются новые репортажи и записи совета."),16,MutedInk);
        var row=Columns(page,12);
        var left=ColumnBody(row);
        var right=ColumnBody(row);
        LineEdit Entry(VBoxContainer parent,string key,string title,int max=SupporterIdentity.MaximumTerm)
        {
            BoldLabel(parent,title,17,Ink);
            var field=new LineEdit {Name="application-"+key,MaxLength=max,AccessibilityName=title,
                Text=draft.Text.GetValueOrDefault(key,""),SizeFlagsHorizontal=SizeFlags.ExpandFill};
            field.TextChanged+=s=>
            {
                draft.Text[key]=s;
                if (warning!=null) warning.Visible=false;
            };
            parent.AddChild(field);
            return field;
        }
        var given=Entry(left,"given",T("Given name","Имя"),36);
        var family=Entry(left,"family",T("Family name","Фамилия"),36);
        var home=Entry(left,"hometown",T("Hometown","Родной город"));
        var birthplace=Entry(left,"birth",T("Birthplace","Место рождения"));
        var country=Entry(left,"origin",T("Country of origin","Страна происхождения"));
        var nickname=Entry(left,"nickname",T("Nickname","Прозвище"),Nameplate.Limit);
        var share=AddButton(left,"",()=>{});
        share.Name="application-share";
        share.ToggleMode=true;
        share.ButtonPressed=draft.Public;
        void SetPermission(bool open)
        {
            draft.Public=open;
            share.Text=open ? T("Public signature","Открытая подпись") : T("Private nickname","Личное прозвище");
        }
        SetPermission(draft.Public);
        share.Toggled+=SetPermission;
        const int max=(SupporterIdentity.MaximumTerm+2)*SupporterIdentity.MaximumEntries;
        var citizens=Entry(right,"citizenships",T("Citizenships","Гражданства"),max);
        CitizenshipLines(right,"application-official",_world.CurrentDate,citizens.Text.Split(';'),citizens);
        var roots=Entry(right,"roots",T("Ancestry","Семейное происхождение"),max);
        var languages=Entry(right,"languages",T("Languages","Языки"),max);
        OverviewLabel(right,T("Separate entries with a semicolon.","Разделяйте значения точкой с запятой."),16,MutedInk);
        var appearance=Entry(right,"appearance",T("Appearance","Внешность"),SupporterIdentity.MaximumAppearance);
        BoldLabel(right,T("First goal","Первая цель"),17,Ink);
        var goal=new OptionButton{Name="application-goal",FitToLongestItem=false,ClipText=true};
        right.AddChild(goal);
        foreach (CareerAim aim in Enum.GetValues<CareerAim>()) goal.AddItem(AimTitle(aim),(int)aim);
        goal.Select((int)draft.Aim);
        void DescribeGoal()
        {
            draft.Aim=(CareerAim)goal.GetSelectedId();
            goalLine.Text=T("First goal · ","Первая цель · ")+AimTitle(draft.Aim);
        }
        void DescribeLanguages(string raw)
        {
            var values=raw.Split(';',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
            languageLine.Visible = values.Length > 0;
            if (!languageLine.Visible)
            {
                languageLine.Text = "";
                return;
            }
            var shown=string.Join(", ",values.Take(2));
            if (values.Length>2) shown+=T($" and {values.Length-2} more",$" и ещё {values.Length-2}");
            languageLine.Text=T("Languages · ","Языки · ")+shown;
        }
        goal.ItemSelected+=_=>DescribeGoal();
        languages.TextChanged+=DescribeLanguages;
        DescribeGoal();
        DescribeLanguages(languages.Text);
        var key=CircuitPortraitChoices.Subject(_world,chosen.Id);
        var plates=CareerPortrait.Available(chosen)?CircuitPortraits.Available(key):[];
        if (plates.Length>0)
        {
            var photoRow=Columns(right,7);
            var photo=new TextureRect {Name="application-photo",CustomMinimumSize=new Vector2(90,90),
                ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCovered};
            photoRow.AddChild(photo);
            var picker=new OptionButton {Name="application-portrait",FitToLongestItem=false,ClipText=true,
                SizeFlagsHorizontal=SizeFlags.ExpandFill,SizeFlagsVertical=SizeFlags.ShrinkCenter};
            photoRow.AddChild(picker);
            picker.AddItem(T("Original","Исходный"),0);
            foreach (var art in plates) picker.AddItem($"P-{art.Number:D3}",art.Number);
            void Show(int number)
            {
                var image=number==0 ? SupporterMark(chosen.Id) : HistoricPlateImage(number,chosen.Id);
                photo.Texture=image??SupporterMark(chosen.Id);
                draft.Portrait=image==null?0:number;
                picker.Select(Math.Max(0,picker.GetItemIndex(draft.Portrait)));
                photo.AccessibilityName=picker.GetItemText(picker.Selected);
            }
            picker.ItemSelected+=_=>Show(picker.GetSelectedId());
            Show(picker.GetItemIndex(draft.Portrait)<0?0:draft.Portrait);
        }
        warning=OverviewLabel(page,"",17,Burgundy);
        void StartName(string _)
        {
            var candidate=PersonalNames.Optional(given.Text.Trim(),family.Text.Trim(),"");
            draft.Preview=candidate is {Full.Length:>0} && candidate.Valid() ? candidate.Full : CharacterName(chosen.Id);
            if (sheet.GetNodeOrNull<Button>("application-start") is { } begin)
                begin.Text=CareerUi("begin-as",draft.Preview);
        }
        given.TextChanged+=StartName;
        family.TextChanged+=StartName;
        StartName("");
        warning.Name="application-warning";
        warning.Visible=false;
        CareerApplication ErrorAt(string message,Control control)
        {
            fold.Folded=false;
            warning.Text=message;
            warning.Visible=true;
            control.GrabFocus();
            return null;
        }
        static string[] Terms(LineEdit field)=>field.Text.Split(';',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
        return ()=>
        {
            var name=PersonalNames.Optional(given.Text.Trim(),family.Text.Trim(),home.Text.Trim());
            if (name!=null && !name.Valid())
                return ErrorAt(T("Use letters in personal names.","В имени и фамилии используйте буквы."),given);
            if (!Nameplate.Valid(nickname.Text.Trim()) || draft.Public && nickname.Text.Trim().Length==0)
                return ErrorAt(T("Enter a valid nickname or keep it private.","Укажите прозвище для подписи или оставьте его личным."),nickname);
            var card=new SupporterIdentity(Terms(citizens),Terms(roots),Terms(languages),appearance.Text.Trim());
            bool empty=card.Citizenships.Count+card.Ancestries.Count+card.Languages.Count+card.Appearance.Length==0;
            if (!empty && !card.IsValid())
                return ErrorAt(T("Up to eight distinct entries per list, 60 characters each.",
                    "В каждом списке до восьми разных значений по 60 знаков."),citizens);
            var origin=country.Text.Trim();
            var proposal=new CareerApplication(name,empty?null:card,nickname.Text.Trim(),draft.Public,draft.Aim,
                draft.Portrait,birthplace.Text.Trim(),origin.Length==0?null:origin);
            return proposal.ValidFor(chosen) ? proposal :
                ErrorAt(T("Check the places and appearance.","Проверьте места и внешность."),birthplace);
        };
    }
}
