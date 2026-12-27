using Godot;
using System;
using System.Linq;
using Terrace.Core;
using Terrace.Application;
using Terrace.Simulation;

public partial class MainScene
{
    private VBoxContainer _boundAlbum;
    private string AlbumHeading(bool birthday)=>birthday
        ? BiographyText("Anniversary album","Альбом к годовщине")
        : BiographyText("Season album","Альбом сезона");

    private string AlbumCaption(AlbumPageKind kind)=>kind switch
    {
        AlbumPageKind.Charter=>BiographyText("Foundation","Основание"),
        AlbumPageKind.Celebration=>BiographyText("Birthday meeting","Годовщина"),
        AlbumPageKind.Display=>BiographyText("Display","Перформанс"),
        AlbumPageKind.Attendance=>BiographyText("Largest turnout","Самая высокая явка"),
        AlbumPageKind.Issue=>BiographyText("Printed issue","Выпуск фанзина"),
        AlbumPageKind.Witness=>BiographyText("Recollection","Воспоминание"),
        AlbumPageKind.Gate=>BiographyText("Gate reopening","Открытие ворот"),
        _=>BiographyText("Accession","Пополнение музея")
    };

    private void YearAlbums(VBoxContainer stage,int year,bool personal)
    {
        if(personal)
        {
            var book=_world.Career;
            if(book?.Press?.Film==null || !book.IsPersonalMode) return;
            var prints=book.Press.Film.Where(n=>n.Owner==book.CharacterId && n.Developed.Year==year)
                .OrderBy(n=>n.Developed).ThenBy(n=>n.Id.Value).ToArray();
            if(prints.Length==0) return;
            var fold=new FoldableContainer {Name="annual-film",Folded=true,
                Title=BiographyText("My photographs","Мои снимки")+"   /   "+prints.Length};
            stage.AddChild(fold);
            var desk=new VBoxContainer();
            fold.AddChild(desk);
            var picker=StudyOptions(desk,"annual-photo",BiographyText("Developed","Дата проявки"),
                prints.Select(n=>MatchDate(n.Developed)+" · "+n.Print.Ground).ToArray());
            var page=new VBoxContainer();
            desk.AddChild(page);
            void Show(int index)
            {
                ClearChildren(page);
                if(fold.Folded) return;
                var frame=prints[index];
                PrintExposure(page,frame.Print,"annual-personal",false);
                page.SetMeta("source",frame.Id.Value.ToString("N"));
            }
            picker.ItemSelected+=i=>Show((int)i);
            fold.FoldingChanged+=_=>Show(picker.Selected);
            return;
        }

        var owner=GetSelectedOrganization().Id;
        foreach(var birthday in new[]{false,true})
        {
            if(SeasonAlbum.Assemble(_world,owner,year,birthday) is not { } album) continue;
            var key=birthday?"jubilee":"season";
            var fold=new FoldableContainer {Name=key+"-album",Folded=true,Title=AlbumHeading(birthday)+"   /   "+album.Pages.Length};
            stage.AddChild(fold);
            var desk=new VBoxContainer();
            fold.AddChild(desk);
            fold.FoldingChanged+=closed=>
            {
                ClearChildren(desk);
                if(!closed) AlbumReader(desk,album,key,album.Binding(_world),true);
            };
        }
    }

    private void AlbumReader(VBoxContainer parent,SeasonAlbum album,string key,HistoricalEvent binding,bool yearbook)
    {
        var index=StudyOptions(parent,key+"-index",AlbumHeading(album.Birthday),
            album.Pages.Select(p=>MatchDate(p.Day)+"   /   "+AlbumCaption(p.Kind)).ToArray());
        var sheet=new VBoxContainer {Name=key+"-leaf"};
        parent.AddChild(sheet);
        var cover=binding?.RelatedEntityIds.ElementAt(1);
        if(cover is { } id) index.Select(Array.FindIndex(album.Pages,p=>p.Source.Value==id));
        void Read(int n)
        {
            ClearChildren(sheet);
            var page=album.Pages[n];
            sheet.SetMeta("source",page.Source.Value.ToString("N"));
            FillAlbumPage(sheet,page,key);
            SeasonLink(sheet,BiographyText("Source record","Исходная запись"),key+"-origin",()=>OpenArchiveRecord(page.Source));
        }
        index.ItemSelected+=n=>Read((int)n);
        Read(index.Selected);
        if(!yearbook) return;
        if(binding!=null)
            SeasonLink(parent,BiographyText("Filed","Сохранено")+"   /   "+LongDate(binding.Date),key+"-bound",()=>OpenArchiveRecord(binding.Id));
        else if(album.CanBind(_world.CurrentDate) && _simulator.IsPlayerControlled(album.Owner))
            SeasonLink(parent,BiographyText("Keep this cover in the group archive","Сохранить с этой обложкой в архиве группы"),key+"-bind",()=>
            {
                var choice=album.Pages[index.Selected].Source;
                RunCultureAction(()=>
                {
                    var receipt=_simulator.BindSeasonAlbum(album,choice);
                    Callable.From(()=>OpenArchiveRecord(receipt.Id)).CallDeferred();
                    return BiographyText("Album filed.","Альбом сохранён.");
                });
            });
    }

