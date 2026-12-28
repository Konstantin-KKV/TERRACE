using Godot;
using System;
using System.Linq;
using Terrace.Core;
using Terrace.Application;

public partial class MainScene
{
    private string BiographyRole(BiographySource proof) => proof.Work switch
    {
        BiographyWork.Volunteer=>CrewTitle(proof.Role.Value),
        BiographyWork.Editing=>BiographyText("Distributed issue","Выпуск в обращении"),
        BiographyWork.Curation=>BiographyText("Exhibition curator","Куратор показа"),
        BiographyWork.Teaching=>BiographyText("Taught","Занятие с участником")+" · "+CharacterName(proof.Pupil.Value),
        BiographyWork.Artwork=>BiographyText("Work shown","Показанная работа"),
        BiographyWork.Journey=>BiographyText("Away support","Выезд"),
        _=>BiographyText("Project crew","Участие в проекте")
    };

    private void HistoryOfMembers(Container page,SupporterYearbook book,DateOnly through)
    {
        var group=GetSelectedOrganization().Id;
        var lives=GroupBiography.Through(_world,group,book,through);
        if(lives.Count==0) return;
        Rule(page,RuleInk,1);
        var heading=BiographyText("People in our history","Люди в истории группы");
        CareerKicker(page,heading.ToUpper(UiCulture),Burgundy);
        var people=StudyOptions(page,"archive-people",heading,lives.Select(p=>CharacterName(p.Person)).ToArray());
        var leaf=ColumnBody(page);
        void Draw(int i)
        {
            ClearChildren(leaf);
            var life=lives[i];
            var head=Columns(leaf,12);
            AddCareerPortrait(head,_world.Characters[life.Person],104);
            var copy=ColumnBody(head);
            var first=life.Evidence.First().Day;
            var last=life.Evidence.Last().Day;
            var interval=OverviewLabel(copy,$"{first.Year}–{last.Year}",23,Ink);
            interval.Name="archive-life-years";
            interval.SetMeta("person",life.Person.Value.ToString());
            OverviewLabel(copy,BiographyText($"Documented days · {life.Days}",$"Дней участия · {life.Days}"),17,Ink);
            if(life.Retired is { } end)
                OverviewLabel(copy,BiographyText("Retired from duties","Передача дел")+"   /   "+MatchDate(end),16,Burgundy);
            var proof=life.Evidence.OrderByDescending(s=>s.Day).ThenByDescending(s=>s.Work).ToArray();
            var select=StudyOptions(leaf,"archive-life-sources",BiographyText("Source","Источник"),
                proof.Select(p=>MatchDate(p.Day)+"   /   "+BiographyRole(p)).ToArray());
            var caption=OverviewLabel(leaf,"",17,Ink);
            caption.Name="archive-life-contribution";
            var open=RoomLink(leaf,BiographyText("Open the record","Открыть запись"),
                ()=>OpenArchiveRecord(proof[select.Selected].Record));
            open.Name="archive-life-open";
            void Pick(int n)
            {
                var item=proof[n];
                caption.Text=BiographyRole(item);
                open.SetMeta("source",item.Record.Value.ToString("N"));
            }
            select.ItemSelected+=index=>Pick((int)index);
            Pick(0);
        }
        people.ItemSelected+=i=>Draw((int)i);
        Draw(0);
        Rule(page,RuleInk,1);
    }
}
