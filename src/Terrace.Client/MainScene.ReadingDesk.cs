using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class MainScene
{
    // A paper temporarily borrows the actual controls. Drafts, keyboard selection and
    // observer permissions stay with the same nodes as on the department's long view.
    private sealed class ReadingDesk
    {
        public VBoxContainer Home;
        public VBoxContainer Open;
        public HFlowContainer Index;
        public Button Back;
        public readonly Dictionary<string, (Button Button, Action<VBoxContainer> Layout)> Pages = new();
    }

    private ReadingDesk _reading;
    private string _readingKey;
    private int _readingScroll;
    private Control _readingOrigin;
    private readonly Stack<Action> _putBack = new();
    private Action _refreshFront;

    private static void MountIndex(Container room, Container index)
    {
        var rail = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var graphite = PaperStyle(new Color("151819"), new Color("474641"), 0, 0);
        graphite.SetBorderWidthAll(0);
        graphite.BorderWidthBottom = 2;
        rail.AddThemeStyleboxOverride("panel", graphite);
        room.AddChild(rail);
        rail.AddChild(index);
    }

    private void StyleIndexEntry(Button link, bool back = false)
    {
        link.MouseDefaultCursorShape = CursorShape.PointingHand;
        link.AddThemeFontOverride("font", _labelFont);
        link.AddThemeFontSizeOverride("font_size", 19);
        void Set(string state, string stock, string type, string edge)
        {
            var strip = PaperStyle(new Color(stock), new Color(edge), 14, 8);
            strip.SetBorderWidthAll(0);
            strip.BorderWidthBottom = 3;
            link.AddThemeStyleboxOverride(state, strip);
            link.AddThemeColorOverride("font_" + state + "_color", new Color(type));
        }
        Set("normal", back ? "191c1e" : "24282a", back ? "ffcf80" : "f2eada", "3e4242");
        Set("hover", "353b3e", "ffffff", "ffc465");
        Set("pressed", "8e2630", "ffffff", "dfb586");
        Set("hover_pressed", "a33236", "ffffff", "ffc465");
        link.AddThemeColorOverride("font_color", back ? new Color("ffcf80") : Sheet);
        link.AddThemeColorOverride("font_focus_color", Colors.White);
        var focus = FocusOutline();
        focus.BorderColor = TerraceDesign.Focus;
        link.AddThemeStyleboxOverride("focus", focus);
    }

    private Tween _sheetTurn;
    private Control _turning;
    private void TurnSheet(Control sheet)
    {
        _sheetTurn?.Kill();
        if (IsInstanceValid(_turning)) _turning.Modulate = Colors.White;
        if (PresentationSettingsDialog.ReducedMotion) return;
        _turning = sheet;
        sheet.Modulate = new Color("dccfc0");
        _sheetTurn = sheet.CreateTween();
        _sheetTurn.TweenProperty(sheet, "modulate", Colors.White, .14).SetEase(Tween.EaseType.Out);
    }

    private ReadingDesk NewDesk(VBoxContainer department, string name, string back)
    {
        var desk = new ReadingDesk();
        var children = department.GetChildren().OfType<Control>().ToArray();
        desk.Index = new HFlowContainer { Name = name + "-index", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        desk.Index.AddThemeConstantOverride("h_separation", 3);
        MountIndex(department, desk.Index);
        desk.Home = ColumnBody(department);
        desk.Home.Name = name + "-summary";
        desk.Home.AddThemeConstantOverride("separation", department.GetThemeConstant("separation"));
        foreach (var child in children) child.Reparent(desk.Home, false);
        desk.Open = ColumnBody(department);
        desk.Open.Name = name + "-page";
        desk.Open.AddThemeConstantOverride("separation", 10);
        desk.Open.Hide();
        desk.Back = RoomLink(desk.Index, "← " + back, () => CloseReading(true), arrow: false);
        desk.Back.Name = name + "-back";
        desk.Back.TooltipText = back + "   Esc";
        StyleIndexEntry(desk.Back, true);
        desk.Back.Hide();
        return desk;
    }

    private Button PaperLink(ReadingDesk desk, string key, string en, string ru, Action<VBoxContainer> layout)
    {
        var entry = RoomLink(desk.Index, BiographyText(en, ru), () => ReadPaper(desk, key), arrow: false);
        entry.Name = "read-" + key;
        entry.ToggleMode = true;
        StyleIndexEntry(entry);
        desk.Pages.Add(key, (entry, layout));
        return entry;
    }

    private void ReadPaper(ReadingDesk desk, string key)
    {
        if (!desk.Pages.TryGetValue(key, out var item) || !item.Button.IsVisibleInTree()) return;
        bool switching = _reading == desk;
        CloseReading();
        if (!switching)
        {
            _readingScroll = _campaignScroll.ScrollVertical;
            _readingOrigin = GetViewport().GuiGetFocusOwner();
        }
        _reading = desk;
        _readingKey = key;
        desk.Home.Hide();
        desk.Open.Show();
        desk.Back.Show();
        item.Button.SetPressedNoSignal(true);
        item.Button.GrabFocus();
        item.Layout(desk.Open);
        TurnSheet(desk.Open);
        _campaignScroll.ScrollVertical = 0;
    }

    private void CloseReading(bool restore = false)
    {
        if (_reading is not { } desk) return;
        var link = desk.Pages[_readingKey].Button;
        _reading = null;
        _readingKey = null;
        _refreshFront = null;
        while (_putBack.TryPop(out var undo)) undo();
        ClearChildren(desk.Open);
        desk.Open.Hide();
        desk.Home.Show();
        desk.Back.Hide();
        link.SetPressedNoSignal(false);
        if (!restore) return;
        var target = IsInstanceValid(_readingOrigin) && _readingOrigin.IsVisibleInTree() ? _readingOrigin : link;
        RestoreReadingFocus(target, _readingScroll);
    }

    private async void RestoreReadingFocus(Control target, int scroll)
    {
        target.GrabFocus();
        var tree = GetTree();
        for (int i = 0; i < 3; i++)
        {
            await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            if (!IsInstanceValid(target) || !target.IsVisibleInTree() || !target.HasFocus() || _reading != null) return;
            _campaignScroll.ScrollVertical = scroll;
            if (_campaignScroll.ScrollVertical == scroll) return;
        }
    }

    private void PlacePaper(Container to, Control content, float ratio = 1)
    {
        var parent = content.GetParent();
        var index = content.GetIndex();
        var width = content.SizeFlagsStretchRatio;
        var flags = content.SizeFlagsHorizontal;
        content.Reparent(to, false);
        content.SizeFlagsStretchRatio = ratio;
        content.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _putBack.Push(() =>
        {
            content.Reparent(parent, false);
            parent.MoveChild(content, index);
            content.SizeFlagsStretchRatio = width;
            content.SizeFlagsHorizontal = flags;
        });
    }

    private void UnfoldPaper(Container to, FoldableContainer cover)
    {
        bool closed = cover.Folded;
        PlacePaper(to, cover);
        cover.Folded = false;
        _putBack.Push(() => cover.Folded = closed);
    }

    private void ExtendList(ItemList list, int height)
    {
        var size = list.CustomMinimumSize;
        list.CustomMinimumSize = new Vector2(size.X, height);
        _putBack.Push(() => list.CustomMinimumSize = size);
    }

    private VBoxContainer Frontispiece(Container page, string key, string heading, string subject, int height = 172)
    {
        var cover = WorldPhotograph(page, "paper-front", key, 1, height, heading, subject);
        var date = cover.GetChild<Label>(0);
        _refreshFront = () => date.Text = MatchDate(_world.CurrentDate) + "   /   " + heading.ToUpper(UiCulture);
        _refreshFront();
        return cover;
    }
}
