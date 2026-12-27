using Godot;
using System;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private VBoxContainer _standAccounts;

    private string ReadingLabel(ReadingFocus focus)=>focus switch
    {
        ReadingFocus.Together=>BiographyText("The value of turning up together","Главное — собрались вместе"),
        ReadingFocus.Expense=>BiographyText("Was it worth the money?","Оправданны ли расходы?"),
        _=>BiographyText("Who could not come","Кто остался дома")
    };

    private string InterviewWitness(StandInterview entry) => CharacterName(entry.Speaker)+
        (entry.Retirement!=null ? BiographyText(" · retired from duties"," · после ухода от дел") : "");

    private string MemoryExcerpt(PersonalMemory source)
    {
        if(!_russian) return source.Summary;
        return source.Summary switch
        {
            "Raised the group banner at the home match."=>"На домашнем матче поднимали наш баннер.",
            "Attended the national friendly with the group."=>"Вместе ходили на товарищеский матч сборной.",
            "Stayed away under access rules or a boycott."=>"Пропуск матча из-за ограничений или бойкота.",
            var s when s.StartsWith("Travelled to the away match (",StringComparison.Ordinal)=> "С группой на выезде.",
            var s when s.StartsWith("Stayed home: ",StringComparison.Ordinal)=> "На выезд не хватило места.",
            _=>source.Summary
        };
    }

    private string InterviewText(StandInterview entry,PersonalMemory source)
    {
        var standing=InterviewWitness(entry);
        var original=MemoryExcerpt(source);
        var editor=CharacterName(entry.Editor);
        return BiographyText($"Recollection · {standing} · not independently verified\n“{original}”\nEditor’s interpretation · {editor}",
            $"Воспоминание · {standing} · без независимой проверки\n«{original}»\nТрактовка редактора · {editor}")+
            "\n"+ReadingLabel(entry.Focus);
    }

    private string FiledInterview(VisibleHistoryEntry item)
    {
        var entry=StandInterview.Decode(_world.History.First(e=>e.Id==item.Id));
        if(entry==null) return item.Text;
        var memory=_world.Memories.First(m=>m.Id==entry.Memory);
        return InterviewText(entry,memory);
    }

    private void ShowStandAccounts(VisibleHistoryEntry item)
    {
        var page=_standAccounts;
        ClearChildren(page);
        page.Visible=false;
        if(item==null || item.Type is not ("MatchdayOutcome" or StandInterview.FiledKind)) return;
        var group=GetSelectedOrganization().Id;
        if(item.Type==StandInterview.FiledKind)
        {
            var entry=StandInterview.Decode(_world.History.First(e=>e.Id==item.Id));
            if(entry==null || entry.Group!=group) return;
            page.Visible=true;
            RoomLink(page,BiographyText("Original attendance report","Исходный отчёт о явке"),()=>OpenArchiveRecord(entry.Fact))
                .Name="testimony-fact";
            if(entry.Previous is { } earlier)
                RoomLink(page,BiographyText("Earlier account","Предыдущее свидетельство"),()=>OpenArchiveRecord(earlier))
                    .Name="testimony-previous";
            return;
        }
        var accounts=_simulator.StandAccounts(group,item.Id);
        var offers=_simulator.StandInterviewOffers(group,item.Id);
        if(accounts.Count==0 && offers.Count==0) return;
        page.Visible=true;
        Rule(page,RuleInk,1);
        var contrast=accounts.Select(a=>a.Entry.Focus).Distinct().Skip(1).Any();
        var label=contrast ? BiographyText("Different interpretations · the report is unchanged",
                "Трактовки расходятся · отчёт сохранён без изменений")
            : BiographyText("Private recollections","Воспоминания для архива группы");
        OverviewLabel(page,label,18,Burgundy).Name="testimony-heading";
        if(accounts.Count>0)
        {
            var selector=StudyOptions(page,"testimony-history",label,accounts.Select(a=>
                MatchDate(a.Entry.Filed)+"   /   "+InterviewWitness(a.Entry)).ToArray());
            selector.Select(accounts.Count-1);
            var excerpt=OverviewLabel(page,"",17,Ink);
            excerpt.Name="testimony-view";
            void Pick(int i)
            {
                var account=accounts[i];
                excerpt.Text=InterviewText(account.Entry,account.Memory);
                excerpt.SetMeta("source",account.Paper.Value.ToString("N"));
            }
            selector.ItemSelected+=index=>Pick((int)index);
            Pick(accounts.Count-1);
            RoomLink(page,BiographyText("Open transcript","Открыть стенограмму"),()=>
                OpenArchiveRecord(accounts[selector.Selected].Paper)).Name="testimony-open";
        }
        if(offers.Count==0) return;
        var eligible=offers.DistinctBy(o=>o.Entry.Speaker).ToArray();
        var topics=offers.Select(o=>o.Entry.Focus).Distinct().ToArray();
        var select=StudyOptions(page,"testimony-witness",BiographyText("Willing speaker","Готовы рассказать"),
            eligible.Select(o=>InterviewWitness(o.Entry)).ToArray());
        var quote=OverviewLabel(page,"",17,Ink);
        quote.Name="testimony-excerpt";
        void Preview(int index)=>quote.Text=BiographyText("Personal note","Личная запись")+"   /   "+
            MatchDate(eligible[index].Memory.Date)+"\n«"+MemoryExcerpt(eligible[index].Memory)+"»";
        select.ItemSelected+=index=>Preview((int)index);
        Preview(0);
        OverviewLabel(page,BiographyText("Editor’s interpretation","Трактовка редактора")+"   /   "+
            CharacterName(offers[0].Entry.Editor),16,Ink);
        var focus=StudyOptions(page,"testimony-angle",BiographyText("Reading","Трактовка"),topics.Select(ReadingLabel).ToArray());
        RoomLink(page,BiographyText("File privately","Записать только для группы")+"   /   "+Money(StandInterview.Cost),
            ()=>RunCultureAction(()=>
            {
                var offer=offers.Single(o=>o.Entry.Speaker==eligible[select.Selected].Entry.Speaker && o.Entry.Focus==topics[focus.Selected]);
                _simulator.FileStandInterview(offer,true);
                return BiographyText("Private account filed.","Свидетельство в архиве группы.");
            })).Name="testimony-file";
    }
}
