using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

// Render the exact two inks used in the stand editor, at an integer scale.
internal static partial class SymbolBlock
{
    internal static Texture2D Print(SymbolRecord plate,int scale = 7)
    {
        SymbolRegistry.ReviewOf(plate);
        if(plate.Id is SymbolRegistry.SpanishFlag or SymbolRegistry.Senyera or SymbolRegistry.Ikurrina)
        {
            int w=SymbolRecord.Width*scale;
            int h=plate.Id==SymbolRegistry.Ikurrina?(int)Math.Round(w*.56):4*scale;
            using var cloth=Image.CreateEmpty(w,h,false,Image.Format.Rgba8);
            var redInk=new Color("c31d30");
            var goldInk=new Color("f5c126");
            var greenInk=new Color("008b50");
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
            {
                var a=(x+.5)/w;
                var b=(y+.5)/h;
                Color ink;
                if(plate.Id==SymbolRegistry.SpanishFlag) ink=b<.25 || b>=.75?redInk:goldInk;
                else if(plate.Id==SymbolRegistry.Senyera) ink=((int)(b*9)&1)==1?redInk:goldInk;
                else
                {
                    var x0=Math.Abs(a-.5)*w;
                    var y0=Math.Abs(b-.5)*h;
                    var diagonal=Math.Abs(h*x0-w*y0)/Math.Sqrt(w*w+h*h);
                    ink=Math.Min(x0,y0)<=.043*w ? Colors.White : diagonal<=.043*w ? greenInk : redInk;
                }
                cloth.SetPixel(x,y,ink);
            }
            return ImageTexture.CreateFromImage(cloth);
        }
        using var image = Image.CreateEmpty(SymbolRecord.Width*scale,SymbolRecord.Height*scale,false,Image.Format.Rgba8);
        // A 2:1 state identifier with a simplified woven band. The two-colour
        // workshop stencil is never used for this three-colour administrative print.
        if(plate.Id==SymbolRegistry.StateFlag)
        {
            var width=image.GetWidth();
            var height=image.GetHeight();
            var red=new Color("c8313e");
            var band=(int)Math.Round(width/9d);
            image.Fill(red);
            image.FillRect(new Rect2I(0,2*scale,width,scale),new Color("24875b"));
            image.FillRect(new Rect2I(0,0,band,height),Colors.White);
            for(int y=0;y<height;y++)
            for(int x=0;x<band;x++)
            {
                var across=Math.Abs((2.0*x+1)/band-1);
                var along=Math.Abs((y+.5)%scale/scale*2-1);
                if(Math.Abs(across+along-.75)<.18 || across+along<.21) image.SetPixel(x,y,red);
            }
            return ImageTexture.CreateFromImage(image);
        }
        for (int y=0;y<SymbolRecord.Height;y++)
        for (int x=0;x<SymbolRecord.Width;x++)
        {
            var ink = plate.InkAt(y,x,SymbolRecord.Width,SymbolRecord.Height) ? plate.Ink : plate.Paper;
            image.FillRect(new Rect2I(x*scale,y*scale,scale,scale),MainScene.CultureCellColour(StandDesignGeometry.Code(ink)));
        }
        return ImageTexture.CreateFromImage(image);
    }

    public static TextureRect Box(Container host,string name)
    {
        var box = new TextureRect { Name = name, Visible = false, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest, MouseFilter = Control.MouseFilterEnum.Pass };
        host.AddChild(box);
        box.AddToGroup(RegistryGroup);
        var info=DetailsButton(host,name+"-info");
        info.Visible=false;
        info.Pressed+=()=>
        {
            if (SymbolRegistry.Resolve(box.GetMeta("plate").AsString()) is { } plate)
                Open(info,plate,box.GetMeta("ru").AsBool(),DateOnly.FromDayNumber(box.GetMeta("asof").AsInt32()));
        };
        return box;
    }

    public static string Caption(SymbolRecord plate,bool ru) => plate.Name(ru) + "   /   " +
        $"{plate.Since:dd.MM.yyyy}" + (plate.Until is { } end ? $" – {end.AddDays(-1):dd.MM.yyyy}" : "+");

