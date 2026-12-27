using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using Terrace.Core;

public partial class MainScene
{
    private string RecognitionLabel(RecognitionField field)=>field switch
    {
        RecognitionField.Home=>BiographyText("Home matches","Домашние матчи"),
        RecognitionField.Away=>BiographyText("Away days","Выезды"),
        RecognitionField.Workshop=>BiographyText("Volunteer work","Волонтёрство"),
        RecognitionField.Press=>BiographyText("Published work","Публикации"),
        RecognitionField.Journeys=>BiographyText("Travel planning","Организация выездов"),
        RecognitionField.Assembly=>BiographyText("Motions","Инициативы"),
        RecognitionField.Teaching=>BiographyText("Teaching","Обучение"),
        _=>throw new ArgumentOutOfRangeException(nameof(field))
    };

    // Resolve only against rows already visible in this holder's diary.
    private void BuildRecognitionSources(VBoxContainer paper,PersonalCareer career,List<StoryEntry> visible)
    {
        var index=visible.ToLookup(e=>e.Id);
        var earned=career.RecognitionSources(_world).Where(s=>index.Contains(s.Source)).ToArray();
        if (earned.Length==0) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        Rule(paper,RuleInk,1);
        var fields=new OptionButton {Name="recognition-field",FitToLongestItem=false,ClipText=true,
            AccessibilityName=T("Kind of work","Чем запомнились")};
        var groups=earned.GroupBy(e=>e.Field).OrderByDescending(g=>g.Max(e=>e.Date)).ThenBy(g=>g.Key).ToArray();
        foreach(var group in groups) fields.AddItem(RecognitionLabel(group.Key)+"   /   "+group.Count(),(int)group.Key);
        paper.AddChild(fields);
        var list=new ItemList {Name="recognition-events",CustomMinimumSize=new Vector2(0,106),
            AccessibilityName=T("Source dates","Даты записей")};
        list.AddThemeFontSizeOverride("font_size",18);
        list.AddThemeConstantOverride("v_separation",8);
        RegisterEndKeys(list);
        paper.AddChild(list);
        var note=OverviewLabel(paper,"",17,Ink);
        note.Name="recognition-explained";
        RecognitionSource[] rows=[];
        void Read(int i)
        {
            if (i<0 || i>=rows.Length) return;
            var target=rows[i].Source;
            OpenLifeSource(target,index[target].First().Kind);
        }
        var link=RoomLink(paper,T("Read the dated entry","Открыть запись за этот день"),()=>
        {
            if (list.GetSelectedItems() is [var i]) Read(i);
        });
        link.Name="recognition-source";
        void Select(int i)
        {
            var entry=rows[i];
            var raw=rows.Where(r=>r.Date.Year==entry.Date.Year).Sum(r=>r.BaseValue);
            var age=_world.CurrentDate.Year-entry.Date.Year;
            var weight=age switch
            {
                0=>T("full weight","полный вес"),
                1=>T("half weight","половина веса"),
                2=>T("quarter weight","четверть веса"),
                _=>T("archive only","только в архиве")
            };
            note.Text=T($"In {entry.Date.Year} · {Math.Min(10,raw)}/10 before weighting · {weight}",
                $"{entry.Date.Year} год · {Math.Min(10,raw)}/10 до пересчёта · {weight}");
            if (raw>10) note.Text+=T(". Annual limit reached.",". Достигнут годовой предел.");
            link.SetMeta("source",entry.Source.Value.ToString());
            note.SetMeta("annual",Math.Min(10,raw));
        }
        void Populate()
        {
            rows=groups[fields.Selected].ToArray();
            list.Clear();
            foreach(var entry in rows)
            {
                var title=MatchDate(entry.Date)+"   /   "+index[entry.Source].First().Heading;
                var i=list.AddItem(title);
                list.SetItemTooltip(i,title);
                list.SetItemMetadata(i,entry.Source.Value.ToString());
            }
            list.Select(0);
            list.EnsureCurrentIsVisible();
            Select(0);
        }
        fields.ItemSelected+=_=>Populate();
        list.ItemSelected+=i=>Select((int)i);
        list.ItemActivated+=i=>Read((int)i);
        Populate();
    }
}
