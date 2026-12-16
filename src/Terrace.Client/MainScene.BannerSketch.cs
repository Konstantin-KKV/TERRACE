using System;
using System.IO;
using System.Linq;
using Godot;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private void BuildSketchEntrance(Container header)
    {
        void Entrance(string key, string title, string tip, bool practice)
        {
            var button = new Button { Name = key, Text = title, TooltipText = tip, AccessibilityDescription = tip,
                MouseDefaultCursorShape = CursorShape.PointingHand, CustomMinimumSize = new Vector2(0,44) };
            header.AddChild(button);
            button.AddThemeFontSizeOverride("font_size",18);
            button.Pressed += () => OpenSketch(button, practice);
        }
        Entrance("design-sketch", BiographyText("Simple","Простой вид"),
            BiographyText("Edit a copy of the current draft. Return the changes when ready.",
                "Правьте копию текущего эскиза. Изменения можно вернуть на верстак."), false);
        Entrance("design-practice", BiographyText("First banner","Первый баннер"),
            BiographyText("Try a practice sheet. No payment or campaign time.",
                "Учебный холст. Время и деньги кампании не тратятся."), true);
    }

    private static string LessonPath => ProjectSettings.GlobalizePath("user://first-banner-v1.json");

    private static BannerSketch ReadLesson(out bool problem)
    {
        problem = false;
        try
        {
            var file = new FileInfo(LessonPath);
            if (!file.Exists) return new BannerSketch();
            if (file.Length <= 262144 && BannerSketch.Resume(File.ReadAllBytes(file.FullName)) is { } saved) return saved;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        problem = true;
        return new BannerSketch();
    }

    private static bool WriteLesson(BannerSketch art)
    {
        try
        {
            var path = LessonPath;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path + ".next", art.Encode());
            File.Move(path + ".next", path, true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    private void OpenSketch(Button source, bool practice)
    {
        if (HasNode("banner-sketch") || DesignSector() is not { } current) return;
        var error = false;
        var art = practice ? ReadLesson(out error) : BannerSketch.Edit(current, _draftLayers, _selectedLayer, _lockedCuts);
        var original = _draftLayers.ToArray();
        var originalName = _designName.Text;
        var club = _world.Clubs[GetSelectedOrganization().ClubId];
        var ink = TerraceDesign.PaletteFor(club).Kind switch
        {
            TerraceDesign.ClubPaletteKind.Red => DesignColour.Red,
            TerraceDesign.ClubPaletteKind.Green => DesignColour.Green,
            TerraceDesign.ClubPaletteKind.Blue => DesignColour.Blue,
            _ => DesignColour.Black
        };
        bool CanApply() => original.SequenceEqual(_draftLayers) && _designName.Text == originalName &&
            (!practice || _editedDesign == null && original.Length == 0 && originalName.Length == 0);
        string T(string en, string ru) => BiographyText(en, ru);
        var viewport = GetViewport();
        var window = new Window { Name = "banner-sketch", Transient = true, Exclusive = true, Borderless = true,
            Theme = _campaignFrame, Title = source.Text, Visible = false };
        AddChild(window);
        var panel = new PanelContainer();
        window.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        TerracePresentation.UseStyle(panel, "panel", TerraceDesign.FlatStyle(TerraceDesign.Base, TerraceDesign.Rule, 18, 12));
        var sheet = ColumnBody(panel);
        var head = Columns(sheet, 10);
        var title = BoldLabel(head, source.Text.ToUpper(UiCulture), 27, TerraceDesign.Text);
        title.AddThemeFontOverride("font", _displayFont);
        title.AutowrapMode = TextServer.AutowrapMode.Off;
        var tag = OverviewLabel(head, practice ? T("PRACTICE","ТРЕНИРОВКА") : T("DRAFT","ЧЕРНОВИК"),18,TerraceDesign.Focus);
        tag.AddThemeFontOverride("font", _figureFont);
        tag.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        tag.VerticalAlignment = title.VerticalAlignment = VerticalAlignment.Center;
        Button Key(Container owner, string key, string text, Action action)
        {
            var button = AddButton(owner,text,action);
            button.Name = "sketch-" + key;
            button.CustomMinimumSize = new Vector2(0,44);
            button.AddThemeFontSizeOverride("font_size",18);
            return button;
        }
        void Close()
        {
            window.Hide();
            window.QueueFree();
            source.GrabFocus();
        }
        Action<bool> redraw = null;
        void Refresh(bool save) => redraw(save);
        var help = Key(head,"details",T("Details","Подсказка"), () => { });
        help.ToggleMode = true;
        var restart = Key(head,"restart",T("Start over","Сначала"), () =>
        {
            art = new BannerSketch();
            Refresh(true);
        });
        var skip = Key(head,"skip",T("Skip lesson","Пропустить"),() =>
        {
            art = new BannerSketch();
            if (WriteLesson(art)) Close();
            else Refresh(false);
        });
        restart.Visible = skip.Visible = practice;
        var exit = Key(head,"close",practice ? T("Pause","Пауза") : T("Discard edits","Без изменений"),Close);
        Rule(sheet,TerraceDesign.Focus,2);
        var prompt = BoldLabel(sheet, "", 23, TerraceDesign.Text);
        prompt.Name = "sketch-instruction";
        var details = OverviewLabel(sheet,"",17,TerraceDesign.Muted);
        details.Name = "sketch-help";
        details.Visible = false;
        help.Toggled += opened => details.Visible = opened;
        var toolbar = Columns(sheet,8);
        var desk = Columns(sheet,12);
        desk.SizeFlagsVertical = SizeFlags.ExpandFill;
        var surface = ColumnBody(desk);
        var canvas = new StandDesignCanvas { Name = "sketch-canvas", Palette = CultureCellColour, PrintFont = _displayFont,
            Metres = T("m","м"), SizeFlagsVertical = SizeFlags.ExpandFill, EmptyGuide = T("DRAG TO DRAW","ОЧЕРТИТЕ ФИГУРУ"),
            AccessibilityName = T("Sketch","Эскиз"), AccessibilityDescription = WorkshopUi("canvas-keys", OS.GetName() == "macOS" ? "Cmd" : "Ctrl") };
        canvas.SetGrid(true);
        surface.AddChild(canvas);
        var stand = new StandSectionProof { Name = "sketch-stand", Palette = CultureCellColour, PrintFont = _displayFont,
            SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill, Visible = false };
        surface.AddChild(stand);
        stand.Stage(-1,1);
        stand.Rehearse(80,0);
        if (TerraceKitArt.Active) stand.Preview(StandSectionProof.Venues[0]);
        var receipt = OverviewLabel(surface,"",18,TerraceDesign.Text);
        receipt.Name = "sketch-receipt";
        var rail = new VBoxContainer { CustomMinimumSize = new Vector2(309,0) };
        desk.AddChild(rail);
        var cover = new TextureRect { Name = "sketch-sample", Texture = PhaseSixArt.Environment("workshop-threshold"),
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            CustomMinimumSize = new Vector2(0,122), MouseFilter = MouseFilterEnum.Ignore };
        if (cover.Texture != null) rail.AddChild(cover); else cover.Free();
        var stackTitle = BoldLabel(rail,T("LAYERS","СЛОИ"),22,TerraceDesign.Text);
        stackTitle.AddThemeFontOverride("font",_displayFont);
        var stack = NewList(100);
        stack.Name = "sketch-layers";
        stack.FixedIconSize = new Vector2I(72,32);
        stack.SizeFlagsVertical = SizeFlags.ExpandFill;
        stack.AddThemeColorOverride("font_color",TerraceDesign.Text);
        TerracePresentation.UseStyle(stack, "panel", TerraceDesign.FlatStyle(TerraceDesign.Panel, TerraceDesign.Rule,5,4));
        stack.AddThemeColorOverride("font_selected_color",TerraceDesign.Base);
        stack.AddThemeConstantOverride("v_separation",7);
        foreach (var state in new[] { "selected", "selected_focus" })
            TerracePresentation.UseStyle(stack,state,TerraceDesign.FlatStyle(TerraceDesign.Focus,TerraceDesign.Focus,2,2));
        rail.AddChild(stack);
        var info = OverviewLabel(rail,"",17,TerraceDesign.Muted);
        var actions = Columns(rail,4);
        var proofTools = Columns(sheet,8);
        var note = OverviewLabel(sheet,"",17,TerraceDesign.Warning);
        note.Name = "sketch-notice";
        var footer = Columns(sheet,8);
        var terms = OverviewLabel(footer,"",18,TerraceDesign.Muted);
        terms.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        terms.VerticalAlignment = VerticalAlignment.Center;
        bool onStand = practice && art.Step is BannerStep.Quote or BannerStep.Review or BannerStep.Finished;
        bool quoted = practice && art.Step is BannerStep.Review or BannerStep.Finished;
        var lower = Key(toolbar,"lower",T("Lower · 12 × 4","Низ · 12 × 4"), () => Change(art.Choose(StandDesignCatalog.LowerBlock)));
        var centre = Key(toolbar,"centre",T("Centre · 16 × 6","Центр · 16 × 6"), () => Change(art.Choose(StandDesignCatalog.CentreSection)));
        void Shape(DesignShape kind) => Change(art.Shape(0,0,3,4,kind));
        var shape = Key(toolbar,"pennant",T("Pennant","Вымпел"), () => Shape(DesignShape.Triangle));
        var disk = Key(toolbar,"disc",T("Circle","Круг"), () => Shape(DesignShape.Ellipse));
        var colour = Key(toolbar,"ink",T("Club colour","В цвет клуба"), () => Change(art.Ink(ink)));
        colour.Icon = StencilSwatch(new(DesignElementKind.Shape,0,0,1,3,ink,DesignMaterial.Cloth){Shape=DesignShape.Rectangle});
        var letters = new LineEdit { Name = "sketch-text", PlaceholderText = T("Your text","Ваша надпись"),
            AccessibilityName = T("Your text","Ваша надпись"), CustomMinimumSize = new Vector2(196,44) };
        toolbar.AddChild(letters);
        void Letter()
        {
            if (art.AddText(letters.Text)) { letters.Text = ""; Change(true); }
            else Notice(T("Enter a short line that fits the sheet.","Введите короткую строку по размеру холста."));
        }
        var lettering = Key(toolbar,"letters",T("Add text","Добавить текст"),Letter);
        letters.TextSubmitted += _ => Letter();
        var up = Key(actions,"up",T("Up","Выше"), () => Change(art.Reorder(1)));
        var down = Key(actions,"down",T("Down","Ниже"), () => Change(art.Reorder(-1)));
        var undo = Key(actions,"undo",T("Undo","Отмена"), () => Change(art.History(true)));
        var redo = Key(actions,"redo",T("Redo","Повтор"), () => Change(art.History(false)));
        var front = Key(proofTools,"canvas-view",T("Canvas","Холст"), () => { onStand = false; Refresh(false); });
        var preview = Key(proofTools,"preview",T("On the stand","На секторе"), () => Review(BannerStep.Stand));
        var quote = Key(proofTools,"quote",T("Show estimate","Показать смету"), () => Review(BannerStep.Quote));
        var finish = Key(proofTools,"finish",T("Finish lesson","Завершить урок"), () => Review(BannerStep.Review));
        var copy = Key(footer,"apply",practice ? T("Use as a new draft","Открыть как новый эскиз") : T("Apply to draft","Применить к эскизу"), () =>
        {
            if (!CanApply() || practice && art.Step != BannerStep.Finished) return;
            RecordLayerEdit("replace");
            if (practice) SetDraftField(_designSector,art.Sector.Id);
            _draftLayers.Clear();
            _draftLayers.AddRange(art.Layers.Select(x => practice ? x with {LayerId = Guid.NewGuid()} : x));
            _selectedLayer = art.Selection;
            if (HasSelectedLayer) ReadLayer(_selectedLayer);
            ShowDesign();
            Close();
        });
        void Notice(string text) { note.Text = text; note.Visible = !string.IsNullOrEmpty(text); }
        StandDesignEstimate Estimate() => _simulator.EstimateStandDesign(GetSelectedOrganization().Id,art.Sector.Id,art.Layers);
        void Review(BannerStep page)
        {
            if (!art.Inspect(page,Estimate())) return;
            if (page == BannerStep.Stand) onStand = true;
            if (page == BannerStep.Quote) quoted = true;
            Refresh(true);
        }
        void Change(bool accepted)
        {
            if (!accepted) { Notice(T("Keep the full layer and all its letters inside the sheet.",
                "Слой и все буквы должны помещаться на холсте.")); return; }
            quoted = onStand = false;
            Refresh(true);
        }
        void Adjust(Rect2I box) => Change(art.Adjust(box.Position.Y, box.Position.X, box.Size.Y, box.Size.X));
        Rect2I? drag = null;
        canvas.BoxProposed += (_, box) => drag = box;
        canvas.GestureFinished += ok => { var pending = drag; drag = null; if (ok && pending is { } box) Adjust(box); };
        canvas.BoxDrawn += box => Change(art.Shape(box.Position.Y,box.Position.X,box.Size.Y,box.Size.X,DesignShape.Triangle));
        canvas.Nudged += (delta, resize) =>
        {
            if (art.Selected is not { } cut || practice && art.Step != BannerStep.Adjust) return;
            var box = new Rect2I(cut.Column,cut.Row,cut.Width,cut.Height);
            if (resize) box.Size += delta; else box.Position += delta;
            Adjust(box);
        };
        void Select(int index) { if (art.Select(index)) Refresh(true); }
        canvas.LayerChosen += Select;
        stack.ItemSelected += index => Select((int)index);
        canvas.CommandRequested += command =>
        {
            switch (command)
            {
                case StandDesignCanvas.Command.Lower when !down.Disabled: Change(art.Reorder(-1)); break;
                case StandDesignCanvas.Command.Raise when !up.Disabled: Change(art.Reorder(1)); break;
                case StandDesignCanvas.Command.Undo when art.CanUndo: Change(art.History(true)); break;
                case StandDesignCanvas.Command.Redo when art.CanRedo: Change(art.History(false)); break;
                case StandDesignCanvas.Command.SelectAbove: Select(art.Selection+1); break;
                case StandDesignCanvas.Command.SelectBelow: Select(art.Selection-1); break;
            }
        };
        redraw = save =>
        {
            if (practice && save) error = !WriteLesson(art);
            var step = art.Step;
            var estimate = Estimate();
            if (step == BannerStep.Format) onStand = quoted = false;
            lower.Visible = centre.Visible = step == BannerStep.Format;
            shape.Visible = disk.Visible = !practice || step == BannerStep.Shape;
            shape.Disabled = disk.Disabled = !art.CanAdd;
            colour.Visible = !practice || step == BannerStep.Ink;
            colour.Disabled = !art.CanChange;
            letters.Visible = lettering.Visible = !practice || step == BannerStep.Text;
            letters.MaxLength = art.Sector.Columns - (practice ? 5 : 0);
            lettering.Disabled = !art.CanAdd;
            toolbar.Visible = lower.Visible || shape.Visible || colour.Visible || letters.Visible;
            exit.Text = practice ? step == BannerStep.Finished ? T("Close","Закрыть") : T("Pause","Пауза") : T("Discard edits","Без изменений");
            skip.Visible = practice && step != BannerStep.Finished;
            canvas.Visible = !onStand;
            stand.Visible = onStand;
            front.Visible = !practice;
            down.Disabled = !art.CanChange || art.Selection <= 0 || practice && step != BannerStep.Order;
            up.Disabled = !art.CanChange || art.Selection + 1 >= art.Layers.Count || practice && step != BannerStep.Order;
            undo.Disabled = !art.CanUndo;
            redo.Disabled = !art.CanRedo;
            preview.Disabled = !estimate.IsValid || practice && step != BannerStep.Stand;
            quote.Disabled = !estimate.IsValid || practice && step != BannerStep.Quote;
            finish.Visible = step == BannerStep.Review;
            copy.Visible = !practice || step == BannerStep.Finished;
            copy.Disabled = !CanApply() || !estimate.IsValid || !practice && original.SequenceEqual(art.Layers);
            stack.SelectMode = ItemList.SelectModeEnum.Single;
            stack.Clear();
            for (int i = 0; i < art.Layers.Count; i++)
            {
                var cut = art.Layers[i];
                var label = cut.LayerName ?? (cut.Kind == DesignElementKind.Text ? cut.Text : WorkshopKind(cut.Kind));
                stack.AddItem($"{i+1:00}  {label}", LayerSound(cut,art.Sector) ? LayerImpression(cut, art.Sector) : null);
                if (practice && step != BannerStep.Adjust) stack.SetItemSelectable(i,false);
            }
            if (art.Selected is { } selected)
            {
                stack.Select(art.Selection);
                info.Text = T($"Column {selected.Column+1}   /   Row {selected.Row+1}", $"Место {selected.Column+1}   /   Ряд {selected.Row+1}")
                    + $"     {selected.Width} × {selected.Height}";
            }
            else info.Text = T("Select a shape on the sheet.","Выберите фигуру на холсте.");
            PaintStandArtwork(art.Sector,art.Layers,art.Selection,canvas,stand,null,art.CanAdd && (!practice || step == BannerStep.Shape));
            receipt.Visible = quoted;
            receipt.Text = T($"Cloth and labour   {Money(estimate.Budget)}     /     {estimate.MinimumParticipants} holders     /     {estimate.PreparationDays} days",
                $"Материал и работа   {Money(estimate.Budget)}     /     Держателей   {estimate.MinimumParticipants}     /     Дней   {estimate.PreparationDays}");
            terms.Text = practice
                ? T($"Practice funds   {Money(BannerSketch.SampleBudget)}   ·   No charge or time spent.",
                    $"Учебный бюджет   {Money(BannerSketch.SampleBudget)}   ·   Деньги и дни кампании не тратятся.")
                : T("Edits stay in the draft. No order will be placed.","Изменения попадут в эскиз. Заказ не оформляется.");
            Notice(error ? T("Cannot read or save this lesson. Your campaign is safe.",
                    "Не удалось открыть или сохранить урок. Кампания в сохранности.")
                : copy.Visible && !CanApply() ? T("Your current draft is protected. Open a blank draft to copy this sample.",
                    "Текущий эскиз защищён. Откройте пустой эскиз для переноса образца.")
                : "");
            var number = (int)step + 1;
            if (step >= BannerStep.Redo) number--;
            number = Math.Min(10,number);
            window.SetMeta("step",step.ToString());
            window.SetMeta("layers",art.Layers.Count);
            window.SetMeta("estimate", (double)estimate.Budget);
            tag.Text = practice ? T($"PRACTICE   /   {number:00} — 10", $"УРОК   /   {number:00} — 10") : T("DRAFT","ЧЕРНОВИК");
            (Control cue, string hint) choice = step switch
            {
                BannerStep.Format => (lower,T("Choose a sector. Its rows and places set the drawing grid.","Выберите сектор. Ряды и места зададут сетку холста.")),
                BannerStep.Shape => (shape,T("Draw a pennant on the left or add a shape here.","Нарисуйте вымпел слева мышью или добавьте фигуру кнопкой.")),
                BannerStep.Ink => (colour,T("Give the selected shape your club colour.","Окрасьте выбранную фигуру в цвет клуба.")),
                BannerStep.Text => (letters,T($"Type up to {letters.MaxLength} letters and add the text as a new layer.",
                    $"Введите до {letters.MaxLength} букв и добавьте надпись отдельным слоем.")),
                BannerStep.Adjust when art.Selected?.Kind != DesignElementKind.Text => (stack,T("Select the text layer.","Выберите слой с надписью.")),
                BannerStep.Adjust when !art.Moved => (canvas,T("Move the text by dragging or using the arrow keys.","Переместите текст мышью или стрелками.")),
                BannerStep.Adjust => (canvas,T("Pull the corner of the text box or press Shift + → to widen it.","Потяните за угол надписи или нажмите Shift + →, чтобы растянуть её.")),
                BannerStep.Order => (down,T("Move the text below the shape in the layer list.","Опустите надпись ниже фигуры в списке слоёв.")),
                BannerStep.Undo => (undo,T("Undo the last change to check the original order.","Отмените последнее действие и проверьте порядок слоёв.")),
                BannerStep.Redo => (redo,T("Redo the change to restore the new order.","Повторите действие, чтобы вернуть новый порядок.")),
                BannerStep.Stand => (preview,T("Check the design on the stand before ordering.","Посмотрите, как эскиз будет выглядеть на секторе.")),
                BannerStep.Quote => (quote,T("Check the cost, crew and preparation time.","Узнайте цену, состав группы и срок подготовки.")),
                BannerStep.Review => (finish,T("Compare the quote with your practice budget and finish.","Сравните смету с учебным бюджетом и завершите урок.")),
                BannerStep.Finished => (copy.Disabled ? exit : copy,T("Ready. Keep the sample here or copy it to a blank draft.","Готово. Оставьте образец здесь или перенесите в пустой эскиз.")),
                _ => (canvas,T("Draw or move a layer. Shift + arrows resize it.","Нарисуйте или переместите слой. Shift и стрелки меняют размер."))
            };
            var (cue, hint) = choice;
            prompt.Text = hint;
            details.Text = step switch {
                BannerStep.Format or BannerStep.Shape or BannerStep.Ink => T("The grid shows positions in your sector. Drag across several cells to fill them with cloth.",
                    "Сетка показывает места на секторе. Проведите мышью по нескольким ячейкам, чтобы накрыть их тканью."),
                BannerStep.Text or BannerStep.Adjust => T("One letter per cell. Click a layer to select it. Arrows move it, Shift + arrows resize it.",
                    "Одна буква занимает одно место. Выберите слой мышью. Стрелки сдвигают его, Shift и стрелки меняют размер."),
                BannerStep.Order or BannerStep.Undo or BannerStep.Redo => T("Higher numbers cover earlier layers. Undo and redo only affect the sketch.",
                    "Слои с большим номером закрывают предыдущие. Отмена и повтор влияют только на эскиз."),
                _ => T("A preview assumes enough people. The estimate shows how many you need. Only confirming an order spends money.",
                    "Примерка предполагает достаточную явку. Смета укажет, сколько нужно людей. Деньги спишут только при подтверждении заказа.")
            };
            cue.TooltipText = details.Text;
            foreach (var b in new[] {lower,shape,colour,down,undo,redo,preview,quote,finish,copy})
                b.ThemeTypeVariation = cue == b ? "TerracePrimary" : "";
            if (practice && window.Visible) cue.GrabFocus();
        };
        window.CloseRequested += Close;
        window.WindowInput += e =>
        {
            if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Godot.Key.Escape })
            {
                window.SetInputAsHandled();
                Close();
            }
        };
        window.PopupCenteredRatio(1);
        if (window.IsEmbedded())
        {
            void Fit()
            {
                if (!window.Visible) return;
                var area = (Rect2I)viewport.GetVisibleRect();
                window.Position = area.Position;
                window.Size = area.Size;
            }
            viewport.SizeChanged += Fit;
            window.TreeExiting += () => viewport.SizeChanged -= Fit;
            Fit();
        }
        Refresh(false);
        if (!practice) canvas.GrabFocus();
    }
}
