using Godot;
using System;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private void RegionalReading(VBoxContainer cover)
    {
        if(_world.Circuits.Count==0) return;
        var owner=GetSelectedOrganization();
        var source=_simulator.ReadStand(owner.Id);
        if(source==null) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        var fold=new FoldableContainer {Name="council-stand-book",Folded=true,
            Title=T("Local history and story evenings","Местная история и вечера трибуны")};
        cover.AddChild(fold);
        var sheet=new VBoxContainer();
        fold.AddChild(sheet);
        var pack=source.Register;
        var union=_russian?source.Association.Ru:source.Association.Name;
        var calendar=pack.Schedule is {} league ? "  ·  "+league.TopName+" / "+league.FeederName : "";
        BoldLabel(sheet,T("Game calendar","Календарь игры")+"   /   "+MatchDate(pack.Epoch),17,Burgundy).Name="stand-calendar";
        OverviewLabel(sheet,union+calendar,17,Ink).Name="stand-union";
        if(source.Example is {} sample)
        {
            var example=_world.Organizations[sample];
            var town=AtlasCityLabel(_world.Clubs[example.ClubId].City);
            var title=sample==owner.Id ? T("Historical context","Историческая справка") :
                T("Another stand","Другая трибуна");
            BoldLabel(sheet,title+"   /   "+town,17,Burgundy).Name="stand-scope";
            if(source.Reference is {} note)
            {
                OverviewLabel(sheet,T(note.En,note.Ru),17,Ink).Name="stand-context";
                var line=OverviewLabel(sheet,SourceCaption(note),16,MutedInk);
                line.Name="stand-source";
                CitePrintSource(line,note);
            }
            else if(source.Editorial is {} editorial)
            {
                foreach(var record in editorial.History)
                {
                    var quote=OverviewLabel(sheet,T(record.En,record.Ru),17,Ink);
                    quote.MouseFilter=MouseFilterEnum.Pass;
                    quote.TooltipText=record.Url;
                    quote.AccessibilityDescription=record.Url;
                    var scope=record.Confidence=="context" ? T("Background","Контекст") : T("Documented","Подтверждено");
                    OverviewLabel(sheet,$"{scope} · {record.Outlet} · {MatchDate(record.Published)}  /  "+
                        T("Checked ","Проверено ")+MatchDate(record.Checked),16,MutedInk);
                }
            }
            var tongues=string.Join(" · ",source.Languages.Select(l=>l switch
            {
                "ru"=>"Русский","be"=>"Беларуская","de"=>"Deutsch",_=>l
            }));
            OverviewLabel(sheet,T("Fictional group · ","Вымышленная группа · ")+example.Name,17,Ink).Name="stand-example";
            if(source.Table is {} printed)
                OverviewLabel(sheet,T(printed.Question,printed.QuestionRu),17,Ink).Name="stand-question";
            OverviewLabel(sheet,T("Language options · ","Варианты языка · ")+tongues,16,MutedInk).Name="stand-languages";
        }
        else OverviewLabel(sheet,T("Original fictional circuit","Вымышленная лига TERRACE"),17,Ink).Name="stand-fiction";

        if(!_simulator.IsPlayerControlled(owner.Id)) return;
        var entries=new VBoxContainer {Name="stand-evenings"};
        sheet.AddChild(entries);
        void Refresh()
        {
            foreach(var child in entries.GetChildren())
            {
                entries.RemoveChild(child);
                child.QueueFree();
            }
            if(fold.Folded || _world.SelectedOrganizationId!=owner.Id || !_simulator.IsPlayerControlled(owner.Id) ||
                _simulator.ReadStand(owner.Id) is not {} actual) return;
            BoldLabel(entries,T("Our evenings","Наши вечера")+"   /   "+actual.Meetings,17,Burgundy).Name="stand-meetings";
            if(actual.Origin is {} first)
                OverviewLabel(entries,T("Tradition established · ","Начало традиции · ")+MatchDate(first.EventDate),
                    17,Ink).Name="stand-origin";
            if(actual.Last is {} last)
                OverviewLabel(entries,T("Last meeting · ","Последняя встреча · ")+MatchDate(last.EventDate)+
                    (last.Outcome?.Lineage is {} link ? "  /  "+StoryContinuity(link) : ""),17,Ink).Name="stand-last";
            if(_world.CommunityEvents.FirstOrDefault(e=>e.OrganizationId==owner.Id &&
                e.Kind==CommunityEventKind.Culture && e.Outcome==null) is {} scheduled)
            {
                OverviewLabel(entries,T("Already booked · ","Вечер уже оплачен · ")+MatchDate(scheduled.EventDate),
                    17,Ink).Name="stand-pending";
                return;
            }
            var offered=false;
            foreach(var scale in new[]{CommunityEventScale.Local,CommunityEventScale.Open})
            {
                if(_simulator.NextStoryEvening(owner.Id,scale) is not {} plan) continue;
                offered=true;
                var quote=plan.Preview;
                var caption=scale==CommunityEventScale.Open ? T("Open evening","Открытый вечер") : T("Local evening","Для своих");
                var button=RoomLink(entries,$"{caption}  ·  {MatchDate(quote.Date)}  /  {Money(quote.Cost)}",()=>
                {
                    if(!OpenEveningDraft(plan)) Refresh();
                });
                button.Name="stand-plan-"+scale;
                button.ThemeTypeVariation=TerraceDesign.PaperLink;
                var forecast=CommunityImpact(quote.Template.Kind,quote.EstimatedImpact);
                OverviewLabel(entries,T("Readers · ","Чтецы · ")+quote.ExpectedParticipants+
                    T("  /  required ","  /  нужно ")+quote.Required+"  ·  "+forecast,16,Ink).Name="stand-estimate-"+scale;
                if(quote.Lineage is {} chain)
                    OverviewLabel(entries,StoryContinuity(chain),16,MutedInk).Name="stand-lineage-"+scale;
            }
            OverviewLabel(entries,offered ? T("Review the booking before paying.","Оплата после проверки в афише.") :
                T("No date with enough readers and funding.","Пока не хватает свободных дат, чтецов или средств."),16,MutedInk);
        }
        fold.FoldingChanged+=_=>Refresh();
    }

    private bool OpenEveningDraft(EveningDraft draft)
    {
        if(GetSelectedOrganization().Id!=draft.Owner || _simulator.NextStoryEvening(draft.Owner,draft.Scale) is not {} current ||
            current.Preview.Date!=draft.Preview.Date || current.Preview.Cost!=draft.Preview.Cost ||
            current.Preview.ExpectedParticipants!=draft.Preview.ExpectedParticipants ||
            current.Preview.EstimatedImpact!=draft.Preview.EstimatedImpact || current.Preview.Lineage!=draft.Preview.Lineage ||
            current.Funding.FundId!=draft.Funding.FundId) return false;
        ShowWorkspace(Workspace.Culture);
        ReadPaper(_workshopBook,"programme");
        SetDraftField(_communityKind,CommunityEventKind.Culture.ToString());
        SetDraftField(_communityScale,draft.Scale.ToString());
        _communityDays.Value=current.Preview.Date.DayNumber-_world.CurrentDate.DayNumber;
        ShowCommunityPreview();
        SetDraftField(_communityFunding,current.Funding.FundId?.Value.ToString() ?? string.Empty);
        ShowCommunityPreview();
        FocusIntakeTarget(_scheduleCommunity);
        return true;
    }
}