    public static void Set(TextureRect box,SymbolRecord plate,bool ru,DateOnly date=default)
    {
        box.SetMeta("ru",ru);
        box.SetMeta("asof",date.DayNumber);
        box.Visible = plate != null && !PresentationSettingsDialog.NeutralSymbols;
        box.Texture = box.Visible ? Print(plate,9) : null;
        box.SetMeta("plate",plate?.Id ?? "");
        box.AccessibilityName = plate == null ? "" : Caption(plate,ru);
        box.TooltipText = plate == null ? "" : Caption(plate,ru)+"\n"+plate.Context(ru)+"\n"+plate.Attribution;
        var info=box.GetParent().GetNode<Button>(box.Name+"-info");
        info.Visible=plate!=null;
        info.Text=!PresentationSettingsDialog.NeutralSymbols ? "i" : plate?.Kind switch
        {
            SymbolKind.Country=>ru ? "Страна" : "Country",
            SymbolKind.Association=>ru ? "Союз" : "Union",
            _=>ru ? "Знак" : "Mark"
        };
        info.AccessibilityName=(ru ? "Справка · " : "Details · ")+box.AccessibilityName;
        info.TooltipText=box.TooltipText;
    }
}

public partial class MainScene
{
    private string PlateLabel(SymbolRecord plate) => (plate.Kind switch
    {
        SymbolKind.Country when plate.Current(_world.CurrentDate) => BiographyText("Country","Страна"),
        SymbolKind.Regional => BiographyText("Region","Регион"),
        SymbolKind.Organization => BiographyText("Group","Группа"),
        SymbolKind.Club => BiographyText("Club","Клуб"),
        SymbolKind.Cultural => BiographyText("Culture","Культура"),
        _ => BiographyText("Historic","История")
    }) + " · " + plate.Name(_russian);

    private string SourcePlates(StandDesignRevision revision)
    {
        var marks = revision.Layers.Where(l => !l.Hidden).Select(l => SymbolRegistry.Resolve(l.StencilId))
            .Where(p => p != null).Distinct().Select(PlateLabel);
        var sheets = revision.Layers.Where(l => !l.Hidden).Select(l => l.StencilId)
            .Where(StandPrintTemplates.IsTemplate).Distinct().Select(id => StandPrintTemplates.Title(id, _russian));
        return string.Join("  /  ", marks.Concat(sheets));
    }

