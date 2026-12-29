using Godot;
using System;
using System.IO;
using System.Linq;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private void BuildPngEntry(Container parent)
    {
        var open = new Button { Name = "design-png", Text = "+ PNG", MouseDefaultCursorShape = CursorShape.PointingHand,
            CustomMinimumSize = new Vector2(70,40) };
        parent.AddChild(open);
        open.TooltipText = open.AccessibilityName = BiographyText("Trace my PNG as card layers", "Разложить свой PNG на слои карточек");
        open.Pressed += () => OpenPngDesk(open);
    }

    private void OpenPngDesk(Button source)
    {
        if (DesignSector() is not { } sector) return;
        var owner = GetSelectedOrganization().Id;
        var original = _draftLayers.ToArray();
        var design = _editedDesign;
        var folder = ProjectSettings.GlobalizePath("user://workshop-import");
        var window = new Window { Name = "png-desk", Title = source.AccessibilityName, Transient = true, Exclusive = true,
            Theme = _campaignFrame, Borderless = true, Visible = false };
        AddChild(window);
        var board = new PanelContainer();
        window.AddChild(board);
        board.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        TerracePresentation.UseStyle(board,"panel",TerraceDesign.FlatStyle(TerraceDesign.Panel,TerraceDesign.Rule,20,16));
        string T(string en,string ru) => BiographyText(en,ru);
        var sheet = ColumnBody(board);
        sheet.AddThemeConstantOverride("separation",10);
        var head = Columns(sheet,12);
        var heading = BoldLabel(head,T("PNG  /  CARD MOSAIC","PNG  /  МОЗАИКА ИЗ КАРТОЧЕК"),29,TerraceDesign.Text);
        heading.AddThemeFontOverride("font",_displayFont);
        heading.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        heading.VerticalAlignment = VerticalAlignment.Center;
        void Close()
        {
            window.Hide();
            window.QueueFree();
            if (IsInstanceValid(source) && source.IsVisibleInTree()) source.GrabFocus();
        }
        Button Key(Container line,string name,string text,Action action)
        {
            var key = AddButton(line,text,action);
            key.Name = "png-" + name;
            key.CustomMinimumSize = new Vector2(0,44);
            key.AddThemeFontSizeOverride("font_size",19);
            return key;
        }
        Key(head,"cancel",T("Cancel","Отмена"),Close);
        OverviewLabel(sheet,T("Local use only. Rights unverified. Imported art stays outside the game's distribution library.",
            "Для своей игры. Права не проверены. Рисунок не попадает в общую библиотеку."),19,TerraceDesign.Focus);
        OverviewLabel(sheet,T("Place your PNG in the folder, then refresh. RGB or RGBA, 8 bit, no interlace. Up to 512 × 512 pixels and 2 MiB.",
            "Положите свой PNG в папку и обновите список. RGB или RGBA, 8 бит, без чересстрочной развёртки. До 512 × 512 пикселей и 2 МиБ."),18,TerraceDesign.Text);
        var files = Columns(sheet,8);
        var choice = new OptionButton { Name = "png-files", AccessibilityName = T("Local PNG","Локальный PNG"),
            FitToLongestItem = false, ClipText = true, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        files.AddChild(choice);
        var rights = new CheckBox { Name = "png-rights", Text = T("I created this image and have the right to use it.",
            "Это моя работа. У меня есть право использовать её в игре.") };
        sheet.AddChild(rights);
        var frame = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0,210) };
        sheet.AddChild(frame);
        TerracePresentation.UseStyle(frame,"panel",TerraceDesign.FlatStyle(TerraceDesign.Base,TerraceDesign.Rule,8,7));
        var empty = OverviewLabel(frame,"",21,TerraceDesign.Muted);
        empty.Name = "png-advice";
        empty.HorizontalAlignment = HorizontalAlignment.Center;
        empty.VerticalAlignment = VerticalAlignment.Center;
        var canvas = new StandDesignCanvas { Name = "png-proof", Palette = CultureCellColour, PrintFont = _displayFont,
            FocusMode = FocusModeEnum.None, MouseFilter = MouseFilterEnum.Ignore, Metres = T("m","м") };
        frame.AddChild(canvas);
        var notice = OverviewLabel(sheet,"",19,TerraceDesign.Text);
        notice.Name = "png-result";
        notice.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var actions = Columns(sheet,10);
        var note = OverviewLabel(actions,T("The full trace is one undo step.","Все слои можно отменить одним действием."),18,TerraceDesign.Muted);
        note.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        note.VerticalAlignment = VerticalAlignment.Center;
        DesignElement[] cuts = null;
        string[] names = Array.Empty<string>();
        bool StillCurrent() => design == _editedDesign && GetSelectedOrganization().Id == owner &&
            sector == DesignSector() && original.SequenceEqual(_draftLayers);
        bool Fits() => cuts is { Length: > 0 } && original.Length + cuts.Length <= StandDesignCatalog.MaximumLayers;
        void Insert()
        {
            if (!rights.ButtonPressed || !Fits() || !StillCurrent()) return;
            RecordLayerEdit("add");
            _draftLayers.AddRange(cuts);
            ReadLayer(original.Length);
            ShowDesign();
            Close();
            _designCanvas.GrabFocus();
        }
        Button preview = null, insert = null;
        preview = Key(actions,"preview",T("Preview","Проверить"),Preview);
        insert = Key(actions,"insert",T("Add layers","Добавить слои"),Insert);
        PrimaryStyle(insert);
        void Reset(string problem = null)
        {
            cuts = null;
            canvas.Hide();
            empty.Show();
            rights.SetPressedNoSignal(false);
            choice.Disabled = names.Length == 0;
            rights.Disabled = choice.Disabled || choice.Selected < 0;
            choice.TooltipText = choice.Selected < 0 ? "" : choice.GetItemText(choice.Selected);
            empty.Text = problem ?? (rights.Disabled ? T("The PNG folder is empty.","В папке пока нет PNG.")
                : T("Confirm ownership, then preview the seat grid.","Подтвердите авторство и проверьте раскладку по местам."));
            notice.Text = T($"Sector {sector.Columns} × {sector.Rows} · One layer per ink. Transparent areas leave seats open.",
                $"Сектор {sector.Columns} × {sector.Rows} · Каждый цвет займёт слой. Прозрачные участки оставят места свободными.");
            notice.TooltipText = "";
            SetAvailability(preview,empty.Text);
            SetAvailability(insert,T("Preview an image first.","Сначала проверьте рисунок."));
        }
        // Refresh can reorder the inbox while the player edits an image externally.
        // Match by filename for this dialog only. Reset always revokes consent and proof.
        string selectedFile = null;
        void Reload()
        {
            if (choice.Selected >= 0 && choice.Selected < names.Length)
                selectedFile = names[choice.Selected];
            choice.Clear();
            names = Array.Empty<string>();
            try
            {
                names = WorkshopPng.Choices(folder);
                foreach (var name in names) choice.AddItem(name);
                if (selectedFile != null) choice.Select(Array.IndexOf(names,selectedFile));
                Reset(names.Length == 0 || choice.Selected >= 0 ? null :
                    T("That PNG is no longer here. Choose another file or refresh the folder.",
                      "Выбранного PNG больше нет. Выберите другой файл или обновите список."));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Reset(PngProblem(PngIssue.File));
            }
        }
        void Preview()
        {
            if (!rights.ButtonPressed || choice.Selected < 0 || choice.Selected >= names.Length || !StillCurrent()) return;
            try { cuts = WorkshopPng.Read(folder,names[choice.Selected],sector,rights.ButtonPressed); }
            catch (PngRejection error) { Reset(PngProblem(error.Issue)); return; }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Reset(PngProblem(PngIssue.File));
                return;
            }
            var stamp = cuts[0].LocalMosaic;
            var top = StandDesignGeometry.Compose(sector.Rows,sector.Columns,cuts);
            var boxes = cuts.Select(layer => new StandDesignCanvas.LayerBox(
                new Rect2I(layer.Column,layer.Row,layer.Width,layer.Height),true,layer.Material,false)).ToArray();
            canvas.Present(sector.Rows,sector.Columns,StandDesignGeometry.Pattern(sector.Rows,sector.Columns,cuts),(_,_)=>null,
                top,boxes,-1,false);
            empty.Hide();
            canvas.Show();
            var free = StandDesignCatalog.MaximumLayers-original.Length;
            notice.Text = $"PNG {stamp.SourceWidth} × {stamp.SourceHeight}   /   SHA-256 {stamp.SourceSha256[..16]}…   /   "
                + T($"Layers {cuts.Length} · Free {free}",$"Слоёв {cuts.Length} · Свободно {free}");
            notice.TooltipText = "SHA-256 " + stamp.SourceSha256;
            string reason = null;
            if (Fits())
            {
                var estimate = _simulator.EstimateStandDesign(owner,sector.Id,original.Concat(cuts).ToArray());
                notice.Text += "\n" + T($"Draft estimate {Money(estimate.Budget)} · No charge on insertion.",
                    $"Смета эскиза {Money(estimate.Budget)} · При добавлении деньги не списываются.");
            }
            else
            {
                reason = T("Free up layers or use fewer colours.","Освободите слои или сократите число цветов.");
                notice.Text += "\n" + reason;
            }
            SetAvailability(insert,reason);
            preview.Disabled = true;
            if (reason == null) insert.GrabFocus();
            else choice.GrabFocus();
        }
        Key(files,"folder",T("Open folder","Открыть папку"),() =>
        {
            try
            {
                _ = WorkshopPng.Choices(folder);
                if (OS.ShellShowInFileManager(folder,true) != Error.Ok) Reset(PngProblem(PngIssue.File));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Reset(PngProblem(PngIssue.File));
            }
        });
        var refresh = Key(files,"refresh",T("Refresh","Обновить"),Reload);
        choice.ItemSelected += _ => Reset();
        rights.Toggled += value => { if (!value) Reset(); else SetAvailability(preview,null); };
        window.CloseRequested += Close;
        window.WindowInput += e =>
        {
            if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Godot.Key.Escape })
            {
                window.SetInputAsHandled();
                Close();
            }
        };
        Reload();
        window.PopupCentered(new Vector2I(1000,690));
        if (rights.Disabled) refresh.GrabFocus();
        else choice.GrabFocus();
    }

    private string PngProblem(PngIssue reason) => reason switch
    {
        PngIssue.Size => BiographyText("PNG too large. Export a file under 2 MiB with a valid pixel count.",
            "PNG слишком велик. Экспортируйте файл до 2 МиБ с верным числом пикселей."),
        PngIssue.Dimensions => BiographyText("Resize the image to at most 512 × 512 pixels.",
            "Уменьшите рисунок до 512 × 512 пикселей или меньше."),
        PngIssue.Format => BiographyText("Export a flat RGB or RGBA PNG, 8 bit, without metadata or interlace.",
            "Экспортируйте PNG в RGB или RGBA, 8 бит, без метаданных и чересстрочной развёртки."),
        PngIssue.Damaged => BiographyText("The PNG is damaged. Export it again.",
            "PNG повреждён. Экспортируйте его заново."),
        PngIssue.Empty => BiographyText("No visible seats. Increase opacity or enlarge the motif.",
            "Нет видимых мест. Сделайте узор крупнее или плотнее."),
        _ => BiographyText("Cannot open this file or folder. Check access and refresh the list.",
            "Не удаётся открыть файл или папку. Проверьте доступ и обновите список.")
    };
}
