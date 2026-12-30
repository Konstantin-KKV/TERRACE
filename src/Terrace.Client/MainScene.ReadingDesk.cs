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
        TerracePresentation.UseStyle(rail, "panel", TerraceDesign.Binding("nav_rail", 0, 0, TerraceDesign.Base, TerraceDesign.Rule));
        room.AddChild(rail);
        rail.AddChild(index);
    }

    private void StyleIndexEntry(Button link, bool back = false, int inset = 16)
    {
        link.ThemeTypeVariation = "";
        link.AddThemeFontOverride("font", _displayFont ?? _labelFont);
        link.AddThemeFontSizeOverride("font_size", 20);
        TerraceDesign.Command(link, "tab", inset, 6);
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" })
        {
            bool selected = state is "pressed" or "hover_pressed";
            bool hover = state is "hover" or "hover_pressed";
            TerracePresentation.UseStyle(link, state, TerraceDesign.ChapterTab(selected, hover, inset, 6));
            link.AddThemeColorOverride(state == "normal" ? "font_color" : "font_" + state + "_color",
                selected ? Ink : back || hover ? new Color("ffcf80") : TerraceDesign.Text);
        }
    }

    // A heading groups existing commands without turning a one-click trip into
    // a menu or changing the keys used by deep links and restored paper state.
    private void FitJournalIndex(ReadingDesk desk)
    {
        var index = desk.Index;
        index.AddThemeConstantOverride("h_separation", 9);
        var tabs = new List<Button> { desk.Back };
        var sectionTitles = new List<Label>();
        var stripWidths = new List<Button[]>();
        var groups = new (string Key, string En, string Ru, string[] Pages)[]
        {
            ("today", "Today", "Сегодня", ["day", "city-life", "sport"]),
            ("away", "Match travel", "Матчи и выезды", ["travel-book", "ticket-box", "shirt-counter"]),
            ("money", "Finances", "Финансы и быт", ["personal-money"]),
            ("people", "Group & contacts", "Связи и группа", ["membership", "duties", "reporting"]),
            ("archive", "Profile & archive", "Профиль и архив", ["personal-profile", "career-path", "personal-log", "annual"])
        };
        var backSlot = new VBoxContainer { Name = "journal-return" };
        index.AddChild(backSlot);
        void Caption(VBoxContainer parent, string title)
        {
            var label = BoldLabel(parent, title.ToUpper(UiCulture), 15, new Color("dfcc9f"));
            label.AutowrapMode = TextServer.AutowrapMode.Off;
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.MouseFilter = MouseFilterEnum.Ignore;
            sectionTitles.Add(label);
            parent.AddThemeConstantOverride("separation", 2);
        }
        // Keep the command line aligned even when Esc is unavailable on the cover.
        Caption(backSlot, "Esc");
        desk.Back.Reparent(backSlot, false);
        var keyTip = sectionTitles[0];
        void CoverFocus() => keyTip.Text = desk.Back.Visible ? "Esc" : " ";
        desk.Back.VisibilityChanged += CoverFocus;
        CoverFocus();
        stripWidths.Add([desk.Back]);
        foreach (var group in groups)
        {
            var title = BiographyText(group.En, group.Ru);
            var part = new VBoxContainer
            {
                Name = "journal-section-" + group.Key, SizeFlagsHorizontal = SizeFlags.ExpandFill,
                AccessibilityName = title
            };
            index.AddChild(part);
            Caption(part, title);
            var row = Columns(part, 2);
            var links = new List<Button>();
            foreach (var page in group.Pages)
            {
                if (!desk.Pages.TryGetValue(page, out var item)) continue;
                var tab = item.Button;
                tab.Reparent(row, false);
                tab.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                tab.AccessibilityName = tab.TooltipText = title + " · " + tab.Text;
                tab.Text = page switch
                {
                    "membership" => BiographyText("People", "Люди"),
                    "ticket-box" => BiographyText("Auction", "Аукцион"),
                    "personal-money" => BiographyText("My cashbook", "Моя касса"),
                    "duties" => BiographyText("Duties", "Поручения"),
                    "personal-profile" => BiographyText("Profile", "Анкета"),
                    _ => tab.Text
                };
                links.Add(tab);
                tabs.Add(tab);
            }
            stripWidths.Add(links.ToArray());
        }
        int padding = 16;
        void Fit()
        {
            if (index.Size.X <= 0) return;
            int inset = 16;
            // Width is limited by the greater of the label and the active links.
            // Reserve the back slot on the cover and round each group separately.
            for (; inset > 5; --inset)
            {
                float width = 9 * (stripWidths.Count - 1);
                for (int i = 0; i < stripWidths.Count; i++)
                {
                    var children = stripWidths[i];
                    var row = children.Sum(b => b.GetCombinedMinimumSize().X + 2 * (inset - padding))
                        + 2 * (children.Length - 1);
                    width += Mathf.Ceil(Mathf.Max(sectionTitles[i].GetCombinedMinimumSize().X, row));
                }
                if (width <= index.Size.X - 4) break;
            }
            if (padding != inset)
            {
                padding = inset;
                foreach (var button in tabs) StyleIndexEntry(button, button == desk.Back, padding);
            }
            backSlot.CustomMinimumSize = new Vector2(desk.Back.GetCombinedMinimumSize().X, 0);
        }
        index.Resized += Fit;
        Fit();
    }

    private Tween _sheetTurn;
    private Control _curl;
    private float _curlPhase;

    private void EndSheetTurn()
    {
        if (IsInstanceValid(_sheetTurn)) _sheetTurn.Kill();
        _sheetTurn = null;
        if (IsInstanceValid(_curl)) _curl.Hide();
    }

    private void TurnSheet(Control sheet)
    {
        EndSheetTurn();
        if (PresentationSettingsDialog.ReducedMotion || !sheet.IsVisibleInTree()) return;
        // A single transparent overlay stays outside the containers. Follow the visible
        // part of the actual page while layout settles or the reader scrolls.
        if (!IsInstanceValid(_curl) || !_curl.IsInsideTree())
        {
            _curl = new Control
            {
                Name = "paper-curl", MouseFilter = MouseFilterEnum.Ignore, ClipContents = true,
                FocusMode = FocusModeEnum.None, ZIndex = 8, Visible = false
            };
            AddChild(_curl);
            _curl.Draw += DrawPageEdge;
        }
        _sheetTurn = CreateTween();
        _sheetTurn.TweenMethod(Callable.From<float>(phase =>
        {
            if (PresentationSettingsDialog.ReducedMotion || !IsInstanceValid(sheet) || !sheet.IsVisibleInTree())
            {
                _curl.Hide();
                return;
            }
            var view = sheet.GetGlobalRect().Intersection(_campaignScroll.GetGlobalRect());
            _curl.Visible = view.Size.X > 12 && view.Size.Y > 12;
            if (!_curl.Visible) return;
            _curl.GlobalPosition = view.Position;
            _curl.Size = view.Size;
            _curlPhase = phase;
            _curl.QueueRedraw();
        }), 0f, 1f, .22).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        _sheetTurn.TweenCallback(Callable.From(_curl.Hide));
    }

    private void DrawPageEdge()
    {
        float width = _curl.Size.X, height = _curl.Size.Y;
        float reach = Math.Min(width * .32f, 265) * (1 - _curlPhase);
        if (reach < 1) return;
        float shade = Math.Clamp(reach / 38f, 0, 1);
        // Strips are tapered along the crease, from the cast shadow through
        // the raised linen highlight to the darker reverse of the sheet.
        void Band(float left, float right, Color start, Color end)
        {
            float x1 = width - reach * left, x2 = width - reach * right;
            float y1 = width - reach * left * .38f, y2 = width - reach * right * .38f;
            start.A *= shade;
            end.A *= shade;
            _curl.DrawPolygon(new[] { new Vector2(x1, 0), new Vector2(x2, 0),
                new Vector2(y2, height), new Vector2(y1, height) }, new[] { start, end, end, start });
        }
        Band(1.48f, 1, new Color("25170700"), new Color("25170761"));
        Band(1, .98f, new Color("fffae7"), new Color("fff7de"));
        Band(.98f, .52f, new Color("e1d1b3"), new Color("fbf2da"));
        Band(.52f, 0, new Color("fbf2da"), new Color("958468"));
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
        EndSheetTurn();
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
