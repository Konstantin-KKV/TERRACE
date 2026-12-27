using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private string EditionKind(AnniversaryMedium medium) => medium switch
    {
        AnniversaryMedium.Exhibition=>BiographyText("Exhibition","Выставка"),
        AnniversaryMedium.Fanzine=>BiographyText("Special issue","Спецвыпуск"),
        _=>BiographyText("Anniversary print","Памятный оттиск")
    };

    private string EditionCaption(AnniversaryEdition edition)
    {
        if(edition.Medium!=AnniversaryMedium.Exhibition) return edition.Caption;
        var piece=_world.Collectibles.First(p=>p.HistoryId==edition.Source);
        var source=_world.CommunityEvents.First(s=>s.Id==piece.SourceEventId);
        return CollectibleTitle(piece,source)+"   /   "+MatchDate(piece.AcquiredOn);
    }

    private void AnniversaryProof(VBoxContainer parent,AnniversaryEdition edition,int year)
    {
        DesignImprint(parent,edition.Source,year,"anniversary-proof","anniversary-imprint-year");
    }

    private void DesignImprint(VBoxContainer parent,EventId source,int year,string key,string yearKey)
    {
        var design=_world.StandDesigns.First(d=>d.Revisions.Any(r=>r.HistoryId==source));
        var revision=design.Revisions.First(r=>r.HistoryId==source);
        var art=ReadRevisionProof(design,revision);
        var group=_world.Organizations[design.OwnerId];
        var sheet=DocumentSurface(parent,"material_paper",Sheet,1f);
        var plate=Columns(sheet,14);
        var artBox=new CenterContainer();
        plate.AddChild(artBox);
        var caption=design.Name+"  ·  r"+revision.Number;
        var grid=new GridContainer { Name=key, AccessibilityName=caption };
        artBox.AddChild(grid);
        var pattern=art.Terms.Pattern;
        var filled=(from row in Enumerable.Range(0,pattern.Count)
            from col in Enumerable.Range(0,pattern[row].Length)
            where pattern[row][col]!=StandDesignGeometry.EmptyCell select (row,col)).ToArray();
        if(filled.Length==0) return;
        int x=filled.Min(c=>c.col),y=filled.Min(c=>c.row);
        int width=filled.Max(c=>c.col)-x+1,height=filled.Max(c=>c.row)-y+1;
        var cut=pattern.Skip(y).Take(height).Select(line=>line.Substring(x,width)).ToArray();
        grid.AddThemeConstantOverride("h_separation",0);
        grid.AddThemeConstantOverride("v_separation",0);
        DrawCultureGrid(grid,cut,(r,c)=>art.Letters[r+y,c+x],Math.Clamp(Math.Min(224/width,128/height),2,44));
        for(int i=0;i<grid.GetChildCount();i++)
            if(cut[i/width][i%width]==StandDesignGeometry.EmptyCell) ((ColorRect)grid.GetChild(i)).Color=Colors.Transparent;
        var imprint=new VBoxContainer { SizeFlagsHorizontal=SizeFlags.ExpandFill };
        plate.AddChild(imprint);
        var masthead=Columns(imprint,10);
        ClubPrint(masthead,_world.Clubs[group.ClubId],38);
        var stamp=BoldLabel(masthead,year.ToString(),25,Ink);
        stamp.Name=yearKey;
        stamp.AutowrapMode=TextServer.AutowrapMode.Off;
        stamp.SizeFlagsHorizontal=SizeFlags.ExpandFill;
        stamp.VerticalAlignment=VerticalAlignment.Center;
        Rule(imprint,RuleInk,1);
        OverviewLabel(imprint,caption,18,Ink);
        OverviewLabel(imprint,design.DesignerId is { } artist ? CharacterName(artist) : group.Name,16,Ink);
        grid.SetMeta("edition",revision.HistoryId.Value.ToString("N"));
    }

    private void AnniversaryProgrammeChoice(VBoxContainer page,AnniversaryOffer offer)
    {
        var originals=_simulator.AnniversaryExhibits(offer).ToArray();
        var menu=StudyOptions(page,"anniversary-programme",BiographyText("Evening programme","Программа вечера"),
            [BiographyText("Stories only","Только рассказы"),BiographyText("Special issue · 20 copies","Спецвыпуск · 20 экземпляров"),
                ..originals.Select(p=>EditionKind(p.Exhibit.Medium)+"   /   "+EditionCaption(p.Exhibit))]);
        var title=new LineEdit { Name="anniversary-title", MaxLength=FanzineCatalog.MaximumTitleLength,
            PlaceholderText=BiographyText("Issue title","Название выпуска") };
        var body=new TextEdit { Name="anniversary-text", WrapMode=TextEdit.LineWrappingMode.Boundary,
            CustomMinimumSize=new Vector2(0,104),PlaceholderText=BiographyText("Your account of the group","Ваша история о группе") };
        page.AddChild(title);
        page.AddChild(body);
        var content=new VBoxContainer();
        page.AddChild(content);
        var note=OverviewLabel(page,"",16,Ink);
        AnniversaryProgramme reviewed=null;
        var pay=RoomLink(page,"",()=>RunCultureAction(()=>
        {
            var paid=reviewed==null ? _simulator.BookAnniversary(offer) : _simulator.BookAnniversaryProgramme(reviewed);
            return CommunityUi("scheduled",CommunityEventName(paid.Kind),MatchDate(paid.EventDate));
        }));
        pay.Name="anniversary-Culture";
        void Review()
        {
            var issue=menu.Selected==1;
            var total=offer.Cost;
            var caption="";
            reviewed=null;
            if(issue)
            {
                total+=FanzineCatalog.CostOf(20);
                reviewed=_simulator.AnniversaryIssue(offer,title.Text,body.Text);
                caption=reviewed!=null ? BiographyText("Printed now, even if the reading falls through.",
                    "Печатаем сразу. Тираж останется у группы, даже если вечер сорвётся.")
                    : BiographyText("Check the title, story (1–1200 characters), funds and week between issues.",
                        "Проверьте название, текст (1–1200 знаков), кассу и недельный перерыв между выпусками.");
            }
            else if(menu.Selected>=2)
            {
                reviewed=originals[menu.Selected-2];
                total=reviewed.Total;
                caption=reviewed.Exhibit.Medium==AnniversaryMedium.Poster
                    ? BiographyText("Paper included","Включая бумагу")+"   /   "+Money(reviewed.Surcharge)
                    : BiographyText("The original stays with the group.","Оригинал остаётся в музее группы.");
            }
            note.Visible=menu.Selected>0;
            note.Text=caption+"\n"+BiographyText("Curator must attend","Нужен куратор на встрече")+"   /   "+CharacterName(offer.Organizer);
            pay.Disabled=issue && reviewed==null;
            pay.Text=BiographyText("Pay from group cash","Из кассы группы")+"   /   "+Money(total)+"  →";
        }
        void SelectProgramme(long index)
        {
            title.Visible=body.Visible=index==1;
            ClearChildren(content);
            Review();
            if(reviewed?.Exhibit is { Medium:AnniversaryMedium.Poster } edition)
                AnniversaryProof(content,edition,offer.Origin.Next(offer.AsOf).Value.Year);
        }
        title.TextChanged+=_=>Review();
        body.TextChanged+=Review;
        menu.ItemSelected+=SelectProgramme;
        SelectProgramme(0);
    }

    private void AnniversaryEditionRecord(VBoxContainer page,AnniversaryEntry entry)
    {
        var item=entry.Session;
        if(_simulator.AnniversaryDisplay(item) is not { } edition) return;
        var state=item.Outcome==null ? BiographyText("On the bill","В программе")
            : edition.Presented(item.Outcome) ? BiographyText("Presented","Показ состоялся")
            : BiographyText("Presentation missed","Показ не состоялся");
        OverviewLabel(page,EditionKind(edition.Medium)+"   /   "+state+
            (edition.Medium==AnniversaryMedium.Poster?"":"\n"+EditionCaption(edition)),
            17,Ink).Name="anniversary-edition";
        if(edition.Medium==AnniversaryMedium.Poster) AnniversaryProof(page,edition,entry.Birthday.Year);
        else if(edition.Medium==AnniversaryMedium.Fanzine)
        {
            var issue=_world.FanzineIssues.First(i=>i.HistoryId==edition.Source);
            RoomLink(page,BiographyText("Read issue","Читать выпуск"),()=>OpenPrintedFanzine(issue.Id)).Name="anniversary-open";
        }
        else
        {
            var piece=_world.Collectibles.First(p=>p.HistoryId==edition.Source);
            RoomLink(page,BiographyText("Museum original","Оригинал в музее"),()=>OpenMuseumCollectible(piece.Id)).Name="anniversary-open";
        }
    }

    private string EditionArchiveNote(VisibleHistoryEntry entry)
    {
        if(_world.History.FirstOrDefault(e=>e.Id==entry.Id) is { } paper &&
            _world.CommunityEvents.FirstOrDefault(e=>e.Id.Value==paper.RelatedEntityIds.First()) is { } eventDay &&
            _simulator.AnniversaryDisplay(eventDay) is { } edition)
            return EditionKind(edition.Medium)+"   /   "+EditionCaption(edition)+"\n"+
                FiledPlace(eventDay.Venue)+"   /   "+MatchDate(eventDay.EventDate)+"\n"+
                BiographyText("Curator","Куратор")+"   /   "+CharacterName(edition.Curator)+"\n"+
                (entry.Type==AnniversaryEdition.Shown
                    ? BiographyText("Presented to the group.","Показ состоялся.")
                    : BiographyText("Too few volunteers or the curator was absent.","Не хватило помощников или не пришёл куратор."));
        return null;
    }
}
