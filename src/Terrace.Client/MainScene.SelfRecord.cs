using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private int _profileLeaf;
    private CivicTopic _reviewTopic;
    private CharacterId? _profileSubject;
    private string[] Places() => _russian
        ? ["Не указано","Город","Регион","Страна","Несколько мест"]
        : ["Unspecified","City","Region","Country","Several places"];
    private string[] Politics() => _russian
        ? ["Не указано","Нейтралитет","Пока нет решения","Не интересуюсь","Против агитации","Активно участвую","Своя позиция"]
        : ["Unspecified","Neutral","Undecided","Uninterested","Against campaigning","Actively involved","Independent"];
    private string[] Subjects() => _russian
        ? ["Независимость от клуба","Традиции трибуны","Доверие к институтам","Политика на трибуне","Автономия региона",
            "Национализм","Интернационализм","Равенство","Коммерциализация","Частная собственность",
            "Голос болельщиков","Общественная собственность","Бойкоты"]
        : ["Independence from the club","Stand traditions","Trust in institutions","Politics on the stand","Regional autonomy",
            "Nationalism","Internationalism","Equality","Commercialization","Private ownership",
            "Supporter democracy","Community ownership","Boycotts"];
    private string[] Positions() => _russian
        ? ["Против","Скорее против","Нейтрально","Скорее за","За"]
        : ["Oppose","Lean against","Neutral","Lean in favour","Support"];
    private string[] Audiences() => _russian
        ? ["Для себя","Если спросят","Открыто"] : ["Private","If asked","Openly"];

    private string SelfSummary(SelfRecord entry)
    {
        if (entry.View is { } view)
            return $"{Subjects()[(int)view.Topic]} · {Positions()[2+view.Value]} · {Audiences()[(int)view.Audience]}";
        var card = entry.Description;
        var labels = new[] {card.Region, string.Join(", ",card.Cultures),
            card.Politics == PoliticalLife.Unspecified ? "" : Politics()[(int)card.Politics]};
        var text = string.Join(" · ",labels.Where(l => l.Length>0));
        return text.Length>0 ? text : BiographyText("Personal details revised","Изменены сведения о себе");
    }

    private string DisclosedProfile(CharacterId id)
    {
        var visible = _simulator.IntroductionOf(id);
        var lines = new List<string>();
        if (visible.Region.Length>0) lines.Add(visible.Region);
        if (visible.Belonging != LocalIdentity.Unspecified) lines.Add(Places()[(int)visible.Belonging]);
        if (visible.Cultures.Count!=0) lines.Add(string.Join(", ",visible.Cultures));
        if (visible.Politics != PoliticalLife.Unspecified) lines.Add(Politics()[(int)visible.Politics]);
        foreach (var (topic,stance) in visible.Views)
            lines.Add($"{Subjects()[(int)topic]} — {Positions()[2+2*stance]}");
        return string.Join("   /   ",lines);
    }

    private void BuildSelfNotebook(VBoxContainer page,FoldableContainer identity,PersonalCareer career)
    {
        if (_profileSubject!=career.CharacterId)
        {
            _profileSubject = career.CharacterId;
            _profileLeaf = 0;
            _reviewTopic = default;
        }
        string T(string en,string ru) => BiographyText(en,ru);
        var index = new HBoxContainer();
        page.AddChild(index);
        var plates = SymbolRegistry.Notebook(_world,_world.CurrentDate).ToArray();
        var titles = new List<string>{T("Profile and signature","Профиль и подпись"),T("In my own words","О себе"),T("My views","Моя позиция")};
        if (plates.Length != 0) titles.Add(T("My symbols","Мои символы"));
        var leaves = new VBoxContainer[titles.Count];
        var tabs = new Button[titles.Count];
        if (career.PersonalMark(SymbolContext.Notebook,_world.CurrentDate) is { } badge)
            SymbolBlock.Set(SymbolBlock.Box(index,"symbol-notebook-cover"),badge,_russian,_world.CurrentDate);
        void Select(int selected)
        {
            _profileLeaf = selected;
            for (int i=0;i<tabs.Length;++i)
            {
                leaves[i].Visible = i==selected;
                tabs[i].SetPressedNoSignal(i==selected);
            }
            _campaignScroll.ScrollVertical = 0;
        }
        for (int i=0;i<tabs.Length;++i)
        {
            var n = i;
            var tab = tabs[i] = AddButton(index,titles[i],() => Select(n));
            tab.Name = "profile-tab-" + i;
            tab.ToggleMode = true;
            tab.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            leaves[i] = new VBoxContainer();
            page.AddChild(leaves[i]);
        }
        UnfoldPaper(leaves[0],identity);
        var id = career.CharacterId;
        var card = career.CurrentDescription;
        var pageOne = DocumentSurface(leaves[1],"membership_card",Sheet,1,18,12);
        var strip = Columns(pageOne,22);
        var left = ColumnBody(strip);
        var centre = ColumnBody(strip);
        var right = ColumnBody(strip);
        LineEdit Entry(VBoxContainer col,string key,string text,string label,int max = SupporterIdentity.MaximumTerm)
        {
            BoldLabel(col,label,17,Ink);
            var input = new LineEdit { Name = "self-"+key,Text = text,MaxLength = max,AccessibilityName = label,
                PlaceholderText = T("Optional","По желанию"),SizeFlagsHorizontal = SizeFlags.ExpandFill };
            col.AddChild(input);
            return input;
        }
        OptionButton Choice(VBoxContainer col,string key,int initial,string label,string[] values)
        {
            BoldLabel(col,label,17,Ink);
            var field = new OptionButton { Name = "self-"+key,AccessibilityName = label,SizeFlagsHorizontal = SizeFlags.ExpandFill };
            foreach (var value in values) field.AddItem(value);
            field.Select(initial);
            col.AddChild(field);
            return field;
        }
        Button Share(VBoxContainer col,string key,string text,bool yes)
        {
            var button = AddButton(col,"",() => { });
            button.ToggleMode = true;
            button.ButtonPressed = yes;
            button.Name = "self-share-"+key;
            button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            void Label(bool open) => button.Text = text+" · "+(open ? T("Public","Открыто") : T("Private","Для себя"));
            button.Toggled += Label;
            Label(yes);
            return button;
        }
        var birth = Entry(left,"birth",card.Birthplace,T("Birthplace","Место рождения"));
        var nation = Entry(left,"nation",card.Nationality,T("National identity","Национальная идентичность"));
        var ethnicity = Entry(left,"ethnicity",card.Ethnicity,T("Ethnic identity","Этническая идентичность"));
        var cultures = Entry(left,"culture",string.Join("; ",card.Cultures),T("Cultures · use semicolons","Культуры · через точку с запятой"),496);
        var exposeCultures = Share(left,"culture",T("Cultures","Культуры"),card.ShareCultures);
        var region = Entry(centre,"region",card.Region,T("Place I identify with","Близкое мне место"));
        var local = Choice(centre,"home",(int)card.Belonging,T("Strongest attachment","Самая тесная связь"),Places());
        var exposePlace = Share(centre,"place",T("Place and attachment","Место и связь"),card.SharePlace);
        var politics = Choice(centre,"politics",(int)card.Politics,T("Political participation","Участие в политике"),Politics());
        var exposePolitics = Share(centre,"politics",T("Participation","Участие"),card.SharePolitics);
        var faith = Entry(right,"faith",card.Affiliation,T("Religious affiliation","Вероисповедание"));
        var tradition = Entry(right,"tradition",card.Tradition,T("Family tradition","Семейная традиция"));
        var practice = Entry(right,"practice",card.Practice,T("Personal observance","Личная практика"));
        OverviewLabel(right,T("Only fields marked Public appear in the membership book. Faith, origins and citizenship stay private.",
            "В списке участников видны только открытые строки. Вера, происхождение и гражданство остаются личными."),18,MutedInk);
        Rule(pageOne,RuleInk,1);
        var notice = OverviewLabel(pageOne,T("A description changes neither your address nor your vote.",
            "Эти сведения не меняют адрес и не определяют ваш голос."),18,Ink);
        RoomLink(pageOne,T("Save my description","Записать в дневник"),() =>
        {
            var names = cultures.Text.Split(';',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
            var data = new SelfDescription(birth.Text.Trim(),nation.Text.Trim(),ethnicity.Text.Trim(),region.Text.Trim(),
                names,(LocalIdentity)local.Selected,(PoliticalLife)politics.Selected,faith.Text.Trim(),tradition.Text.Trim(),practice.Text.Trim(),
                exposePlace.ButtonPressed,exposeCultures.ButtonPressed,exposePolitics.ButtonPressed);
            if (!data.Valid() || data.Same(card))
            {
                notice.Text = data.Same(card) ? T("Nothing has changed.","Изменений нет.") :
                    T("Choose up to eight distinct cultures. Only filled fields can be public.",
                        "Укажите до восьми разных культур. Открыть можно только заполненные поля.");
                return;
            }
            RunCareerAction(() => { _simulator.DescribeSelf(data); return T("Profile updated.","Сведения сохранены."); });
        }).Name = "self-commit";
        var paper = DocumentSurface(leaves[2],"document",Sheet,1,18,12);
        var sheet = Columns(paper,24);
        var opinion = ColumnBody(sheet);
        var result = ColumnBody(sheet);
        var levels = _russian ? new[] {"Низкая","Средняя","Высокая"} : new[] {"Low","Medium","High"};
        var topic = Choice(opinion,"topic",(int)_reviewTopic,T("Issue","Тема"),Subjects());
        var value = Choice(opinion,"view",2,T("My view","Моя оценка"),Positions());
        var salience = Choice(opinion,"importance",1,T("Importance","Важность"),levels);
        var confidence = Choice(opinion,"confidence",1,T("Confidence","Уверенность"),levels);
        var audience = Choice(opinion,"audience",0,T("When I will say so","Когда говорить об этом"),Audiences());
        var prior = BoldLabel(result,"",20,Burgundy);
        var impact = OverviewLabel(result,"",19,Ink);
        void Recall(int i)
        {
            _reviewTopic = (CivicTopic)i;
            var current = career.PersonalView(_reviewTopic);
            value.Select(2+(current?.Value ?? 0));
            salience.Select((int)(current?.Salience ?? Importance.Medium));
            confidence.Select((int)(current?.Confidence ?? Importance.Medium));
            audience.Select((int)(current?.Audience ?? Disclosure.Private));
            prior.Text = current == null ? T("No personal entry","Личной записи пока нет") :
                T("On file · ","Записано · ")+Positions()[current.Value+2]+" · "+Audiences()[(int)current.Audience];
            impact.Text = _reviewTopic switch
            {
                CivicTopic.SupporterIndependence => T("Independence matters when the club offers to pay for displays.",
                    "Отношение к независимости влияет на обсуждение оплаты показов клубом."),
                CivicTopic.PoliticalActivism => T("This informs the stand’s neutrality debate and signed appeals. Only views marked open appear in current public counts.",
                    "Влияет на спор о нейтралитете и подпись под обращениями. В сводке группы учитываются только открытые позиции."),
                CivicTopic.Traditionalism => T("Tradition matters when members consider changing admission rules.",
                    "Отношение к традициям влияет на обсуждение правил приёма новичков."),
                _ => T("This opinion is part of your biography. The current council has no matching ballot.",
                    "Эта позиция войдёт в биографию. В совете пока нет такого голосования.")
            };
        }
        topic.ItemSelected += i => Recall((int)i);
        Recall((int)_reviewTopic);
        Rule(result,RuleInk,1);
        BoldLabel(result,T("IN THE MEMBERSHIP BOOK","В СПИСКЕ УЧАСТНИКОВ"),18,Burgundy);
        var visible = DisclosedProfile(id);
        OverviewLabel(result,visible.Length>0 ? visible : T("No disclosures.","Открытых сведений нет."),18,Ink).Name = "self-preview";
        OverviewLabel(result,T("Only open views are shown here. Earlier statements and votes stay on record.",
            "Здесь видны только открытые позиции. Сказанное на совете и поданные голоса останутся в протоколе."),17,MutedInk);
        RoomLink(opinion,T("Record this view","Записать позицию"),() =>
        {
            var view = new Conviction((CivicTopic)topic.Selected,value.Selected-2,(Importance)salience.Selected,
                (Importance)confidence.Selected,(Disclosure)audience.Selected);
            if (view == career.PersonalView(view.Topic)) { prior.Text = T("No change.","Изменений нет.");return; }
            RunCareerAction(() => { _simulator.ReflectOn(view); return T("View recorded.","Позиция записана."); });
        }).Name = "self-confirm-view";
        if (plates.Length > 0) BuildSymbolNotebook(leaves[3],career,plates);
        Select(Math.Min(_profileLeaf,tabs.Length-1));
    }
}
