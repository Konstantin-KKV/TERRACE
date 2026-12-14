using Godot;
using System;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private OrganizationId? _albumGroup;
    private FixtureId? _albumMark;
    private bool _albumAway;
    private ReadingDesk _collectionBook;

    private void OpenVisit(FixtureId id)
    {
        _albumGroup = GetSelectedOrganization().Id;
        _albumMark = id;
        _albumAway = false;
        ShowWorkspace(Workspace.Museum);
        ReadPaper(_collectionBook, "visits");
    }

    private void BuildVisitAlbum(VBoxContainer album)
    {
        var group = GetSelectedOrganization();
        if (_albumGroup != group.Id)
        {
            _albumGroup = group.Id;
            _albumMark = null;
            _albumAway = false;
        }
        var passport = _simulator.OrganizationPassport(group.Id);
        GroupColours(album, group, "album-knit", BiographyText(
            $"{passport.HomeMatches} home   /   {passport.AwayMatches} away   /   {passport.Grounds.Count} grounds",
            $"Дома {passport.HomeMatches}   /   Выезды {passport.AwayMatches}   /   Стадионы {passport.Grounds.Count}"));
        var spread = Columns(album, 12);
        var index = DocumentSurface(spread, "document", Sheet, .79f);
        var cover = Columns(index);
        var home = _world.Clubs[group.ClubId];
        ClubPrint(cover, home, 48);
        var mark = EditorialLabel(cover, BiographyText("MATCH ALBUM", "АЛЬБОМ МАТЧЕЙ"), 30, Ink);
        mark.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        mark.VerticalAlignment = VerticalAlignment.Center;
        Rule(index, Burgundy, 3);
        var leaf = ColumnBody(spread, 1.56f);
        var choice = new CheckButton { Name = "album-away", Text = BiographyText("Away only", "Только выезды"), ButtonPressed = _albumAway };
        index.AddChild(choice);
        var list = NewList(206);
        list.Name = "album-index";
        StyleRegisterIndex(list);
        index.AddChild(list);
        var stickers = ColumnBody(index);
        stickers.Name = "album-stickers";
        var entries = Array.Empty<PassportEntry>();
        void Select(int slot)
        {
            ClearChildren(leaf);
            if (slot < 0 || slot >= entries.Length)
            {
                index.SizeFlagsVertical = SizeFlags.ShrinkBegin;
                var place = WorldPhotograph(leaf, "album-first-ground", "world_ground_gate", 1, 200,
                    BiographyText("Attendance", "Посещения"), _albumAway ? BiographyText("No away trips yet", "Выездов пока нет")
                    : BiographyText("Your first match", "Первый матч группы"));
                OverviewLabel(place, BiographyText("A visit is filed when someone from the group attends.",
                    "Запись появится, когда кто-нибудь из группы побывает на матче."), 19, Sheet);
                FixtureSlips(leaf, _simulator.UpcomingMatchdays(group.Id).Where(game =>
                    !_albumAway || _simulator.MatchdayVenueFor(group.Id, game.Id) == MatchdayVenue.Away),
                    "album-plan-", fixture => OpenMatchday(fixture));
                return;
            }
            index.SizeFlagsVertical = SizeFlags.Fill;
            var visit = entries[slot];
            _albumMark = visit.FixtureId;
            var match = _world.Fixtures.FirstOrDefault(f => f.Id == visit.FixtureId);
            var view = match == null ? null : StandSectionProof.ForFixture(_world.GroundIdOf(match)?.Value);
            var photo = WorldPhotograph(leaf, "album-photo", visit.Venue == MatchdayVenue.Away
                ? "world_station_platform" : "stadium_mountain_ground", 1, 236, MatchDate(visit.Date), AtlasCityLabel(visit.City),
                StandSectionProof.GroundPhoto(view));
            var atGround = passport.Entries.Where(mark => mark.City == visit.City && mark.Ground == visit.Ground).ToList();
            var ordinal = atGround.FindIndex(mark => mark.FixtureId == visit.FixtureId) + 1;
            var returnLine = ordinal <= 1 ? BiographyText("First visit", "Первое посещение")
                : BiographyText($"Visit {ordinal} · first here {MatchDate(atGround[0].Date)}",
                    $"Визит № {ordinal} · впервые здесь {MatchDate(atGround[0].Date)}");
            var caption = OverviewLabel(photo, visit.Ground + "   /   " + returnLine, 18, Sheet);
            caption.Name = "album-return";
            caption.AddThemeColorOverride("font_shadow_color", Ink);
            VisitStub(leaf, visit, () => OpenMatchday(visit.FixtureId), "album-open-match", Ui("nav-matchday"));
        }
        void Populate()
        {
            entries = passport.Entries.Where(item => !_albumAway || item.Venue == MatchdayVenue.Away).Reverse().ToArray();
            list.Clear();
            ClearChildren(stickers);
            VisitStickers(stickers, entries, slot =>
            {
                list.Select(slot);
                list.EnsureCurrentIsVisible();
                Select(slot);
                PresentationAudio.Play(PresentationAudio.Cue.Stamp);
            });
            list.Visible = entries.Length != 0;
            foreach (var item in entries)
            {
                int row = list.AddItem($"{OverviewDate(item.Date)}   {AtlasCityLabel(item.City)}   {item.Score}");
                list.SetItemTooltip(row, WorkshopMatch(item.FixtureId, item.Match) + "   /   " + item.Ground);
            }
            int selected = Math.Max(0, Array.FindIndex(entries, e => e.FixtureId == _albumMark));
            if (list.Visible)
            {
                list.Select(selected);
                list.EnsureCurrentIsVisible();
            }
            Select(selected);
        }
        list.ItemSelected += row => { PresentationAudio.Play(PresentationAudio.Cue.Stamp); Select((int)row); };
        choice.Toggled += away => { _albumAway = away; Populate(); };
        Populate();
    }

    // One die-cut per visited ground. The first visit is the source even after later trips there.
    private void VisitStickers(VBoxContainer parent, PassportEntry[] entries, Action<int> select)
    {
        if (entries.Length == 0)
        {
            Rule(parent, Burgundy, 2);
            EditorialLabel(parent, BiographyText("Ground stickers", "Наклейки стадионов"), 24, Ink);
            OverviewLabel(parent, BiographyText("The first stamp from each ground adds a sticker. Open it to see that first visit.",
                "Каждый новый стадион даёт наклейку. По ней можно вернуться к первому посещению."), 19, Ink);
            return;
        }
        var grounds = entries.Select((entry, slot) => (entry, slot)).GroupBy(pair => (pair.entry.City, pair.entry.Ground))
            .Select(set => set.Last()).OrderByDescending(pair => pair.entry.Date).ToArray();
        BoldLabel(parent, BiographyText($"First visits   /   {grounds.Length}", $"Первые посещения   /   {grounds.Length}"), 18, Burgundy);
        var line = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        line.AddThemeConstantOverride("h_separation", 6);
        line.AddThemeConstantOverride("v_separation", 8);
        parent.AddChild(line);
        var fixtures = _world.Fixtures.ToDictionary(f => f.Id);
        foreach (var (visit, slot) in grounds)
        {
            if (!fixtures.TryGetValue(visit.FixtureId, out var game)) continue;
            var caption = AtlasCityLabel(visit.City).ToUpper(UiCulture);
            var team = game.Kind != FootballFixtureKind.NationalFriendly ? _world.Clubs[game.HomeClubId] : null;
            var colour = team == null ? Ink : TerraceDesign.ResolveClubTheme(team).Palette.Deep;
            var crest = team == null ? null : ClubBadge(team.Id);
            var sticker = new Button { Name = "visit-sticker-" + game.Id.Value, CustomMinimumSize = new Vector2(136, 128),
                MouseDefaultCursorShape = CursorShape.PointingHand, ClipContents = true,
                TooltipText = caption + "   /   " + visit.Ground + "   /   " + MatchDate(visit.Date) };
            sticker.AccessibilityName = sticker.TooltipText;
            line.AddChild(sticker);
            foreach (string state in new[] { "normal", "pressed", "hover", "focus" })
                sticker.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
            sticker.Draw += () =>
            {
                var centre = new Vector2(68, 64);
                bool up = sticker.IsHovered() || sticker.HasFocus();
                sticker.DrawSetTransform(centre, up ? 0 : (visit.Date.Day % 5 - 2) * .047f);
                sticker.DrawCircle(new Vector2(2, 3), 59, new Color("47331f63"),true,-1,true);
                sticker.DrawCircle(Vector2.Zero, 59, up ? TerraceDesign.Focus : new Color("fffae7"),true,-1,true);
                sticker.DrawCircle(Vector2.Zero, 54, colour,true,-1,true);
                sticker.DrawCircle(Vector2.Zero, 48, new Color("f6edd555"),false,1,true);
                if (crest != null) sticker.DrawTextureRect(crest, new Rect2(-27,-43,54,54),false);
                sticker.DrawRect(new Rect2(-62,9,124,23), new Color("16191a"));
                using var name = new TextLine();
                float length = _displayFont.GetStringSize(caption, fontSize:16).X;
                int textSize = Math.Clamp((int)(16 * 116 / Math.Max(1f, length)), 12, 16);
                name.AddString(caption, _displayFont, textSize);
                name.Width = 118;
                name.Alignment = HorizontalAlignment.Center;
                name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
                name.Draw(sticker.GetCanvasItem(), new Vector2(-59, 20.5f - name.GetSize().Y / 2), Sheet);
                sticker.DrawString(_figureFont, new Vector2(-36,46), visit.Date.ToString("MM.yy", UiCulture), HorizontalAlignment.Center,72,14,Sheet);
                sticker.DrawSetTransform(Vector2.Zero);
            };
            sticker.Pressed += () => select(slot);
        }
    }

    private void VisitStub(Container parent, PassportEntry mark, Action action, string key, string link)
    {
        var stub = DocumentSurface(parent, "ticket", new Color("dfd0b6"), 1, 19, 14);
        stub.Name = key + "-stub";
        var game = _world.Fixtures.FirstOrDefault(f => f.Id == mark.FixtureId);
        bool clubMatch = game != null && game.Kind != FootballFixtureKind.NationalFriendly;
        if (clubMatch)
        {
            var host = _world.Clubs[game.HomeClubId];
            var visitor = _world.Clubs[game.AwayClubId];
            var strip = new Control { CustomMinimumSize = new Vector2(0, 12), MouseFilter = MouseFilterEnum.Ignore };
            stub.AddChild(strip);
            strip.Draw += () =>
            {
                var width = Math.Max(1f, strip.Size.X * .72f);
                DrawClubBinding(strip, host, new Rect2(0, 0, width - 2, 12));
                DrawClubBinding(strip, visitor, new Rect2(width + 2, 0, strip.Size.X - width - 2, 12));
            };
            strip.Resized += strip.QueueRedraw;
        }
        var row = Columns(stub, 12);
        var description = ColumnBody(row, 2.4f);
        var perforation = new Control { CustomMinimumSize = new Vector2(6, 0), MouseFilter = MouseFilterEnum.Ignore };
        row.AddChild(perforation);
        perforation.Draw += () =>
        {
            for (float y = 2; y < perforation.Size.Y; y += 10)
                perforation.DrawCircle(new Vector2(3, y), 1.8f, new Color("5f482d99"), true, -1, true);
        };
        perforation.Resized += perforation.QueueRedraw;
        var end = ColumnBody(row);
        var side = CareerUi(mark.Venue == MatchdayVenue.Away ? "away" : "home");
        BoldLabel(description, (side + "    /    " + MatchDate(mark.Date)).ToUpper(UiCulture), 18, Burgundy);
        Rule(description, Ink, 2);
        EditorialLabel(description, WorkshopMatch(mark.FixtureId, mark.Match), 29, Ink);
        OverviewLabel(description, mark.Ground + "   /   " + AtlasCityLabel(mark.City), 18, Ink);
        if (clubMatch)
        {
            var clubs = Columns(description, 10);
            ClubPrint(clubs, _world.Clubs[game.HomeClubId], 48);
            ClubPrint(clubs, _world.Clubs[game.AwayClubId], 48);
        }
        var mount = new CenterContainer { CustomMinimumSize = new Vector2(0, 80), MouseFilter = MouseFilterEnum.Ignore };
        end.AddChild(mount);
        var seal = new PanelContainer { Name = key + "-seal", MouseFilter = MouseFilterEnum.Ignore };
        var border = PaperStyle(Colors.Transparent, StampViolet, 14, 4);
        border.SetBorderWidthAll(3);
        border.SetCornerRadiusAll(mark.Venue == MatchdayVenue.Away ? 16 : 2);
        seal.AddThemeStyleboxOverride("panel", border);
        mount.AddChild(seal);
        var score = EditorialLabel(seal, mark.Score ?? "—", 38, StampViolet);
        score.AddThemeFontOverride("font", _figureFont);
        score.AutowrapMode = TextServer.AutowrapMode.Off;
        // Containers reset the transform of their immediate children during a sort.
        // Apply the impression after sizing and keep the dry impression in static mode.
        float angle = mark.Venue == MatchdayVenue.Away ? -.065f : .039f;
        void SetInk(float pressure)
        {
            seal.PivotOffset = seal.Size * .5f;
            seal.Rotation = angle * (1f + .7f * (1f - pressure));
            seal.Scale = Vector2.One * (1 + .21f * (1 - pressure));
            seal.SelfModulate = score.SelfModulate = new Color(1, 1, 1, .32f + .68f * pressure);
        }
        mount.SortChildren += () => SetInk(1);
        if (!PresentationSettingsDialog.ReducedMotion && seal.IsVisibleInTree())
        {
            var imprint = seal.CreateTween();
            imprint.TweenMethod(Callable.From<float>(SetInk), 0f, 1f, .16).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
        }
        OverviewLabel(end, BiographyText($"Group attendance  {mark.Party}", $"От группы  {mark.Party}"), 17, Ink);
        var tear = new Control { CustomMinimumSize = new Vector2(0,14), MouseFilter = MouseFilterEnum.Ignore };
        stub.AddChild(tear);
        tear.Draw += () =>
        {
            for (float x = 4; x < tear.Size.X; x += 14)
                tear.DrawCircle(new Vector2(x,7), 2.4f, new Color("735c427a"));
        };
        tear.Resized += tear.QueueRedraw;
        var open = SeasonLink(stub, link, key, action);
        open.SetMeta("fixture_id", mark.FixtureId.Value.ToString());
    }

    private VBoxContainer _contactsRecord;

    private void PrintContacts(RelationshipIcebergView view)
    {
        ClearChildren(_contactsRecord);
        if (view == null) return;
        var group = _world.Organizations[view.SubjectId];
        GroupColours(_contactsRecord, group, "contact-knit", TierName(view.Tier.Visible) + "   /   " + _world.Clubs[group.ClubId].Name);
        var o = view.Observations;
        var rows = Columns(_contactsRecord, 6);
        void Pair(string title, string a, int first, string b, int second)
        {
            var panel = DocumentSurface(rows, "document", Sheet, 1, 14, 9);
            BoldLabel(panel, title.ToUpper(UiCulture), 17, Burgundy);
            var ratio = new Control { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(0, 9) };
            panel.AddChild(ratio);
            ratio.Draw += () =>
            {
                float width = ratio.Size.X;
                ratio.DrawRect(new Rect2(0,0,width,9), RuleInk);
                if (first + second == 0) return;
                float good = width * first / (first + second);
                ratio.DrawRect(new Rect2(0,0,good,9), new Color("23594e"));
                ratio.DrawRect(new Rect2(good,0,width-good,9), Burgundy);
            };
            ratio.Resized += ratio.QueueRedraw;
            OverviewLabel(panel, $"{a}  {first}    /    {b}  {second}", 17, Ink);
        }
        Pair(BiographyText("Joint displays", "Совместные показы"), BiographyText("Accepted", "Принято"), o.Accepted, BiographyText("Declined", "Отклонено"), o.Declined);
        Pair(BiographyText("Questions", "Запросы"), BiographyText("Answered", "Ответы"), o.Answered, BiographyText("Unclear", "Без ясности"), o.Evaded);
        Pair(BiographyText("Obligations", "Обязательства"), BiographyText("Repaid", "Выполнено"), o.Repaid, BiographyText("Missed", "Пропуски"), o.Missed);
    }
}
