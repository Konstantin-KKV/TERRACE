using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using Terrace.Application;
using Terrace.Core;

public partial class MainScene
{
    private Action _refreshInkPresets;
    private Action<IReadOnlyList<StandDesign>> _updateInkSources;

    private FoldableContainer BuildInkPresets(VBoxContainer detail)
    {
        var drawer = new FoldableContainer { Name = "design-ink-presets", Folded = true,
            Title = BiographyText("Colours from saved designs", "Цвета из сохранённых эскизов") };
        detail.AddChild(drawer);
        var body = new VBoxContainer();
        drawer.AddChild(body);
        var line = new HBoxContainer();
        body.AddChild(line);
        var picker = new OptionButton { Name = "design-ink-sources", ClipText = true, FitToLongestItem = false,
            AccessibilityName = drawer.Title, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        line.AddChild(picker);
        var note = OverviewLabel(body,string.Empty,18,TerraceDesign.Muted);
        note.Name = "design-ink-description";
        note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        IReadOnlyList<StandDesign> designs = Array.Empty<StandDesign>();
        WorkshopInk[] available = Array.Empty<WorkshopInk>();
        WorkshopInk Chosen() => picker.Selected < 0 || picker.Selected >= available.Length ? null : available[picker.Selected];
        DesignElement Proposed(out bool colourConflict)
        {
            colourConflict = false;
            if (!HasSelectedLayer || CutLocked(_selectedLayer) || Chosen() is not { } recipe ||
                recipe.Owner != GetSelectedOrganization().Id) return null;
            var before = _draftLayers[_selectedLayer];
            if (!recipe.TryTransfer(before, out var after))
            {
                colourConflict = true;
                return null;
            }
            return after == before ? null : after;
        }
        var apply = AddButton(line,BiographyText("Apply","Применить"),() =>
        {
            if (Proposed(out _) is not { } cut || Chosen() is not { } recipe) return;
            var source = _simulator.GetStandDesign(recipe.Design);
            if (source.OwnerId != recipe.Owner || source.Latest.Number != recipe.Revision) return;
            RecordLayerEdit("edit");
            _draftLayers[_selectedLayer] = cut;
            ReadLayer(_selectedLayer);
            ShowDesign();
        });
        apply.Name = "design-ink-apply";
        void Refresh()
        {
            if (drawer.Folded) return;
            var ink = Chosen();
            line.Visible = ink != null;
            if (ink == null)
            {
                note.Text = BiographyText("Name a layer and save the design to reuse its colours and coverage here.",
                    "Назовите слой и сохраните эскиз. Его цвета и заполнение появятся здесь.");
                return;
            }
            var proposed = Proposed(out bool colourConflict);
            var reason = !HasSelectedLayer ? WorkshopUi("select-layer-first") : CutLocked(_selectedLayer) ? LockedReason :
                colourConflict ? BiographyText("This motif needs two different colours. Choose another preset.",
                    "Для мотива нужны два разных цвета. Выберите другую палитру.") :
                proposed != null ? null : BiographyText("Already applied.","Уже применено.");
            SetAvailability(apply,reason);
            var pair = ink.Accent is { } accent ? WorkshopColour(ink.Colour) + " / " + WorkshopColour(accent) : WorkshopColour(ink.Colour);
            var single = HasSelectedLayer && !UsesSecondColour(_draftLayers[_selectedLayer].Kind) && ink.Accent != null;
            var detailText = single ? BiographyText("First colour only","Только первый цвет") : "";
            note.Text = $"{pair} · {CoverageLabel(100 - ink.Transparency)}"
                + (single ? " · " + detailText : "") + (reason == null ? "" : " · " + reason);
        }
        void Populate()
        {
            if (drawer.Folded) return;
            var before = Chosen();
            available = WorkshopInk.Available(GetSelectedOrganization().Id,designs).ToArray();
            picker.Clear();
            int select = 0;
            foreach (var ink in available)
            {
                var label = $"{ink.Name}   /   {ink.Title} · " + WorkshopUi("design-revision",ink.Revision);
                if (ink.Cut == before?.Cut && ink.Design == before.Design) select = picker.ItemCount;
                picker.AddIconItem(InkSample(ink),label);
                picker.SetItemTooltip(picker.ItemCount-1,label);
            }
            if (available.Length > 0) picker.Select(select);
            Refresh();
        }
        // The coverage line sits below the focused picker. Keep both visible
        // after the inner inspector follows focus, including at 720p.
        void ShowRecipe()
        {
            if (!drawer.IsInsideTree() || drawer.Folded) return;
            Callable.From(() =>
            {
                if (!IsInstanceValid(note) || !note.IsVisibleInTree() || drawer.Folded) return;
                detail.GetParent<ScrollContainer>().EnsureControlVisible(note);
            }).CallDeferred();
        }
        drawer.FoldingChanged += folded => { if (!folded) Populate(); };
        picker.FocusEntered += ShowRecipe;
        apply.FocusEntered += ShowRecipe;
        picker.ItemSelected += _ => { Refresh(); ShowRecipe(); };
        _refreshInkPresets = Refresh;
        _updateInkSources = saved => { designs = saved; Populate(); };
        return drawer;
    }

    private static Texture2D InkSample(WorkshopInk ink)
    {
        using var sample = Image.CreateEmpty(48,22,false,Image.Format.Rgba8);
        sample.Fill(CultureCellColour(StandDesignGeometry.Code(ink.Colour)));
        if (ink.Accent is { } accent)
            sample.FillRect(new Rect2I(24,0,24,22),CultureCellColour(StandDesignGeometry.Code(accent)));
        return ImageTexture.CreateFromImage(sample);
    }
}
