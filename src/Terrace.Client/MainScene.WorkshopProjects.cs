using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private sealed record ProjectPage(Guid Id, string Title, int Number, EventId Edition, DateOnly Saved,
        StandDesign Drawing, WorkshopEntry Draft);
    private sealed record PrintTable(GoodsProof Image, int Quantity, WorkshopEntry Active, bool Dirty,
        Action<WorkshopEntry> Load);

    // The left side retains the original print and credit, even when only
    // one rotated copy reached the second rail. This page reads the report.
    private void BuildArtHistory(VBoxContainer sheet, StandDesign design, int revision,
        IReadOnlyList<ArtAppearance> dates, bool mayLeave, Action close)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var head=BoldLabel(sheet,T("WHERE IT WAS SHOWN","ИСТОРИЯ ПОКАЗОВ"),27,Burgundy);
        head.AddThemeFontOverride("font",_displayFont);
        var picker=StudyOptions(sheet,"art-date",T("Select a showing","Выбрать показ"));
        picker.ClipText=true;
        foreach(var day in dates)
        {
            string place=day.Hall is {} game ? SectionTitle(game.Section.Game) :
                SectorShortName(StandDesignCatalog.FindSector(day.Sector));
            picker.AddItem(MatchDate(day.Day)+"    /    "+place+ (day.Extra==null ? "" : T(" · second rail"," · второй сектор")));
        }
        var gameName=BoldLabel(sheet,"",21,Ink);
        gameName.Name="art-occasion";
        var ground=OverviewLabel(sheet,"",19,Burgundy);
        ground.Name="art-address";
        var proof=new StandSectionProof {Name="art-deployed",Palette=CultureCellColour,PrintFont=_displayFont,
            SizeFlagsHorizontal=SizeFlags.ExpandFill,SizeFlagsVertical=SizeFlags.ExpandFill,MouseFilter=MouseFilterEnum.Ignore};
        sheet.AddChild(proof);
        var flat=new CenterContainer {SizeFlagsVertical=SizeFlags.ExpandFill};
        var paper=new GridContainer {Name="art-hall-copy"};
        sheet.AddChild(flat);
        flat.AddChild(paper);
        var state=BoldLabel(sheet,"",19,Ink);
        state.Name="art-condition";
        var holders=OverviewLabel(sheet,"",19,Ink);
        holders.Name="art-crew";
        var issue=OverviewLabel(sheet,"",17,Ink);
        issue.Name="art-copies";
        Rule(sheet,RuleInk,1);
        var report=RoomLink(sheet,"",()=>{close();OpenArchiveRecord(dates[picker.Selected].Report);});
        report.Name="art-report";
        report.Visible=mayLeave;
        void Show(int index)
        {
            var day=dates[index];
            var cut=day.Edition;
            var layers=day.DisplayLayers();
            var target=StandSurface.Find(day.Sector);
            int rows=target?.Rows??cut.Rows, columns=target?.Columns??cut.Columns;
            proof.Visible=day.Match!=null;
            flat.Visible=!proof.Visible;
            proof.SetMeta("edition",cut.HistoryId.Value.ToString("N"));
            proof.SetMeta("report",day.Report.Value.ToString("N"));
            if(day.Match is {} fixture)
            {
                var area=StandDesignCatalog.FindSector(day.Sector);
                var club=_world.Organizations[design.OwnerId].ClubId;
                var style=TerraceDesign.ResolveClubTheme(_world.Clubs[club]);
                proof.ClubInk=style.Palette.Accent;
                proof.ClubTrim=style.TextOnAccent;
                proof.ClubMark=ClubBadge(club);
                proof.IsResult=true;
                proof.EndName=SectorShortName(area);
                RailEnvironment(proof,fixture,area,day.Extra==null,true,
                    _simulator.StandSequence(design.OwnerId,fixture.Id));
                var hands=day.Holders.Count+day.Guests.Count;
                // Unissued copies are already absent from the placed layers.
                // Do not crop a deployed spare a second time.
                float extent=day.Extra==null ? Math.Clamp(hands/(float)day.Required,0,1) : 1f;
                PaintPair(proof,design.Id,revision,rows,columns,layers,hands,extent);
                var place=_world.VenueOf(fixture);
                var score=fixture.Result.Value;
                gameName.Text=_world.Clubs[fixture.HomeClubId].Name+"   "+score.HomeGoals+"–"+score.AwayGoals+"   "+
                    _world.Clubs[fixture.AwayClubId].Name;
                ground.Text=place.Ground+"   /   "+place.City+(proof.Diagram ? T(" · diagram"," · схема") : "");
            }
            else
            {
                var cells=StandDesignGeometry.Compose(rows,columns,layers);
                DrawCultureGrid(paper,StandDesignGeometry.Pattern(rows,columns,layers),
                    (r,c)=>cells[r,c]<0 ? null : StandLetter.At(layers[cells[r,c]],r,c),26);
                var hall=day.Hall;
                var club=_world.Clubs[_world.Organizations[design.OwnerId].ClubId];
                gameName.Text=(SportingSociety.For(_world,club.Id)?.SharedName??club.Name)+
                    $"   {hall.Home}–{hall.Away}   "+hall.Section.Opponent;
                ground.Text=hall.Section.Hall+"   /   "+SectionTitle(hall.Section.Game);
            }
            var who=day.Holders.Concat(day.Guests).ToArray();
            var result=ResultLabel(day.Result);
            var category=day.Hall!=null ? T("Paper copy","Бумажная копия") : char.ToUpper(result[0],UiCulture)+result[1..];
            state.Text=category+"   /   "+T($"Holders {who.Length}",$"Держателей {who.Length}");
            holders.Text=Names(who);
            holders.TooltipText=holders.Text;
            issue.Text="";
            if(day.Extra is {} print)
            {
                string Ids(IEnumerable<Guid> stock)=>string.Join(", ",stock.Select(PaperNumber));
                issue.Text=T("Raised · ","Подняли · ")+Ids(print.ItemIds.Take(print.Issued));
                if(print.Issued<print.ItemIds.Count)
                    issue.Text+="\n"+T("Kept · ","Остались · ")+Ids(print.ItemIds.Skip(print.Issued));
            }
            issue.Visible=issue.Text.Length>0;
            report.Text=T("Original report · ","Первичный отчёт · ")+PaperNumber(day.Report.Value)+"  →";
            report.Visible=mayLeave && _simulator.HistoryTextFor(day.Report,design.OwnerId)!=null;
        }
        picker.ItemSelected+=index=>Show((int)index);
        Show(0);
        picker.CallDeferred(Control.MethodName.GrabFocus);
    }

    private void BuildProjectEntry(Container parent)
    {
        Button opener = null;
        opener = AddButton(parent,BiographyText("Projects","Проекты"),() =>
        {
            var window = new Window { Name = "project-register", Title = opener.Text, Theme = _campaignFrame,
                Transient = true, Exclusive = true, Borderless = true, Visible = false };
            AddChild(window);
            void Close()
            {
                window.Hide();
                window.Name = "closing-projects-" + window.GetInstanceId();
                window.QueueFree();
                RefreshAll();
                opener.GrabFocus();
            }
            window.CloseRequested += Close;
            window.WindowInput += e =>
            {
                if (e is not InputEventKey { Pressed: true, Echo: false, Keycode: Godot.Key.Escape }) return;
                window.SetInputAsHandled();
                Close();
            };
            ProjectRegister(window,Close);
            window.PopupCentered(new Vector2I(1500,838));
        });
        opener.Name = "design-projects";
        opener.CustomMinimumSize = new Vector2(0,44);
        opener.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    }

    // The goods desk reuses the register. Only the group stand desk can commission section copies.
    private void ProjectRegister(Window host, Action close, PrintTable print = null)
    {
        string T(string en,string ru) => BiographyText(en,ru);
        var group = GetSelectedOrganization();
        var owner = group.Id;
        bool goods = print != null;
        var active = goods ? print.Active?.Project : _editedDesign?.Value;
        bool dirty = goods ? print.Dirty : !WorkbenchClean();
        var frame = new PanelContainer { Name="project-frame" };
        host.AddChild(frame);
        frame.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        TerracePresentation.UseStyle(frame,"panel",TerraceDesign.FlatStyle(TerraceDesign.Panel,TerraceDesign.Rule,28,20));
        var page = ColumnBody(frame);
        page.AddThemeConstantOverride("separation",18);
        Button Key(Container where,string id,string label)
        {
            var b = AddButton(where,label,() => {});
            b.Name = "project-"+id;
            b.CustomMinimumSize = new Vector2(140,46);
            b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            b.AddThemeFontSizeOverride("font_size",19);
            return b;
        }
        var top = Columns(page);
        var heading = BoldLabel(top,goods ? T("PRINT PROOFS","МАКЕТЫ АТРИБУТИКИ") :
            T("STAND PROJECTS","ЭСКИЗЫ ТРИБУНЫ"),31,TerraceDesign.Text);
        heading.AddThemeFontOverride("font",_displayFont);
        heading.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var others = T("Other sections","Другие секции");
        var section = !goods && _simulator.IsPlayerControlled(owner) && SportingSociety.For(_world,group.ClubId)!=null
            ? Key(top,"sections",others) : null;
        if (section!=null) section.SizeFlagsHorizontal=SizeFlags.ShrinkEnd;
        var back = Key(top,"back",T("Back to workbench","К рабочему столу"));
        back.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        back.Pressed += close;
        var spread = Columns(page,22);
        spread.SizeFlagsVertical = SizeFlags.ExpandFill;
        var left = ColumnBody(spread,1.15f);
        left.AddThemeConstantOverride("separation",15);
        var find = new LineEdit
        {
            Name="project-search", ClearButtonEnabled=true, MaxLength=96,
            PlaceholderText=goods ? T("Club, maker, print, stock…","Клуб, автор, макет, остаток…") :
                T("Club, artist, material, shown…","Клуб, автор, материал, показан…"),
            TooltipText=goods ? T("Try r2, ordered, stock or sold","Например, r2, заказан, остаток или продан") :
                T("Try r1, cloth, shown or unused","Например, r1, ткань, показан или без показа")
        };
        find.AccessibilityName=find.PlaceholderText;
        left.AddChild(find);
        TerracePresentation.UseStyle(find,"normal",TerraceDesign.FlatStyle(TerraceDesign.Base,TerraceDesign.Rule,9,6));
        find.AddThemeColorOverride("font_color",TerraceDesign.Text);
        find.AddThemeColorOverride("font_placeholder_color",TerraceDesign.Muted);
        var filter = Columns(left,12);
        var select = StudyOptions(filter,"project-index",T("Saved revisions","Сохранённые версии"));
        select.ClipText = true;
        var archived = new CheckButton { Name="project-archived",Text=T("Archive","Архив"),
            CustomMinimumSize=new Vector2(0,46) };
        filter.AddChild(archived);
        var stage = new Control { Name="project-sample",SizeFlagsVertical = SizeFlags.ExpandFill,MouseFilter=MouseFilterEnum.Ignore };
        left.AddChild(stage);
        var centre = new CenterContainer();
        stage.AddChild(centre);
        centre.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var grid = new GridContainer();
        centre.AddChild(grid);
        var caption = OverviewLabel(left,"",21,TerraceDesign.Text);
        caption.Name = "project-credit";
        var line = Columns(left,12);
        var open = Key(line,"open",T("Open","Открыть"));
        var file = Key(line,"file",T("Archive","В архив"));
        var history=goods ? null : Key(line,"history",T("Showings","Показы"));
        var paper = Panel(spread,PaperStyle(Sheet,RuleInk,28,24),1);
        var book=goods ? null : Panel(spread,PaperStyle(Sheet,RuleInk,28,24),1);
        if(book!=null) book.GetParent<Control>().Hide();
        var rows = new List<ProjectPage>();
        ProjectPage Pick() => select.Selected >= 0 && select.Selected < rows.Count ? rows[select.Selected] : null;
        IReadOnlyList<ArtAppearance> dates=[];
        void ReadBook(bool reading)
        {
            if(history==null) return;
            paper.GetParent<Control>().Visible=!reading;
            book.GetParent<Control>().Visible=reading;
            history.Text=reading ? T("Back","Назад") : T("Showings","Показы");
            ClearChildren(book);
            if(reading && Pick() is {} selected)
                BuildArtHistory(book,selected.Drawing,selected.Number,dates,!dirty,close);
        }
        if(history!=null) history.Pressed+=()=>ReadBook(!book.GetParent<Control>().Visible);
        paper.AddThemeConstantOverride("separation",14);
        var title = BoldLabel(paper,T("WORKBENCH","РАБОЧИЙ СТОЛ"),26,Burgundy);
        title.AddThemeFontOverride("font",_displayFont);
        var boardName = goods ? print.Active?.Name ?? print.Image.Caption : _designName.Text;
        if (string.IsNullOrWhiteSpace(boardName)) boardName = T("Untitled","Без названия");
        int number = goods ? print.Active?.Number ?? 0 : _editedDesign is { } id ? _simulator.GetStandDesign(id).Latest.Number : 0;
        string LiveDetails()
        {
            if (goods) return GoodsTitle(print.Image.Kind)+$" × {print.Quantity}   /   "+GoodsSize(GoodsRate.Pilot(print.Image));
            var target = StandDesignCatalog.FindSector(DraftField(_designSector));
            return target == null ? "" : SectorShortName(target)+T($"   ·   {_draftLayers.Count} layers",$"   ·   слоёв {_draftLayers.Count}");
        }
        var current = OverviewLabel(paper,boardName+(number > 0 ? $"   /   r{number}" : "")+
            (dirty ? T("   ·   unsaved","   ·   есть правки") : "")+"\n"+LiveDetails(),22,Ink);
        current.Name = "project-current";
        var revision = Key(paper,"revise",T("Save next revision","Сохранить новую версию"));
        revision.Visible = goods && print.Active != null;
        Rule(paper,RuleInk,1);
        var name = new LineEdit { Name="project-title",MaxLength=WorkshopEntry.TitleLimit,CustomMinimumSize=new Vector2(0,49),
            PlaceholderText=T("Name of the new project","Название нового проекта") };
        paper.AddChild(name);
        var save = Key(paper,"save-as",T("Save workbench as…","Сохранить как…"));
        StylePrimaryAdvance(save);
        var duplicate = Key(paper,"duplicate",T("Duplicate selected revision","Дублировать выбранную версию"));
        var explanation = OverviewLabel(paper,T("Save as uses your current edits. Duplicate copies the saved edition on the left.",
            "«Сохранить как» берёт правки со стола. «Дублировать» копирует сохранённую версию слева."),19,Ink);
        explanation.SizeFlagsVertical = SizeFlags.ExpandFill;
        var usage = OverviewLabel(paper,"",19,Ink);
        usage.Name = "project-uses";
        var note = OverviewLabel(paper,"",20,Burgundy);
        note.Name = "project-note";
        Rule(paper,RuleInk,1);
        OverviewLabel(paper,T("Free. Filing protects the project. Published art, orders and stock remain available.",
            "Бесплатно. Архив защищает проект от правок. Выпущенные эскизы, заказы и склад остаются доступны."),19,Ink);

        if (section!=null)
        {
            var desk=ColumnBody(page);
            desk.SizeFlagsVertical=SizeFlags.ExpandFill;
            desk.Hide();
            section.Pressed+=()=>
            {
                bool opening=!desk.Visible;
                spread.Visible=!opening;
                desk.Visible=opening;
                section.Text=opening ? T("Back to projects","К проектам") : others;
                ClearChildren(desk);
                if (opening) BuildSectionDesk(desk,owner,Pick());
            };
        }
        bool Fresh(string value) => WorkshopEntry.ValidName(value) && (goods
            ? !_world.WorkshopProjects.Any(e => e.Owner == owner && e.Goods && string.Equals(e.Name,value,StringComparison.OrdinalIgnoreCase))
            : !_simulator.StandDesignsOf(owner).Any(d => string.Equals(d.Name,value,StringComparison.OrdinalIgnoreCase)));
        bool ValidTable() => goods ? _simulator.QuoteGoods(owner,print.Image,print.Quantity).Limit is
            GoodsLimit.None or GoodsLimit.Funds or GoodsLimit.Busy :
            _simulator.EstimateStandDesign(owner,DraftField(_designSector),_draftLayers).IsValid;
        bool Latest(ProjectPage selected) => goods ? _world.LatestTemplate(selected.Id)?.Ticket == selected.Edition :
            selected.Drawing.Latest.HistoryId == selected.Edition;
        void Enable()
        {
            var picked = Pick();
            if (section!=null)
            {
                section.Disabled=_world.SectionsPausedOn==null && picked?.Drawing==null && !_world.SectionPrints.Any(p=>p.Owner==owner);
                section.TooltipText=section.Disabled ? T("Save a stand design first.","Сначала сохраните эскиз трибуны.") :
                    T("Choose a saved edition for a section event.","Выберите сохранённую версию для показа на игре секции.");
            }
            var trimmed = name.Text.Trim();
            bool valid = Fresh(trimmed);
            save.Disabled = !valid || !ValidTable();
            duplicate.Disabled = !valid || picked == null;
            revision.Disabled = !goods || print.Active == null || !dirty || !ValidTable() ||
                _world.FiledProject(print.Active.Project) || _world.LatestTemplate(print.Active.Project) != print.Active;
            open.Disabled = picked == null || !Latest(picked) || archived.ButtonPressed || dirty;
            file.Disabled = picked == null || !Latest(picked) || dirty && picked.Id == active;
            file.Text = archived.ButtonPressed ? T("Restore","Восстановить") : T("Archive","В архив");
            note.Text = !valid && trimmed.Length > 0 ? T("Use a new name. Archived names stay reserved.",
                "Нужно новое название. Имена в архиве заняты.") :
                dirty ? T("Save your edits before switching projects.","Перед сменой проекта сохраните правки.") :
                picked != null && !Latest(picked) ? T("Duplicate this edition to edit it.","Для правок создайте копию этой версии.") :
                !ValidTable() ? T("Complete the workbench to save a new project.","Завершите эскиз на столе, чтобы его сохранить.") : "";
        }
        stage.Draw += () =>
        {
            if ((Pick()?.Draft?.Proof ?? (Searching() ? null : print?.Image)) is { } proof) PaintGoods(stage,proof,GoodsRate.Pilot(proof));
            else
            {
                var rect = new Rect2(Vector2.Zero,stage.Size);
                stage.DrawRect(rect,new Color("24262a"));
                if (TerraceKitArt.Photo("material_graphite") is { } graphite)
                    stage.DrawTextureRect(graphite,rect,true,new Color(.8f,.77f,.68f));
            }
        };
        void Inspect()
        {
            var picked = Pick();
            foreach (var key in new[] { "shown", "runs", "received", "stock", "sold" })
                if (usage.HasMeta(key)) usage.RemoveMeta(key);
            if (caption.HasMeta("venue")) caption.RemoveMeta("venue");
            if(history!=null)
            {
                ReadBook(false);
                dates=picked?.Drawing==null ? [] : _simulator.ArtAppearances(picked.Drawing.Id,picked.Number);
                history.Visible=dates.Count>0;
            }
            grid.Visible = picked?.Drawing != null;
            stage.QueueRedraw();
            Enable();
            if (picked == null)
            {
                if (Searching())
                {
                    caption.Text=T("No matching editions.","Нет подходящих версий.");
                    usage.Text="";
                    return;
                }
                caption.Text = archived.ButtonPressed ? T("Nothing archived yet.","Архив пока пуст.") :
                    T("No saved projects here yet.","Здесь пока нет сохранённых проектов.");
                if (!goods && ValidTable() && StandDesignCatalog.FindSector(DraftField(_designSector)) is { } target)
                {
                    var estimate = _simulator.EstimateStandDesign(owner,target.Id,_draftLayers);
                    grid.Visible = true;
                    var top = StandDesignGeometry.Compose(target.Rows,target.Columns,_draftLayers);
                    DrawCultureGrid(grid, estimate.Pattern, (r,c) => top[r,c] < 0 ? null
                        : StandLetter.At(_draftLayers[top[r,c]],r,c),Math.Min(40,Math.Min(670/target.Columns,340/target.Rows)));
                }
                if (grid.Visible || goods) caption.Text += "  /  "+T("Workbench","Рабочий стол");
                usage.Text = "";
                return;
            }
            var stamp = (archived.ButtonPressed ? T("Archived","В архиве") : Latest(picked) ?
                T("Current edition","Текущая версия") : T("Earlier edition","Ранняя версия")) + $"   /   r{picked.Number}";
            if (picked.Drawing is { } drawing)
            {
                var r = drawing.Revisions[picked.Number-1];
                var art = ReadRevisionProof(drawing,r);
                DrawCultureGrid(grid,art.Terms.Pattern,(y,x) => art.Letters[y,x],Math.Min(40,Math.Min(670/r.Columns,340/r.Rows)));
                var use = _simulator.ReadRevisionUse(drawing.Id, r.Number);
                usage.Text = T($"Matches {use.Shown}", $"Матчей {use.Shown}");
                if(dates.Count>0) usage.Text+=T($" · showings {dates.Count}",$" · показов {dates.Count}");
                usage.SetMeta("shown", use.Shown);
                if (use.Inventory is { } totals)
                {
                    usage.Text += T($" · bookings {totals.Bookings} · runs {totals.Runs}\nReceived {totals.Received} · stock {totals.Stock} · sold {totals.Sold}",
                        $" · броней {totals.Bookings} · тиражей {totals.Runs}\nПолучено {totals.Received} · на складе {totals.Stock} · продано {totals.Sold}");
                    int given=totals.Received-totals.Sold-totals.Stock;
                    if (given>0) usage.Text+=T($" · gifted {given}",$" · подарено {given}");
                    usage.SetMeta("runs", totals.Runs);
                    usage.SetMeta("received", totals.Received);
                    usage.SetMeta("stock", totals.Stock);
                    usage.SetMeta("sold", totals.Sold);
                }
                var artist = drawing.DesignerId is { } author ? CharacterName(author) : OrganizationName(owner);
                caption.Text = stamp+"\n"+artist+"   /   "+SectorShortName(art.Sector)+T($"   ·   {r.Layers.Count} layers",$"   ·   слоёв {r.Layers.Count}");
                if (SourcePlates(r) is { Length: >0 } source) caption.Text += "\n"+source;
                if (_simulator.CommissionCredit(drawing.Id, r.Number) is { } credits)
                {
                    caption.Text += "\n"+T("Approved by ","Приёмка · ")+CharacterName(credits.Reviewer);
                    if (credits.Contributor is { } co)
                        caption.Text += T("   /   Stripe · ","   /   Полоса · ")+CharacterName(co);
                }
            }
            else
            {
                var p = picked.Draft.Proof;
                var runs = _world.GoodsRuns.Where(g => g.Template == picked.Edition).ToList();
                int stock = runs.Sum(g => g.Stock), sold = runs.Sum(g => g.SoldCount);
                usage.Text = T($"Selected proof   /   {runs.Count} orders · stock {stock} · sold {sold}",
                    $"Выбранный макет   /   заказов {runs.Count} · на складе {stock} · продано {sold}");
                caption.Text = stamp+"\n"+GoodsTitle(p.Kind)+$" × {picked.Draft.Quantity}   /   "+
                    _simulator.GetStandDesign(p.Design).Name+$" r{p.Revision}   /   "+CharacterName(p.Maker);
            }
            var branch = _world.WorkshopProjects.FirstOrDefault(e => e.Project == picked.Id && !e.Filing);
            if (branch?.Source is not { } basis) return;
            var parent = _world.WorkshopProjects.FirstOrDefault(e => e.Ticket == basis);
            var prior = _simulator.StandDesignsOf(owner).FirstOrDefault(d => d.Revisions.Any(v => v.HistoryId == basis));
            var origin = goods ? $"{parent.Name} r{parent.Number}" : $"{prior.Name} r{prior.Revisions.First(v => v.HistoryId == basis).Number}";
            caption.Text += "\n" + T("Based on ","Основа · ") + origin;
            if (prior?.DesignerId is { } by) caption.Text += "   /   " + CharacterName(by);
            if (branch.Adaptation is { } fit)
            {
                var game = _world.Fixtures.Single(f=>f.Id==fit.Fixture);
                caption.Text += "\n" + T("r1 for ", "r1 для арены ") + _world.Venues[fit.Venue].Name + " · " + MatchDate(game.Date);
                caption.SetMeta("venue",fit.Venue.Value.ToString());
            }
        }
        // A modal register is stable until a successful copy or filing.
        // Index text on the first query. Only Inspect draws an edition.
        var library = new List<ProjectPage>();
        var searchable = new Dictionary<EventId,string>();
        IReadOnlySet<EventId> shown=null;
        ILookup<EventId,GoodsRun> orders=null;
        bool Searching() => !string.IsNullOrWhiteSpace(find.Text);
        string Terms(ProjectPage item)
        {
            if (searchable.TryGetValue(item.Edition,out var known)) return known;
            var text=$"{_world.Clubs[group.ClubId].Name} {OrganizationName(owner)} {item.Title} r{item.Number} {item.Saved:yyyy-MM-dd} ";
            text+=Latest(item) ? "current текущая " : "earlier ранняя ";
            if (item.Drawing is {} drawing)
            {
                var art=drawing.Revisions[item.Number-1];
                text+=$"{art.SectorLabel} {SourcePlates(art)} ";
                if (drawing.DesignerId is {} artist) text+=CharacterName(artist)+" ";
                if (_simulator.CommissionCredit(drawing.Id,item.Number) is {} credit)
                {
                    text+=CharacterName(credit.Reviewer)+" ";
                    if (credit.Contributor is {} co) text+=CharacterName(co)+" ";
                }
                foreach (var cut in art.Layers.Where(l=>!l.Hidden))
                {
                    text+=$"{cut.Kind} {WorkshopKind(cut.Kind)} {cut.Material} {WorkshopDesignMaterial(cut.Material)} "
                        + $"{cut.Colour} {WorkshopColour(cut.Colour)} {cut.Shape} {cut.Text} {cut.StencilId} ";
                    if (cut.SecondaryColour is {} band) text+=$"{band} {WorkshopColour(band)} ";
                }
                if (!_simulator.IsPlayerControlled(owner)) return searchable[item.Edition]=text;
                shown??=_simulator.ShownEditions(owner);
                text+=shown.Contains(item.Edition) ? "shown показан" : "unused без показа";
            }
            else
            {
                var proof=item.Draft.Proof;
                text+=$"{proof.Kind} {GoodsTitle(proof.Kind)} {proof.Caption} {CharacterName(proof.Maker)} "
                    + $"{_simulator.GetStandDesign(proof.Design).Name} {proof.Field} {WorkshopColour(proof.Field)} "
                    + $"{proof.Band} {WorkshopColour(proof.Band)} ";
                orders??=_world.GoodsRuns.Where(g=>g.Template!=null).ToLookup(g=>g.Template.Value);
                var runs=orders[item.Edition];
                text+=runs.Any() ? "ordered заказан " : "draft черновик ";
                if (runs.Any(g=>g.Stock>0)) text+="stock остаток ";
                if (runs.Any(g=>g.SoldCount>0)) text+="sold продан ";
            }
            return searchable[item.Edition]=text;
        }
        void Filter(Guid? chosen=null)
        {
            var previous=Pick()?.Edition;
            var words=find.Text.Split(' ',StringSplitOptions.RemoveEmptyEntries);
            const CompareOptions fold=CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;
            rows.Clear();
            foreach (var item in library)
            {
                if (words.Length>0)
                {
                    var text=Terms(item);
                    if (words.Any(word=>CultureInfo.InvariantCulture.CompareInfo.IndexOf(text,word,fold)<0)) continue;
                }
                rows.Add(item);
            }
            select.Clear();
            foreach (var row in rows) select.AddItem($"{row.Title}   /   r{row.Number}   ·   {OverviewDate(row.Saved)}");
            if (rows.Count>0) select.Select(Math.Max(0,rows.FindIndex(p=>chosen.HasValue ? p.Id==chosen : p.Edition==previous)));
            select.Disabled=rows.Count==0;
            if (previous==null || previous!=Pick()?.Edition) Inspect();
        }
        void Index(Guid? chosen)
        {
            library.Clear();
            if (goods)
                library.AddRange(_world.WorkshopProjects.Where(e => e.Owner == owner && e.Proof != null)
                    .Reverse().Select(e => new ProjectPage(e.Project,e.Name,e.Number,e.Ticket,e.On,null,e)));
            else foreach (var drawing in _simulator.StandDesignsOf(owner).Reverse())
                library.AddRange(drawing.Revisions.Reverse().Select(r => new ProjectPage(drawing.Id.Value,drawing.Name,
                    r.Number,r.HistoryId,r.SavedOn,drawing,null)));
            library.RemoveAll(p => _world.FiledProject(p.Id) != archived.ButtonPressed);
            rows.Clear();
            if (chosen.HasValue) find.Text="";
            Filter(chosen);
        }
        void TryWrite(Action commit)
        {
            try { commit(); }
            catch (InvalidOperationException)
            {
                note.Text = T("Check the project title, source and current revision.","Проверьте название, источник и текущую версию.");
            }
        }
        void Save(bool revise)
        {
            if (goods)
            {
                var result = _simulator.SaveTemplate(owner,revise ? print.Active.Name : name.Text.Trim(),
                    print.Image,print.Quantity,print.Active?.Ticket,revise);
                print.Load(result);
            }
            else
            {
                var origin = DraftOwner();
                var result = _simulator.CopyDrawing(owner,name.Text.Trim(),_editedDesign,number,
                    DraftField(_designSector),_draftLayers.ToArray(),DraftAuthor());
                RetireCheckpoint(origin);
                ClearLayerHistory();
                _editedDesign = result.Id;
                _designName.Text = result.Name;
                _designName.Editable = false;
                ShowDesign();
            }
            close();
        }
        save.Pressed += () => TryWrite(() => Save(false));
        revision.Pressed += () => TryWrite(() => Save(true));
        duplicate.Pressed += () => TryWrite(() =>
        {
            var from = Pick();
            var copy = goods ? _simulator.DuplicateTemplate(owner,name.Text.Trim(),from.Edition).Project :
                _simulator.CopyDrawing(owner,name.Text.Trim(),from.Drawing.Id,from.Number).Id.Value;
            archived.SetPressedNoSignal(false);
            name.Text = "";
            Index(copy);
            note.Text = T("Copy saved. The workbench is unchanged.","Копия сохранена. На столе остался прежний проект.");
        });
        open.Pressed += () =>
        {
            if (goods) print.Load(Pick().Draft);
            else LoadDesign(Pick().Id.ToString());
            close();
        };
        file.Pressed += () => TryWrite(() =>
        {
            var chosen = Pick();
            bool filing = !archived.ButtonPressed;
            _simulator.FileProject(owner,chosen.Id,chosen.Edition,filing);
            if (!goods && filing && active == chosen.Id)
            {
                ResetCultureDraft();
                active = null;
                current.Text = T("Untitled","Без названия")+"\n"+LiveDetails();
            }
            archived.SetPressedNoSignal(filing);
            Index(chosen.Id);
        });
        select.ItemSelected += _ => Inspect();
        archived.Toggled += _ => Index(null);
        find.TextChanged += _ => Filter();
        find.TextSubmitted += _ => { if (!select.Disabled) select.GrabFocus(); };
        name.TextChanged += _ => Enable();
        Index(active);
        name.CallDeferred(Control.MethodName.GrabFocus);
    }
}