    private void FillAlbumPage(VBoxContainer sheet,AlbumPage page,string key)
    {
        void Match(FixtureId id,int count)
        {
            var game=_world.Fixtures.Single(f=>f.Id==id);
            if(game.Result is not { } score) return;
            OverviewLabel(sheet,FixtureLabel(game)+$"   {score.HomeGoals}–{score.AwayGoals}",20,Ink);
            OverviewLabel(sheet,GroundName(game)+"   /   "+BiographyText("Participants","Участники")+" · "+count,17,MutedInk);
        }
        switch(page.Kind)
        {
            case AlbumPageKind.Attendance:
                var visit=_world.MatchdayPlans.First(p=>p.Outcome?.HistoryId==page.Source);
                Match(visit.FixtureId,visit.Outcome.Attendance);
                break;
            case AlbumPageKind.Display:
                var work=_world.Choreographies.Single(c=>c.Outcome?.HistoryId==page.Source);
                Match(work.FixtureId,work.Outcome.OrganizerParticipants.Count);
                if(work.Design!=null)
                {
                    var (_,proof)=GateRefit.Source(_world,page.Source);
                    DesignImprint(sheet,proof.HistoryId,page.Day.Year,key+"-design",key+"-year");
                }
                else
                {
                    var print=new GridContainer { Name=key+"-pattern", SizeFlagsHorizontal=SizeFlags.ShrinkCenter };
                    sheet.AddChild(print);
                    var width=work.Pattern.Select(line=>line.Length).DefaultIfEmpty(1).Max();
                    DrawCultureGrid(print,work.Pattern,cellSize:Math.Clamp(250/Math.Max(1,width),2,18));
                    OverviewLabel(sheet,BiographyText("Recorded layout","Схема показа")+"   /   "+OrganizationName(work.OrganizationId),16,Ink);
                }
                break;
            case AlbumPageKind.Issue:
                var issue=_world.FanzineIssues.Single(i=>i.HistoryId==page.Source);
                EditorialLabel(sheet,issue.Title,24,Ink);
                OverviewLabel(sheet,(issue.EditorId is { } editor?CharacterName(editor):OrganizationName(issue.OrganizationId))+
                    "   /   "+BiographyText("Copies printed","Тираж")+" · "+issue.Copies,17,Ink);
                SeasonLink(sheet,BiographyText("Read issue","Читать выпуск"),key+"-issue",()=>OpenPrintedFanzine(issue.Id));
                break;
            case AlbumPageKind.Object:
                var piece=_world.Collectibles.Single(o=>o.HistoryId==page.Source);
                var source=_world.CommunityEvents.Single(s=>s.Id==piece.SourceEventId);
                MemberPrint(sheet,key+"-object",ArchivePhotograph(HistoricalPrint.ForAccession(source)),
                    BiographyText("Illustration","Иллюстрация")+"   /   "+MatchDate(source.EventDate),CollectibleTitle(piece,source),118,23);
                SeasonLink(sheet,BiographyText("Museum record","Музейная карточка"),key+"-case",()=>OpenCaseObject(piece.OwnerId,piece.Id.Value));
                break;
            case AlbumPageKind.Celebration:
                var meeting=_simulator.Anniversaries(GetSelectedOrganization().Id).Single(e=>e.Session.Outcome?.HistoryId==page.Source);
                var item=meeting.Session;
                OverviewLabel(sheet,FiledPlace(item.Venue)+"   /   "+CharacterName(meeting.Organizer)+"\n"+
                    CommunityImpact(item.Kind,item.Outcome.Impact),18,Ink);
                AnniversaryEditionRecord(sheet,meeting);
                break;
            default:
                var row=_world.History.Single(e=>e.Id==page.Source);
                var text=_simulator.HistoryTextFor(page.Source,GetSelectedOrganization().Id);
                if(text!=null)
                    OverviewLabel(sheet,ArchiveText(new(row.Id,row.Date,row.Type,text)),18,Ink);
                break;
        }
    }

    private void ShowBoundAlbum(VisibleHistoryEntry item)
    {
        ClearChildren(_boundAlbum);
        _boundAlbum.Visible=false;
        if(item?.Type is not (SeasonAlbum.Bound or SeasonAlbum.CelebrationBound)) return;
        var binding=_world.History.Single(e=>e.Id==item.Id);
        if(SeasonAlbum.Assemble(_world,GetSelectedOrganization().Id,SeasonAlbum.FiledYear(binding),
            item.Type==SeasonAlbum.CelebrationBound) is not { } album) return;
        _boundAlbum.Visible=true;
        AlbumReader(_boundAlbum,album,"bound",binding,false);
    }
}
