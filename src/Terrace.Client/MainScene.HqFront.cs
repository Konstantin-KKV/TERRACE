using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private enum Front { Club, Press, Match }
    private Front _hqFront;
    private static bool CompareHeadquarters => OS.GetCmdlineUserArgs().Contains("--hq-compare");

    private void OpenClubPress()
    {
        ShowWorkspace(Workspace.Culture);
        _workshopTabs.CurrentTab = _workshopTabs.GetTabIdxFromControl(_fanzinePage);
        _editingFanzine = true;
        ShowFanzineMode();
        _fanzineTitle.GrabFocus();
        _campaignScroll.ScrollVertical = 0;
    }

    private void AlignJournal(Control journal)
    {
        if (!IsInstanceValid(journal) || !journal.IsVisibleInTree()) return;
        var front = _overview.FindChild("hq-front", true, false) as Control;
        if (front == null) return;
        while (journal.GetParent() != _overview && journal.GetParent() is Control parent)
            journal = parent;
        _campaignScroll.ScrollVertical = Mathf.RoundToInt(journal.GlobalPosition.Y - front.GlobalPosition.Y);
    }

    // The front page is a view of the same journal. Only the existing journal can spend money.
    private void BuildHqFront(Organization group, (Fixture Fixture, bool Display)? agenda,
        IReadOnlyList<RoomOption> options, IReadOnlyList<Fixture> dates, bool rented, Control journal)
    {
        var scroll = _campaignScroll;
        var page = new Control { Name = "hq-front", ClipContents = true, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _overview.AddChild(page);
        _overview.MoveChild(page, 0);
        void Fit()
        {
            page.CustomMinimumSize = new Vector2(0, Math.Max(580, scroll.Size.Y));
            page.QueueRedraw();
        }
        scroll.Resized += Fit;
        page.TreeExiting += () => scroll.Resized -= Fit;
        page.Resized += page.QueueRedraw;
        Fit();

        void ReadJournal(RoomOption option)
        {
            if (option != null && _rentPriority == group.Id)
            {
                _rentPriority = null;
                _roomChoice = option.Key;
                BuildGroupRoom();
                Callable.From(FocusRoomAgenda).CallDeferred();
                return;
            }
            var choice = _roomRows.FirstOrDefault(row => row.Option == option).Choice;
            if (choice is { Disabled: false }) choice.ButtonPressed = true;
            var target = choice is { Disabled: false } ? choice : RoomAgendaTarget();
            target?.GrabFocus();
            AlignJournal(journal);
        }

        void Switch(Front next)
        {
            if (_hqFront == next) return;
            _hqFront = next;
            BuildGroupRoom();
            scroll.ScrollVertical = 0;
            var button = _overview.FindChild("front-" + next, true, false) as Button;
            Callable.From(() =>
            {
                if (IsInstanceValid(button) && button.IsVisibleInTree())
                {
                    button.GrabFocus();
                    scroll.ScrollVertical = 0;
                }
            }).CallDeferred();
        }

        var view = new HqPage(this, page, group, dates, options, agenda, rented, ReadJournal, Switch);
        view.Compose();
    }

    private sealed partial class HqPage
    {
        private readonly MainScene game;
        private readonly Control page;
        private readonly Organization group;
        private readonly FootballClub club;
        private readonly TerraceDesign.ClubTheme colours;
        private readonly IReadOnlyList<Fixture> dates;
        private readonly IReadOnlyList<RoomOption> options;
        private readonly Fixture next, away, decision;
        private readonly bool display, rented;
        private readonly Action<RoomOption> read;
        private readonly Action<Front> change;
        private readonly Font headline;
        private readonly List<Action> layers = new();
        private static readonly Color Chalk = new("f5eddb"), Dust = new("c9c4b8"), Soot = new("141516"),
            Red = new("a42122"), Brass = new("f3bb64"), Grass = new("98bd6b");
        private const float Width = 1600, Height = 750;
        private Font Body => game._labelFont;
        private Font Mono => game._figureFont;
        private Font Serif => game._editorialFont;
        private WorldState World => game._world;
        private string T(string en, string ru) => game.BiographyText(en, ru);
        private string Dated(DateOnly day) => day.Year==World.CurrentDate.Year ? game.OverviewDate(day)
            : day.ToString("dd.MM.yyyy",System.Globalization.CultureInfo.InvariantCulture);
        private string Date(Fixture f) => f == null ? "—" : Dated(f.Date);
        private string City(Fixture f) => f == null ? "—" : game.AtlasCityLabel(World.VenueOf(f).City);
        private string Opponent(Fixture f) => f == null ? T("No fixture", "Нет матча")
            : game.ClubTableName(f.HomeClubId == group.ClubId ? f.AwayClubId : f.HomeClubId);
        private string FixtureName(Fixture f) => f == null ? T("Calendar", "Календарь")
            : game.FixtureLabel(f);
        private string Cash => game.Money(group.Cash);
        private int Members => group.Members.Count(m => WorldState.IsCurrentMember(m.Value));
        private string Topic => decision == null ? T("Week book", "Недельник")
            : display ? T("Stand display", "Оформление трибуны") : T("Away travel", "Проезд на матч");
        private string Limit => options.Count > 0 ? T("By ", "До ") + Dated(options[0].Cutoff) : "";
        private void Inspect(Fixture f)
        {
            if (f == null) game.OpenNoticeboard();
            else game.OpenMatchday(f.Id);
        }

        public HqPage(MainScene scene, Control surface, Organization owner, IReadOnlyList<Fixture> fixtures,
            IReadOnlyList<RoomOption> quotes, (Fixture Fixture, bool Display)? agenda, bool hasRoom,
            Action<RoomOption> journal, Action<Front> select)
        {
            game = scene;
            page = surface;
            group = owner;
            club = World.Clubs[group.ClubId];
            colours = TerraceDesign.ResolveClubTheme(club);
            dates = fixtures;
            next = dates.FirstOrDefault();
            away = dates.FirstOrDefault(f => game._simulator.MatchdayVenueFor(group.Id, f.Id) == MatchdayVenue.Away);
            decision = agenda?.Fixture;
            display = agenda?.Display ?? false;
            options = quotes;
            rented = hasRoom;
            read = journal;
            change = select;
            headline = new FontVariation { BaseFont = game._displayFont, VariationEmbolden = .68f };
        }

        public void Compose()
        {
            switch (game._hqFront)
            {
                case Front.Press: PressPage(); break;
                case Front.Match: MatchPage(); break;
                default:
                    if (CompareHeadquarters) ClubPage();
                    else InteriorPage();
                    break;
            }
            Fill(0, 692, Width, 58, Soot);
            Rule(0, 692, Width, Dust, 2);
            if (CompareHeadquarters) ComparisonTabs();
            else
            {
                void Link(string id, string label, int x, int w, Action go)
                {
                    Text(label, x + 24, 732, w - 42, 25, Chalk);
                    Fill(x + w - 2, 706, 1, 32, new Color("726b5d"));
                    Hit(id, label, x, 695, w, 55, go);
                }
                Link("editor", T("Fanzine desk", "Редакция фанзина"), 0, 269, game.OpenClubPress);
                Link("paper", T("Terrace paper", "Газета трибуны"), 269, 245, () => game.OpenAccounts("newspaper"));
                if (game._hqFront == Front.Club)
                    Link("atlas", T("Travel map", "Карта выездов"), 514, 236, game.OpenTravelMap);
                else
                    Link("archive", T("Club archive", "Архив группы"), 514, 236, () => game.OpenAccounts("archive"));
                Text(World.CurrentDate.ToString("dd.MM.yyyy"),775,730,211,22,Dust,Mono);
                Fill(1100,695,500,55,colours.Palette.Deep);
            }
            Text(T("Decisions & premises  ↓", "Журнал решений и помещение  ↓"), 1126, 732, 448, 26, CompareHeadquarters ? Chalk : colours.TextOnDeep, null, true);
            Hit("journal", T("Read the journal", "Открыть журнал решений"), 1100, 695, 500, 55, () => read(null));
            page.Draw += () =>
            {
                page.DrawSetTransform(Vector2.Zero, 0, page.Size / new Vector2(Width, Height));
                foreach (var paint in layers) paint();
            };
        }

        private void ComparisonTabs()
        {
            Text(T("HQ VIEW", "ВИД ШТАБА"), 19, 730, 150, 21, Dust, Mono);
            var labels = new[] { T("A   Club room", "A   Клубная"), T("B   Fanzine", "B   Фанзин"), T("C   Match ticket", "C   Билет") };
            foreach (var face in Enum.GetValues<Front>())
            {
                int i = (int)face, x = 172 + i * 207;
                var selected = game._hqFront == face;
                if (selected) Fill(x, 696, 205, 54, Red);
                Text(labels[i], x + 17, 732, 176, 26, Chalk);
                Hit(face.ToString(), labels[i], x, 696, 205, 54, () => change(face));
            }
        }

        // All print coordinates and button anchors share the same trim size.
        private void Hit(string id, string label, float x, float y, float w, float h, Action open)
        {
            var b = new Button { Name = "front-" + id, TooltipText = label, AccessibilityName = label,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand, FocusMode = Control.FocusModeEnum.All };
            var empty = new StyleBoxEmpty();
            foreach (var state in new[] { "normal", "pressed", "hover", "focus" })
            {
                if (state == "normal") { b.AddThemeStyleboxOverride(state, empty); continue; }
                var border = new StyleBoxFlat { BgColor = new Color(1, .9f, .55f, state == "focus" ? 0 : state == "pressed" ? .28f : .10f),
                    BorderColor = state == "hover" ? Chalk : Brass };
                border.SetBorderWidthAll(state == "focus" ? 4 : 2);
                b.AddThemeStyleboxOverride(state, border);
            }
            page.AddChild(b);
            b.SetAnchor(Side.Left, x / Width, false);
            b.SetAnchor(Side.Top, y / Height, false);
            b.SetAnchor(Side.Right, (x + w) / Width, false);
            b.SetAnchor(Side.Bottom, (y + h) / Height, false);
            b.Pressed += open;
        }

        private void Fill(float x, float y, float w, float h, Color ink) =>
            layers.Add(() => page.DrawRect(new Rect2(x,y,w,h), ink));
        private void Rule(float x, float y, float width, Color ink, float thickness = 1) => Fill(x,y,width,thickness,ink);
        private void Frame(float x, float y, float w, float h, Color ink, float size = 1) =>
            layers.Add(() => page.DrawRect(new Rect2(x,y,w,h), ink, false, size));

        private string Text(string word, float x, float line, float width, int size, Color ink, Font face = null, bool right = false)
        {
            if (string.IsNullOrEmpty(word)) return string.Empty;
            face ??= headline;
            float Measure(string s, int pt) => face.GetStringSize(s, fontSize: pt).X;
            float length = Measure(word, size);
            if (length > width)
            {
                size = Math.Max(Math.Min(20, size), (int)(size * width / length));
                if (Measure(word, size) > width)
                {
                    while (word.Length > 1 && Measure(word + "…", size) > width) word = word[..^1];
                    word += "…";
                }
            }
            layers.Add(() => page.DrawString(face, new Vector2(x, line), word,
                right ? HorizontalAlignment.Right : HorizontalAlignment.Left, width, size, ink));
            return word;
        }

        private void Photo(Texture2D photo, float x, float y, float w, float h, float tint = 1)
        {
            if (photo == null) return;
            var size = photo.GetSize();
            var crop = new Vector2(w,h) / Math.Max(w / size.X, h / size.Y);
            layers.Add(() => page.DrawTextureRectRegion(photo, new Rect2(x,y,w,h),
                new Rect2((size-crop)/2, crop), new Color(tint,tint,tint)));
        }

        private void Fade(float x, float y, float w, float h, float start, float end)
        {
            var top = new Color(.025f,.022f,.018f,start);
            var bottom = new Color(.025f,.022f,.018f,end);
            layers.Add(() => page.DrawPolygon([new(x,y),new(x+w,y),new(x+w,y+h),new(x,y+h)],
                [top,top,bottom,bottom]));
        }

        private void Edge(float x, float y, float length, Color ink, float rough = 2)
        {
            var rand = new Random((int)(x + y + length));
            var points = Enumerable.Range(0, (int)length / 4 + 1)
                .Select(i => new Vector2(x + 4*i, y + (float)(rand.NextDouble()-.5)*rough)).ToArray();
            layers.Add(() => page.DrawPolyline(points, ink, 2, true));
        }

        private void Badge(ClubId id, float x, float y, float size) => Photo(game.ClubBadge(id), x,y,size,size);
        private static Texture2D Art(string key) => TerraceKitArt.Photo(key);
        private static Texture2D Cut(string key, int x, int y, int w, int h) => TerraceKitArt.Crop(key, new Rect2(x,y,w,h));
        private Texture2D Room => GD.Load<Texture2D>(rented ? "res://art/room-rented.jpg" : "res://art/room-informal.jpg");
    }
}