    private void BuildMotifRack(VBoxContainer board)
    {
        var row = Columns(board,4);
        row.Visible = false;
        var field = new OptionButton { Name = "design-motif", FitToLongestItem = false, ClipText = true,
            AccessibilityName = BiographyText("Local motifs","Местные мотивы"), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddChild(field);
        field.AddToGroup(SymbolBlock.RegistryGroup);
        field.AddThemeFontOverride("font",_displayFont);
        field.AddThemeFontSizeOverride("font_size",19);
        field.TextOverrunBehavior=TextServer.OverrunBehavior.TrimEllipsis;
        SymbolRecord[] plates = [];
        var info=SymbolBlock.DetailsButton(row,"design-motif-info");
        info.AccessibilityName=BiographyText("Motif history and availability","История и доступность мотива");
        info.Pressed+=()=>
        {
            if (field.Selected>=0 && field.Selected<plates.Length)
                SymbolBlock.Open(info,plates[field.Selected],_russian,_world.CurrentDate,_world,GetSelectedOrganization().Id);
        };
        var add = AddButton(row,"+",() =>
        {
            if (_draftLayers.Count >= StandDesignCatalog.MaximumLayers || field.Selected < 0 ||
                field.Selected >= plates.Length || DesignSector() is not { } sector) return;
            var mark = plates[field.Selected];
            if (!SymbolRegistry.CanPrint(_world,GetSelectedOrganization().Id,mark,_world.CurrentDate)) return;
            var cut = mark.Layer(Guid.NewGuid());
            RecordLayerEdit("add");
            _selectedLayer = _draftLayers.Count;
            _draftLayers.Add(cut with { Width = Math.Min(cut.Width,sector.Columns), Height = Math.Min(cut.Height,sector.Rows) });
            ReadLayer(_selectedLayer);
            ShowDesign();
            _designCanvas.GrabFocus();
        });
        add.Name = "design-motif-add";
        StyleWorkshopTool(add);
        add.CustomMinimumSize=new Vector2(36,38);
        add.AddThemeFontSizeOverride("font_size",22);
        add.TooltipText = add.AccessibilityName = BiographyText("Add a local motif to the design","Добавить местный мотив на эскиз");
        void Describe()
        {
            if (field.Selected >= 0)
            {
                var mark = plates[field.Selected];
                info.TooltipText = field.TooltipText = field.AccessibilityDescription = PlateLabel(mark)+"\n"+SymbolBlock.Caption(mark,_russian)+"\n"+
                    mark.Context(_russian)+"\n"+mark.Attribution;
            }
        }
        field.ItemSelected += _ => Describe();
        (WorldState,OrganizationId,DateOnly,bool)? last = null;
        _refreshStencils += () =>
        {
            if (!IsInstanceValid(row) || !board.IsVisibleInTree() || _designQuote == null) return;
            var owner = GetSelectedOrganization().Id;
            var key = (_world,owner,_world.CurrentDate,_russian);
            add.Disabled = _draftLayers.Count >= StandDesignCatalog.MaximumLayers;
            if (last == key) return;
            last = key;
            var selected = field.Selected >= 0 ? plates[field.Selected] : null;
            plates = SymbolRegistry.Plates.Where(p => SymbolRegistry.CanPrint(_world,owner,p,_world.CurrentDate)).ToArray();
            field.Clear();
            row.Visible = plates.Length > 0;
            foreach (var mark in plates)
            {
                if (PresentationSettingsDialog.NeutralSymbols) field.AddItem(mark.Name(_russian));
                else field.AddIconItem(SymbolBlock.Print(mark,4),mark.Name(_russian));
                field.SetItemMetadata(field.ItemCount-1,mark.Id);
                field.SetItemTooltip(field.ItemCount-1,PlateLabel(mark)+"\n"+mark.Context(_russian)+"\n"+mark.Attribution);
            }
            if (!row.Visible) return;
            field.Select(Math.Max(0,Array.IndexOf(plates,selected)));
            Describe();
        };
        board.VisibilityChanged += () => _refreshStencils?.Invoke();
    }

    private string[] SymbolValues() => _russian ?
        ["Точно не хочу","Не нравится","Без отметки","Нравится","Любимый"] :
        ["Strong dislike","Dislike","No preference","Like","Favourite"];
    private string SymbolBook(SymbolContext context) => context == SymbolContext.Notebook
        ? BiographyText("Notebook","Записная книжка") : BiographyText("Yearbook","Ежегодник");

    private void BuildSymbolNotebook(VBoxContainer leaf,PersonalCareer career,SymbolRecord[] plates)
    {
        var stock = DocumentSurface(leaf,"membership_card",Sheet,1,18,12);
        BoldLabel(stock,BiographyText("PERSONAL MARKS","ЛИЧНЫЕ ЗНАКИ"),22,Burgundy);
        OverviewLabel(stock,BiographyText(
            "Only you see these choices. The strongest favourite marks each book. For a tie, the last entry wins.",
            "Эти отметки видны только вам. На обложке каждой книги будет любимый знак. При равенстве — последний выбранный."),18,Ink);
        Rule(stock,Ink,2);
        var columns = new GridContainer { Columns = 2 };
        columns.AddThemeConstantOverride("h_separation",22);
        stock.AddChild(columns);
        var values = SymbolValues();
        for (int i=0;i<plates.Length;++i)
        {
            var plate = plates[i];
            var col = ColumnBody(columns);
            var strip = Columns(col,12);
            SymbolBlock.Set(SymbolBlock.Box(strip,"symbol-sample-"+i),plate,_russian,_world.CurrentDate);
            var heading = BoldLabel(strip,PlateLabel(plate),19,Ink);
            heading.Name = "symbol-heading-"+i;
            heading.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var contextNote=OverviewLabel(col,plate.Context(_russian),17,MutedInk);
            if(plate.Country==SymbolRegistry.Belarus || plate.Country==SymbolRegistry.Spain) contextNote.CustomMinimumSize=new Vector2(0,56);
            var pair = Columns(col,12);
            foreach (var context in Enum.GetValues<SymbolContext>())
            {
                var field = new OptionButton { Name = $"symbol-{context}-{i}", SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    AccessibilityName = plate.Name(_russian)+" · "+SymbolBook(context), FitToLongestItem = false, ClipText = true };
                pair.AddChild(field);
                foreach (var value in values) field.AddItem(SymbolBook(context)+" · "+value);
                field.Select(2+career.SymbolStrength(plate.Id,context));
                field.TooltipText = field.GetItemText(field.Selected);
                field.ItemSelected += n =>
                {
                    if (n-2 == career.SymbolStrength(plate.Id,context)) return;
                    RunCareerAction(() =>
                    {
                        _simulator.SetPersonalMark(plate.Id,context,(int)n-2);
                        return SymbolBook(context)+" · "+plate.Name(_russian)+" · "+values[n];
                    });
                };
            }
            Rule(col,RuleInk,1);
        }
    }

    private string PrivateSymbolReceipt(SymbolChoice note) =>
        SymbolBook(note.Context)+" · "+SymbolRegistry.Resolve(note.Plate).Name(_russian)+" · "+SymbolValues()[note.Strength+2];
}
