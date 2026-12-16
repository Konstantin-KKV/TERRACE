using System;
using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private VBoxContainer _worldMapPage = null!;
    private TabContainer _worldPapers = null!;
    private Button _worldReturn = null!;
    private readonly Button[] _worldLinks = new Button[7];
    private int _mapScroll;
    private Control _mapOrigin;
    private VBoxContainer _leaguePrint = null!;
    private VBoxContainer _leagueFixtures = null!;

    // One world workspace, with separate reading space for its four papers.
    // Keep the map alive so opening a document cannot lose its search, layer or selected city.
    private VBoxContainer BuildWorldPages(VBoxContainer world)
    {
        var index = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        index.AddThemeConstantOverride("h_separation", 3);
        MountIndex(world, index);
        _worldReturn = RoomLink(index, BiographyText("← Map and calendar", "← Карта и календарь"), ReturnToWorldMap, arrow: false);
        StyleIndexEntry(_worldReturn, true);
        _worldReturn.Name = "world-back-map";
        _worldReturn.TooltipText = _worldReturn.Text + "   Esc";
        _worldReturn.Visible = false;
        void Link(int page, string key, string en, string ru)
        {
            var button = RoomLink(index, BiographyText(en, ru), () => OpenWorldPage(page), arrow: false);
            _worldLinks[page] = button;
            button.Name = "world-open-" + key;
            button.ToggleMode = true;
            StyleIndexEntry(button);
        }
        Link(0, "table", "League table", "Таблица лиги");
        Link(1, "exchange", "Exchanges", "Обмены");
        Link(2, "rules", "Club access", "Правила клуба");
        Link(3, "economy", "Regional economy", "Экономика региона");
        Link(4, "week", "Week book", "Недельник");
        Link(5, "grounds", "Grounds", "Стадионы");
        Link(6, "chronicle", "World chronicle", "Хроника мира");
        _worldMapPage = ColumnBody(world);
        _worldMapPage.Name = "world-map-page";
        _worldPapers = new TabContainer { Name = "world-supplement", Visible = false, TabsVisible = false };
        _worldPapers.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        world.AddChild(_worldPapers);
        return _worldMapPage;
    }

    private FoldableContainer _worldInsert;
    private int _insertPosition;
    private bool _insertClosed;

    private void ReplaceMapInsert()
    {
        if (_worldInsert is not { } sheet) return;
        _worldInsert = null;
        SetDirectorySize(false);
        sheet.Reparent(_worldMapPage, false);
        _worldMapPage.MoveChild(sheet, _insertPosition);
        sheet.Folded = _insertClosed;
        if (sheet == _weekBook && !_insertClosed) RefreshDatedCalendar();
    }

    private void SetDirectorySize(bool enlarged)
    {
        // A 125% interface leaves about 864 logical pixels at 16:9.
        // Leave the selected source and the next-city link on the same page.
        var height = enlarged ? Mathf.Clamp(GetViewportRect().Size.Y - 440, 350, 565) : 365;
        var rows = enlarged ? (int)Mathf.Clamp(height - 235, 115, 330) : 125;
        if (_groundBook.FindChild("ground-directory-map", true, false) is Control map)
            map.CustomMinimumSize = new Vector2(0, height);
        if (_groundBook.FindChild("ground-directory-list", true, false) is ItemList list)
            FitRegisterRows(list, rows);
    }

    private void OpenWorldPage(int page)
    {
        if (_worldPapers.IsTabHidden(page)) return;
        if (_worldMapPage.Visible)
        {
            _mapScroll = _campaignScroll.ScrollVertical;
            _mapOrigin = GetViewport().GuiGetFocusOwner();
        }
        ReplaceMapInsert();
        _worldMapPage.Hide();
        _worldReturn.Show();
        _worldPapers.CurrentTab = page;
        _worldPapers.Show();
        for (int i = 0; i < _worldLinks.Length; i++) _worldLinks[i].SetPressedNoSignal(i == page);
        if (page == 1) RefreshInternationalSection();
        if (page is 4 or 5)
        {
            _worldInsert = page == 4 ? _weekBook : _groundBook;
            _insertPosition = _worldInsert.GetIndex();
            _insertClosed = _worldInsert.Folded;
            _worldInsert.Reparent(_worldPapers.GetTabControl(page), false);
            _worldInsert.Folded = false;
            if (page == 4) RefreshDatedCalendar();
            else SetDirectorySize(true);
        }
        TurnSheet(_worldPapers.GetTabControl(page));
        _worldLinks[page].GrabFocus();
        _campaignScroll.ScrollVertical = 0;
    }

    private void ResetWorldPages()
    {
        if (_worldPapers is null || !_worldPapers.Visible) return;
        ReplaceMapInsert();
        _worldPapers.Hide();
        _worldReturn.Hide();
        _worldMapPage.Show();
        foreach (var link in _worldLinks) link.SetPressedNoSignal(false);
        _mapOrigin = null;
    }

    private async void ReturnToWorldMap()
    {
        var origin = _mapOrigin;
        var scroll = _mapScroll;
        int previous = _worldPapers.CurrentTab;
        ResetWorldPages();
        var target = IsInstanceValid(origin) && origin.IsVisibleInTree() && !origin.IsQueuedForDeletion()
            ? origin : _worldLinks[previous];
        target.GrabFocus();
        // Wait for the map to replace the shorter paper in the scroll container.
        var tree = GetTree();
        for (int layout = 0; layout < 3; layout++)
        {
            await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            if (!IsInstanceValid(target) || !target.IsVisibleInTree() || !target.HasFocus() || !_worldMapPage.Visible) return;
            _campaignScroll.ScrollVertical = scroll;
            if (_campaignScroll.ScrollVertical == scroll) return;
        }
    }

    public override void _UnhandledKeyInput(InputEvent input)
    {
        if (input is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }) return;
        if (_journeyPrint?.IsVisibleInTree() == true)
        {
            _journeySwitch.ButtonPressed = false;
            GetViewport().SetInputAsHandled();
            return;
        }
        if (_reading != null)
        {
            CloseReading(true);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (_worldPapers?.IsVisibleInTree() == true && GetViewport().GuiGetFocusOwner() is not LineEdit)
        {
            ReturnToWorldMap();
            GetViewport().SetInputAsHandled();
        }
    }

    private VBoxContainer WorldPhotograph(Container parent, string name, string key, float ratio, int height,
        string caption, string title, Texture2D photograph = null)
    {
        var mount = new PanelContainer { Name = name, CustomMinimumSize = new Vector2(0, height),
            SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = ratio };
        mount.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        parent.AddChild(mount);
        mount.ClipContents = true;
        var print = new Control { MouseFilter = MouseFilterEnum.Ignore };
        mount.AddChild(print);
        var image = photograph ?? TerraceKitArt.Photo(key);
        print.Draw += () =>
        {
            print.DrawRect(new Rect2(Vector2.Zero, print.Size), Ink);
            if (image is null) DrawWorldLinocut(print, key);
            else DrawBleed(print, image, new Rect2(Vector2.Zero, print.Size), .94f);
            // Retain a light band of the original photograph above the caption.
            for (int i = 0; i < 48; i++)
            {
                float amount = Math.Clamp((i - 7) / 22f, 0, 1);
                float y = print.Size.Y / 48;
                print.DrawRect(new Rect2(0, y*i, print.Size.X, y+.1f), new Color(.035f, .04f, .044f, .09f+.82f*amount));
            }
        };
        print.Resized += print.QueueRedraw;
        var margin = new MarginContainer();
        foreach (var edge in new[] { "left", "right", "bottom" }) margin.AddThemeConstantOverride("margin_" + edge, 20);
        margin.AddThemeConstantOverride("margin_top", height/3);
        mount.AddChild(margin);
        var writing = ColumnBody(margin);
        writing.Alignment = BoxContainer.AlignmentMode.End;
        BoldLabel(writing, caption.ToUpper(UiCulture), 18, new Color("ffd692")).AddThemeColorOverride("font_shadow_color", Ink);
        EditorialLabel(writing, title, 39, Sheet).AddThemeColorOverride("font_shadow_color", Ink);
        return writing;
    }

    // Two-colour print for installations without the development photographs.
    private static void DrawWorldLinocut(Control paper, string key)
    {
        float w = paper.Size.X, h = paper.Size.Y;
        if (w < 1 || h < 1) return;
        bool railway = key is "world_station_hall" or "world_station_platform";
        var sky = new Color(railway ? "917552" : "697e83");
        var light = new Color("efce91");
        float pitch = Math.Clamp(h * .24f, 60f, 105f);
        void Stroke(float x, float y, float toX, float toY, float width = 4) =>
            paper.DrawLine(new Vector2(x, y), new Vector2(toX, toY), Ink, width, true);
        paper.DrawRect(new Rect2(0, 0, w, h * .65f), sky);
        if (railway)
        {
            // The iron trusses and a suspended station clock.
            float lower = h * .27f;
            for (float x = -pitch; x < w; x += pitch)
            {
                Stroke(x, lower, x + pitch * .5f, 0, 6);
                Stroke(x + pitch * .5f, 0, x + pitch, lower, 6);
                Stroke(x, 0, x, lower, 2);
            }
            Stroke(0, lower, w, lower, 10);
            for (float x = pitch * .35f; x < w; x += pitch * 3)
            {
                Stroke(x, lower, x, h, 11);
                Stroke(x, lower + 38, x + 36, lower);
                Stroke(x, lower + 38, x - 36, lower);
            }
            float radius = Math.Min(h * .18f, w * .1f);
            var centre = new Vector2(w * .8f, lower + radius + 9);
            paper.DrawCircle(centre, radius + 7, Ink);
            paper.DrawCircle(centre, radius, light);
            for (int i = 0; i < 12; i++)
            {
                var tick = Vector2.Up.Rotated(Mathf.Tau * i / 12);
                paper.DrawLine(centre + tick * radius * .78f, centre + tick * radius * .95f, Ink, 3);
            }
            paper.DrawLine(centre, centre + new Vector2(.53f, -.34f) * radius, Ink, 4);
            paper.DrawLine(centre, centre + new Vector2(-.37f, -.16f) * radius, Ink, 5);
            return;
        }
        // Floodlights over the sloping roof of the home end.
        foreach (float x in new[] { w * .58f, w * .86f })
        {
            Stroke(x - 8, h, x - 3, h * .12f, 6);
            Stroke(x + 8, h, x + 3, h * .12f, 6);
            float step = Math.Clamp(h / 24, 8, 15);
            paper.DrawRect(new Rect2(x - 3 * step, h * .06f, 6 * step, 3 * step), Ink);
            for (int i = 0; i < 18; i++)
                paper.DrawRect(new Rect2(x + (i % 6 - 2.85f) * step, h * .06f + (i / 6 + .15f) * step, .7f * step, .7f * step), light);
        }
        float Roof(float x) => h * (.13f + .38f * x / w);
        for (float x = 0; x < w; x += pitch)
        {
            Stroke(x, Roof(x), x + pitch, Roof(x + pitch) + 32, 5);
            Stroke(x, Roof(x), x, h, 7);
        }
        Stroke(0, Roof(0), w, Roof(w), 12);
        Stroke(0, Roof(0) + 32, w, Roof(w) + 32, 6);
    }

    private void RefreshLeaguePrint(LeagueSeason season)
    {
        ClearChildren(_leaguePrint);
        ClearChildren(_leagueFixtures);
        var ids = season.FixtureIds.ToHashSet();
        var games = _world.Fixtures.Where(f => ids.Contains(f.Id)).OrderBy(f => f.Date).ToArray();
        var next = games.FirstOrDefault(f => f.Result is null);
        var completed = games.Count(game => game.Result is not null);
        var day = next?.Date ?? games.LastOrDefault()?.Date;
        var banner = WorldPhotograph(_leaguePrint, "league-mast", "stadium_mountain_ground", 1.65f, 182,
            BiographyText("League edition", "Выпуск лиги") + "   /   " + MatchDate(season.CompletedOn ?? _world.CurrentDate),
            season.DisplayName);
        var progress = BoldLabel(banner, BiographyText(
            $"Matches played   {completed} / {games.Length}    ·    Clubs   {season.Participants.Count()}",
            $"Сыграно матчей   {completed} / {games.Length}    ·    Клубов   {season.Participants.Count()}"), 18, Sheet);
        progress.AddThemeFontOverride("font", _figureFont);
        if (season.Participants.Contains(GetSelectedOrganization().ClubId))
        {
            var team = GetSelectedOrganization().ClubId;
            var own = games.FirstOrDefault(f => f.Result is null && (f.HomeClubId == team || f.AwayClubId == team));
            if (own != null && _simulator.MatchdayVenueFor(GetSelectedOrganization().Id, own.Id) != null)
                SeasonLink(banner, MatchDate(own.Date) + "   ·   " + FixtureLabel(own), "league-next-plan", () => OpenMatchday(own.Id));
        }
        if (day is null) return;
        var list = DocumentSurface(_leagueFixtures, "document", Sheet);
        var title = Columns(list);
        var heading = next is null ? BiographyText("Final scores", "Последние результаты") : BiographyText("Next fixtures", "Ближайшие матчи");
        EditorialLabel(title, heading, 26, Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        BoldLabel(title, MatchDate(day.Value), 21, Burgundy).AutowrapMode = TextServer.AutowrapMode.Off;
        Rule(list, Ink, 2);
        foreach (var fixture in games.Where(f => f.Date == day))
        {
            var row = Columns(list);
            var score = fixture.Result is { } result ? $"{result.HomeGoals} : {result.AwayGoals}" : "—";
            var home = BoldLabel(row, ClubTableName(fixture.HomeClubId), 20, Ink);
            home.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            home.HorizontalAlignment = HorizontalAlignment.Right;
            ClubPrint(row, _world.Clubs[fixture.HomeClubId], 30);
            var centre = BoldLabel(row, score, 21, Burgundy);
            centre.AddThemeFontOverride("font", _figureFont);
            centre.CustomMinimumSize = new Vector2(76,0);
            centre.HorizontalAlignment = HorizontalAlignment.Center;
            ClubPrint(row, _world.Clubs[fixture.AwayClubId], 30);
            BoldLabel(row, ClubTableName(fixture.AwayClubId), 20, Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        }
    }
}
