using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
using Terrace.Core;
using Terrace.Application;
using Terrace.Simulation;

public partial class MainScene
{
    private OrganizationId? _albumGroup;
    private FixtureId? _albumMark;
    private bool _albumAway;
    private ReadingDesk _collectionBook;

    private void OpenVisit(FixtureId id)
    {
        var group = GetSelectedOrganization();
        _albumAway = _albumAway && _albumGroup == group.Id && _world.Fixtures.Any(f =>
            f.Id == id && _world.SupporterVenueOf(group, f) == MatchdayVenue.Away);
        _albumGroup = group.Id;
        _albumMark = id;
        ShowWorkspace(Workspace.Museum);
        ReadPaper(_collectionBook, "visits");
    }

    // A translated caption is a reading of the original stamped venue.
    // Keep the search key and the dated name even after a stadium move.
    private string PrintedMatch(PassportEntry entry) =>
        _russian && _world.Fixtures.FirstOrDefault(game => game.Id == entry.FixtureId) is { } game
            ? FixtureLabel(game) : entry.Match;

    private string StampedGround(PassportEntry entry) =>
        PilotNames.Ground(entry.GroundId, entry.Ground).In(_russian);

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
        var fixtures = _world.Fixtures.ToDictionary(f => f.Id);
        var commitments = _world.Choreographies.Where(c => c.Outcome != null && c.Involves(group.Id))
            .GroupBy(c => c.FixtureId).ToDictionary(part => part.Key, part => part.First());
        var displays = commitments.ToDictionary(pair => pair.Key, pair => pair.Value.Outcome.Result);
        string LocalMatch(PassportEntry item) => _russian && fixtures.TryGetValue(item.FixtureId, out var f)
            ? FixtureLabel(f) : item.Match;
        var archive = new VisitArchive(passport.Entries, _world.Seasons, displays,
            v => LocalMatch(v) + " " + AtlasCityLabel(v.City) + " " + StampedGround(v),
            id => fixtures.GetValueOrDefault(id)?.Kind switch
            {
                FootballFixtureKind.InternationalClubFriendly => BiographyText("International friendly", "Международный товарищеский матч"),
                FootballFixtureKind.NationalFriendly => BiographyText("National friendly", "Товарищеский матч сборных"),
                _ => BiographyText("Outside league records", "Вне реестра лиги")
            });
        var byMatch = archive.Pages.ToDictionary(p => p.Visit.FixtureId);
        var club = _world.Clubs[group.ClubId];
        bool roomy = GetViewportRect().Size.Y >= 970;
        var tray = new MarginContainer();
        foreach (var side in new[] { "left", "right", "top", "bottom" })
            tray.AddThemeConstantOverride("margin_" + side, roomy ? 24 : 9);
        album.AddChild(tray);
        var jacket = new PanelContainer { Name = "album-cover" };
        var leather = PaperStyle(new Color("47302a"), new Color("715446"), 13, 11);
        leather.SetBorderWidthAll(2);
        leather.ShadowColor = new Color("00000092");
        leather.ShadowOffset = new Vector2(4, 8);
        leather.ShadowSize = 9;
        TerracePresentation.UseStyle(jacket, "panel", leather);
        tray.AddChild(jacket);
        var fabric = TerraceKitArt.Photo("material_cloth");
        jacket.Resized += jacket.QueueRedraw;
        jacket.Draw += () =>
        {
            var size = jacket.Size;
            if (fabric != null) jacket.DrawTextureRect(fabric, new Rect2(Vector2.Zero, size), false, new Color(1,1,1,.32f));
            foreach (float y in new[] { 6, size.Y - 6 })
                jacket.DrawDashedLine(new Vector2(5, y), new Vector2(size.X - 5, y), new Color("dbbb8982"), 1, 6);
        };
        var spread = Columns(jacket, 0);
        spread.Name = "album-spread";
        var index = DocumentSurface(spread, "document", Sheet, .92f, 26, 22);
        index.AddThemeConstantOverride("separation", roomy ? 17 : 10);
        var cover = Columns(index, 15);
        ClubPrint(cover, club, roomy ? 85 : 65);
        var imprint = ColumnBody(cover);
        var title = EditorialLabel(imprint, BiographyText("Match album", "Альбом матчей"), roomy ? 41 : 33, Ink);
        title.AddThemeFontOverride("font", _editorialFont);
        BoldLabel(imprint, OrganizationName(group.Id), 19, Burgundy);
        var edging = new Control { Name = "album-knit", CustomMinimumSize = new Vector2(0, 9), MouseFilter = MouseFilterEnum.Ignore };
        index.AddChild(edging);
        edging.Resized += edging.QueueRedraw;
        edging.Draw += () => DrawClubBinding(edging, club, new Rect2(Vector2.Zero, edging.Size));
        var totals = Columns(index, 8);
        foreach (var (key, count) in new[] {
            (BiographyText("Home", "Дома"), passport.HomeMatches),
            (BiographyText("Away", "Выезды"), passport.AwayMatches),
            (BiographyText("Grounds", "Стадионы"), passport.Grounds.Count) })
        {
            var field = ColumnBody(totals);
            field.AddThemeConstantOverride("separation", 0);
            var figure = BoldLabel(field, count.ToString("00", UiCulture), roomy ? 41 : 31, Ink);
            figure.AddThemeFontOverride("font", _figureFont);
            OverviewLabel(field, key, 18, MutedInk);
        }
        Rule(index, RuleInk, 1);
        var actions = Columns(index, 8);
        var chapter = BoldLabel(actions, "", 21, Ink);
        chapter.Name = "album-month";
        chapter.VerticalAlignment = VerticalAlignment.Center;
        chapter.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var choice = new CheckButton { Name = "album-away", Text = BiographyText("Away only", "Только выезды"),
            SizeFlagsVertical = SizeFlags.ShrinkCenter, ButtonPressed = _albumAway };
        actions.AddChild(choice);
        var openIndex = RosterSwitch(index, "album-find", BiographyText("Find a ticket", "Найти билет"), true);
        openIndex.Visible = archive.Pages.Count > 1;
        var filters = new VBoxContainer { Name = "album-filters", Visible = false };
        index.AddChild(filters);
        var words = new LineEdit { Name = "album-query", ClearButtonEnabled = true, MaxLength = 100,
            PlaceholderText = BiographyText("Club, city, score…", "Клуб, город, счёт…"),
            CustomMinimumSize = new Vector2(0,44) };
        words.AccessibilityName = words.PlaceholderText;
        filters.AddChild(words);
        var years = Columns(filters, 4);
        OptionButton Filter(Container box, string name, string label, System.Collections.Generic.IEnumerable<string> options)
        {
            var control = StudyOptions(box, "album-" + name, label, options.Where(s => !string.IsNullOrEmpty(s))
                .Distinct().Prepend(label).ToArray());
            control.ClipText = true;
            control.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            return control;
        }
        var year = Filter(years, "year", BiographyText("All years","Все годы"),
            archive.Pages.Select(p => p.Visit.Date.Year.ToString()));
        var season = Filter(years, "season", BiographyText("Season","Сезон"), archive.Pages.Select(p => p.Season?.DisplayName));
        var fields = Columns(filters, 4);
        var cup = Filter(fields, "competition", BiographyText("Competition","Турнир"), archive.Pages.Select(p => p.Competition));
        var venues = archive.Pages.Select(p => p.Visit).Where(p => !string.IsNullOrEmpty(p.Ground))
            .DistinctBy(p => p.Ground).ToArray();
        var venue = Filter(fields,"venue",BiographyText("Ground","Стадион"),venues.Select(p => p.Ground));
        for (var i = 0; i < venues.Length; i++)
        {
            venue.SetItemMetadata(i + 1, venues[i].Ground);
            venue.SetItemText(i + 1, StampedGround(venues[i]));
        }
        var events = Columns(filters,4);
        var history = Filter(events,"event",BiographyText("All visits","Все визиты"),
            new [] { BiographyText("Home only","Только дома"), BiographyText("First visits","Первые визиты"),
                BiographyText("Display records","Итоги показов") });
        void Reset()
        {
            foreach (var filter in new[]{year,season,cup,venue,history}) filter.Select(0);
            words.Text = "";
            choice.SetPressedNoSignal(false);
            _albumAway = false;
            Populate();
        }
        var tabs = Columns(index, 5);
        tabs.Name = "album-chapters";
        var list = NewList(50);
        list.Name = "album-index";
        list.FocusMode = FocusModeEnum.All;
        list.AccessibilityName = BiographyText("Match tickets, newest first", "Билеты от новых к старым");
        list.AccessibilityDescription = list.TooltipText = BiographyText("Home opens the newest ticket. End opens the oldest.",
            "Home открывает последний билет. End открывает самый ранний.");
        list.AddThemeFontOverride("font", BoldFont);
        list.AddThemeFontSizeOverride("font_size", roomy ? 22 : 19);
        list.AddThemeConstantOverride("v_separation", 10);
        list.AddThemeColorOverride("font_color", Ink);
        list.AddThemeColorOverride("font_hovered_color", Burgundy);
        list.AddThemeColorOverride("font_selected_color", Sheet);
        TerracePresentation.UseStyle(list, "panel", TerraceDesign.WayfindingStyle(new Color("fbf6df45"), RuleInk, 0, 1, 6, 6));
        TerracePresentation.UseStyle(list, "hovered", TerraceDesign.WayfindingStyle(new Color("f6ead1"), Burgundy, 4, 0, 6, 3));
        foreach (var state in new[] { "selected", "selected_focus" })
            TerracePresentation.UseStyle(list, state, TerraceDesign.WayfindingStyle(new Color("313532"), Burgundy, 5, 0, 6, 3));
        index.AddChild(list);
        var stickers = ColumnBody(index);
        stickers.Name = "album-stickers";
        AlbumBinding(spread);
        var leaf = DocumentSurface(spread, "panel_dark", TerraceDesign.Panel, 2.15f, 29, 21);
        leaf.AddThemeConstantOverride("separation", roomy ? 18 : 14);
        var entries = Array.Empty<PassportEntry>();
        var months = Array.Empty<int>();
        void Jump(int slot)
        {
            list.Select(slot);
            list.EnsureCurrentIsVisible();
            Select(slot);
            PresentationAudio.Play(PresentationAudio.Cue.Stamp);
        }
        void Select(int slot)
        {
            bool restoreTab = GetViewport().GuiGetFocusOwner()?.GetParent() == tabs;
            ClearChildren(leaf);
            ClearChildren(tabs);
            tabs.Visible = months.Length > 1;
            if (slot < 0 || slot >= entries.Length)
            {
                chapter.Text = BiographyText("No tickets", "Нет билетов");
                if (Filtered())
                {
                    BoldLabel(leaf, BiographyText("No matching tickets", "Таких билетов нет"), 26, TerraceDesign.Text);
                    SeasonLink(leaf, BiographyText("Show all visits", "Все посещения"), "album-clear-search", Reset);
                }
                else EmptyAlbumLeaf(leaf, group);
                return;
            }
            var visit = entries[slot];
            _albumMark = visit.FixtureId;
            chapter.Text = visit.Date.ToString("MMMM yyyy", UiCulture).ToUpper(UiCulture);
            if (tabs.Visible)
            {
                var current = Array.FindLastIndex(months, row => row <= slot);
                var start = Math.Clamp(current - 1, 0, Math.Max(0, months.Length - 3));
                foreach (int row in months.Skip(start).Take(3))
                {
                    var date = entries[row].Date;
                    var tab = RoomLink(tabs, date.ToString("MMM yy", UiCulture).ToUpper(UiCulture), () => Jump(row), false);
                    tab.Name = $"album-month-{date:yyyy-MM}";
                    tab.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                    tab.ToggleMode = true;
                    tab.SetPressedNoSignal(months[current] == row);
                    StyleIndexEntry(tab);
                    tab.AddThemeFontSizeOverride("font_size", 17);
                    if (restoreTab && months[current] == row) tab.GrabFocus();
                }
            }
            var record = byMatch[visit.FixtureId];
            var ordinal = record.NumberHere;
            var returnLine = ordinal <= 1 ? BiographyText("First visit", "Первое посещение")
                : BiographyText($"Visit {ordinal} · first here {MatchDate(record.FirstHere)}",
                    $"Визит № {ordinal} · впервые здесь {MatchDate(record.FirstHere)}");
            AlbumDateline(leaf, visit.Date, AtlasCityLabel(visit.City), StampedGround(visit));
            var mounts = Columns(leaf, 23);
            var location = fixtures.GetValueOrDefault(visit.FixtureId);
            // Keep the address printed at the time, including pre-move tickets.
            var site = visit.GroundId ?? (location?.Date == visit.Date ? _world.GroundIdOf(location) : null);
            var view = StandSectionProof.ForFixture(site?.Value);
            var transport = _simulator.MatchdayPlanFor(group.Id, visit.FixtureId);
            var terms = commitments.GetValueOrDefault(visit.FixtureId)?.Design;
            bool flags = terms != null && _world.StandDesigns.FirstOrDefault(d => d.Id == terms.DesignId)
                ?.Revisions.FirstOrDefault(r => r.Number == terms.Revision)
                ?.Layers.Any(layer => !layer.Hidden && layer.Kind == DesignElementKind.Flags) == true;
            var picture = HistoricalPrint.ForTicket(record, location, transport, view != null, flags);
            var print = AlbumPrint(mounts, visit.Venue == MatchdayVenue.Away, picture, view);
            print.SetMeta("print_key",record.Print);
            print.SetMeta("venue_id", site?.Value.ToString() ?? "");
            print.SetMeta("fixture_id", visit.FixtureId.Value.ToString());
            var caption = EditorialLabel(print, returnLine, 20, Ink);
            caption.Name = "album-return";
            caption.HorizontalAlignment = HorizontalAlignment.Center;
            PrintFiledDesign(print, _simulator.ChoreographyFor(group.Id, visit.FixtureId), "album-design");
            var ticket = ColumnBody(mounts, 1);
            ticket.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            VisitStub(ticket, visit, () => OpenMatchday(visit.FixtureId), "album-open-match", Ui("nav-matchday"));
            PortMasthead(ticket,_world.PortOn(location),"album-issuer",false,dark:true);
            if (_simulator.ChoreographyFor(group.Id, visit.FixtureId) is { Edition: { } edition } paid)
            {
                var impression = BoldLabel(ticket, EditionName(edition.Programme) + "   /   " + ProgrammeStatus(paid), 17, Ink);
                impression.Name = "album-edition";
                impression.SetMeta("revision", paid.Design?.Revision ?? 0);
                impression.SetMeta("stand_payment", edition.Payment.ToString("N"));
            }
            var raised = EndAtmosphere.ClothAt(_world.Banners,group.Id,visit.FixtureId,true);
            if (raised.Count > 0) OverviewLabel(ticket, BiographyText("On the rail  ·  ","На ограде  ·  ") +
                string.Join("  /  ",raised.Select(b => b.Slogan)),18,TerraceDesign.Text).Name = "album-banners";
            var party = _world.PassportStamps.Where(s => s.OrganizationId == group.Id && s.FixtureId == visit.FixtureId)
                .Select(s => s.CharacterId).Distinct().Select(CharacterName).ToArray();
            if (party.Length > 0)
            {
                Rule(leaf, new Color("a99a78"), 1);
                var line = Columns(leaf);
                var label = BoldLabel(line, BiographyText("On the stand", "На трибуне"), 19, new Color("e6c490"));
                label.AutowrapMode = TextServer.AutowrapMode.Off;
                const int preview = 3;
                var firstNames = string.Join("  ·  ", party.Take(preview));
                var names = OverviewLabel(line, firstNames, 20, Sheet);
                names.Name = "album-attendees";
                names.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                if (party.Length > preview)
                {
                    var all = BiographyText($"All {party.Length} supporters", $"Весь состав ({party.Length})");
                    var more = RosterSwitch(line, "album-roster", all, false);
                    more.Toggled += opened => names.Text = opened ? string.Join("  ·  ", party) : firstNames;
                }
            }
        }
        string Value(OptionButton option) => option.Selected <= 0 ? null : option.GetItemText(option.Selected);
        bool Filtered() => year.Selected > 0 || season.Selected > 0 || cup.Selected > 0 || history.Selected > 0
            || venue.Selected > 0 || !string.IsNullOrWhiteSpace(words.Text);
        void Populate()
        {
            entries = archive.Find(int.TryParse(Value(year),out var n) ? n : null, Value(season), Value(cup),
                venue.Selected <= 0 ? null : venue.GetItemMetadata(venue.Selected).AsString(),
                _albumAway ? MatchdayVenue.Away : history.Selected == 1 ? MatchdayVenue.Home : null,
                history.Selected == 2, history.Selected == 3, words.Text).Select(p => p.Visit).ToArray();
            openIndex.Text = BiographyText($"Find a ticket   ·   {entries.Length} / {archive.Pages.Count}",
                $"Найти билет   ·   {entries.Length} / {archive.Pages.Count}") + (Filtered() ? "  ●" : "");
            months = Enumerable.Range(0, entries.Length).DistinctBy(i => (entries[i].Date.Year, entries[i].Date.Month)).ToArray();
            list.Clear();
            ClearChildren(stickers);
            VisitStickers(stickers, entries, Jump);
            list.Visible = entries.Length != 0;
            list.CustomMinimumSize = new Vector2(0, 14 + Math.Clamp(entries.Length, 1, 5) * (roomy ? 46 : 40));
            foreach (var item in entries)
            {
                int row = list.AddItem($" {item.Date:dd.MM.yy}     {item.Score}     {AtlasCityLabel(item.City)}");
                list.SetItemTooltip(row, LocalMatch(item) + "   /   " + StampedGround(item));
            }
            int selected = Math.Max(0, Array.FindIndex(entries, e => e.FixtureId == _albumMark));
            if (list.Visible)
            {
                list.Select(selected);
                list.EnsureCurrentIsVisible();
            }
            Select(selected);
        }
        list.GuiInput += input =>
        {
            if (input is not InputEventKey { Pressed: true, Echo: false } key || key.AltPressed || key.MetaPressed
                || key.CtrlPressed || entries.Length == 0 || key.Keycode is not (Key.Home or Key.End)) return;
            list.AcceptEvent();
            Jump(key.Keycode == Key.Home ? 0 : entries.Length - 1);
        };
        list.ItemSelected += row => { PresentationAudio.Play(PresentationAudio.Cue.Stamp); Select((int)row); };
        AddButton(events, BiographyText("Reset","Сбросить"), Reset).Name = "album-reset";
        openIndex.Toggled += expanded =>
        {
            filters.Visible = expanded;
            if (expanded) words.GrabFocus();
        };
        words.TextChanged += _ => Populate();
        foreach (var filter in new[] {year,season,cup,venue,history})
            filter.ItemSelected += _ =>
            {
                filter.TooltipText = filter.GetItemText(filter.Selected);
                if (filter == history && history.Selected == 1)
                {
                    choice.SetPressedNoSignal(false);
                    _albumAway = false;
                }
                Populate();
            };
        choice.Toggled += away =>
        {
            _albumAway = away;
            if (away && history.Selected == 1) history.Select(0);
            Populate();
        };
        Populate();
    }

    private static void AlbumBinding(Container parent)
    {
        var sewing = new Control { Name = "album-spine", CustomMinimumSize = new Vector2(39, 0), MouseFilter = MouseFilterEnum.Ignore };
        parent.AddChild(sewing);
        var cloth = TerraceKitArt.Photo("material_cloth");
        sewing.Resized += sewing.QueueRedraw;
        sewing.Draw += () =>
        {
            var h = sewing.Size.Y;
            if (h < 1) return;
            sewing.DrawRect(new Rect2(0, 0, 39, h), new Color("512425"));
            if (cloth != null) sewing.DrawTextureRect(cloth, new Rect2(0, 0, 39, h), false, new Color(1,1,1,.28f));
            foreach (var x in new[] { 4, 33 })
                sewing.DrawDashedLine(new Vector2(x, 0), new Vector2(x, h), new Color("dbc390a6"), 1, 5);
            sewing.DrawRect(new Rect2(17, 0, 5, h), new Color("110e1077"));
            int threads = Math.Max(2, (int)h / 74);
            for (int i = 0; i < threads; i++)
            {
                float y = (i + .5f) * h / threads;
                var a = new Vector2(-10, y);
                var b = new Vector2(49, y + 2);
                foreach (var end in new[] { a, b })
                    sewing.DrawCircle(end, 5, new Color("201b18"), true, -1, true);
                sewing.DrawLine(a, b, new Color("1e120c"), 6, true);
                sewing.DrawLine(a - Vector2.Down, b - Vector2.Down, new Color("d8c49c"), 3, true);
            }
        };
        sewing.ZIndex = 1;
    }

    private void AlbumDateline(Container page, DateOnly date, string city, string ground)
    {
        var header = Columns(page, 16);
        var day = BoldLabel(header, date.Day.ToString("00", UiCulture), 54, new Color("edca8d"));
        day.AddThemeFontOverride("font", _figureFont);
        day.AutowrapMode = TextServer.AutowrapMode.Off;
        var month = EditorialLabel(header, date.ToString("MMMM\nyyyy", UiCulture).ToUpper(UiCulture), 21, Sheet);
        month.AutowrapMode = TextServer.AutowrapMode.Off;
        month.VerticalAlignment = VerticalAlignment.Center;
        var caption = ColumnBody(header);
        caption.AddThemeConstantOverride("separation", 0);
        var title = BoldLabel(caption, city.ToUpper(UiCulture), 35, Sheet);
        title.AddThemeFontOverride("font", _displayFont);
        title.HorizontalAlignment = HorizontalAlignment.Right;
        OverviewLabel(caption, ground, 18, Sheet).HorizontalAlignment = HorizontalAlignment.Right;
        Rule(page, new Color("aa9b78"), 1);
    }

    // One source, however many crops we take of it. Missing art is an
    // illustration cut in ink, never an unrelated photograph from another room.
    private static string PrintSource(PrintSubject subject, StandSectionProof.Sightline view) => subject switch
    {
        PrintSubject.Celebration or PrintSubject.AfterWhistle => "ref01",
        PrintSubject.Meeting => "meeting-room",
        PrintSubject.Workshop => "print-workshop",
        PrintSubject.Threshold => "workshop-threshold",
        PrintSubject.Gallery => "gallery",
        PrintSubject.HomeEnd => "ref02",
        PrintSubject.Terrace => "ref13",
        PrintSubject.Flags or PrintSubject.Coach => "ref16",
        PrintSubject.Ground => view?.Key ?? "",
        PrintSubject.Turnstiles => "world_ground_gate",
        PrintSubject.Station => "world_station_hall",
        PrintSubject.Platform => "world_station_platform",
        _ => ""
    };

    private string PrintCredit(string key)
    {
        var credit = BiographyText("Art library · ", "Библиотека иллюстраций · ") + key;
        return credit + (key == "modern-arena"
            ? BiographyText(" · shared stand illustration", " · общий вид для нескольких арен")
            : BiographyText(" · artist’s illustration", " · художественный образ"));
    }

    private static Texture2D ArchivePhotograph(HistoricalPrint choice, StandSectionProof.Sightline view = null)
    {
        var key = PrintSource(choice.Subject, view);
        var image = choice.Subject switch
        {
            PrintSubject.Celebration => TerraceKitArt.Crop(key, new Rect2(876, 173, 292, 179)),
            PrintSubject.AfterWhistle => TerraceKitArt.Crop(key, new Rect2(1236, 757, 432, 181)),
            PrintSubject.Meeting => PhaseSixArt.Environment(key),
            PrintSubject.Workshop => PhaseSixArt.Environment(key),
            PrintSubject.Threshold => PhaseSixArt.Environment(key),
            PrintSubject.Gallery => PhaseSixArt.Environment(key),
            PrintSubject.HomeEnd => TerraceKitArt.Crop(key, new Rect2(565, 8, 692, 736)),
            PrintSubject.Terrace => TerraceKitArt.Crop(key, new Rect2(496, 180, 839, 341)),
            PrintSubject.Flags => TerraceKitArt.Crop(key, new Rect2(274, 204, 322, 426)),
            PrintSubject.Ground => StandSectionProof.GroundPhoto(view),
            PrintSubject.Turnstiles => TerraceKitArt.Photo(key),
            PrintSubject.Station => TerraceKitArt.Photo(key),
            PrintSubject.Platform => TerraceKitArt.Photo(key),
            PrintSubject.Coach => CoachPrint(),
            _ => null
        };
        // Retain full resolution for the little coach plate. For a photograph
        // cropped from a larger source stay inside its approved image bounds.
        if (image is null || choice.Frame == 0) return image;
        var source = image as AtlasTexture;
        var area = source?.Region ?? new Rect2(Vector2.Zero, image.GetSize());
        if (image.GetWidth() < 450)
        {
            // These three 378×250 plates already lose their outer edges at
            // album aspect. Pan across the full height without zooming in.
            if (area.Size != new Vector2(378, 250) || choice.Subject is not
                (PrintSubject.Turnstiles or PrintSubject.Station or PrintSubject.Platform)) return image;
            int edge = choice.Frame % 3;
            if (edge == 0) return image;
            var crop = new Rect2(area.Position + new Vector2(edge == 1 ? 0 : 58, 0), new Vector2(320, 250));
            return new AtlasTexture { Atlas = source?.Atlas ?? image, Region = crop, FilterClip = true };
        }
        var size = area.Size * (choice.Frame switch { 2 => .72f, 4 or 5 => .65f, _ => .79f });
        var anchor = choice.Frame switch
        {
            4 => new Vector2(.27f, .05f),
            5 => new Vector2(.73f, .95f),
            _ => new Vector2((choice.Frame - 1) * .5f, .45f)
        };
        var offset = (area.Size - size) * anchor;
        return new AtlasTexture { Atlas = source?.Atlas ?? image, Region = new Rect2(area.Position + offset, size), FilterClip = true };
    }

    private VBoxContainer AlbumPrint(Container page, bool travel, HistoricalPrint? filed = null,
        StandSectionProof.Sightline view = null)
    {
        var mount = ColumnBody(page, 1.12f);
        var frame = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        var border = PaperStyle(new Color("f3eddc"), new Color("e5d7b6"), 12, 12);
        border.ShadowColor = new Color("00000088");
        border.ShadowOffset = new Vector2(2, 4);
        border.ShadowSize = 4;
        TerracePresentation.UseStyle(frame, "panel", border);
        mount.AddChild(frame);
        var print = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        frame.AddChild(print);
        var choice = filed ?? new HistoricalPrint(travel ? PrintSubject.Turnstiles : PrintSubject.Terrace, 0);
        var photograph = ArchivePhotograph(choice, view);
        var printHeight = GetViewportRect().Size.Y >= 970 ? filed is null ? 345 : 450 : 291;
        var plate = new TextureRect { Name = "album-photo", Texture = photograph, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, CustomMinimumSize = new Vector2(0, printHeight),
            SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        plate.SetMeta("archive_subject", choice.Subject.ToString());
        plate.SetMeta("archive_frame", choice.Frame);
        print.AddChild(plate);
        bool cut = photograph == null;
        var sourceKey = PrintSource(choice.Subject, view);
        var source = cut ? BiographyText("Linocut · illustration", "Гравюра · иллюстрация")
            : choice.Subject == PrintSubject.Ground ? BiographyText("Stand study", "Иллюстрация трибуны")
            : BiographyText("Illustration", "Иллюстрация");
        plate.SetMeta("source_key", cut ? "linocut" : sourceKey);
        plate.SetMeta("fallback", cut);
        if (cut)
        {
            var key = choice.Subject == PrintSubject.Coach ? "coach" : sourceKey;
            plate.ClipContents = true;
            plate.Draw += () => DrawWorldLinocut(plate, key);
            plate.Resized += plate.QueueRedraw;
        }
        plate.AccessibilityName = source;
        var stamp = new Label { Name = "album-credit", Text = source, MouseFilter = MouseFilterEnum.Pass };
        stamp.TooltipText = cut
            ? BiographyText("Printed in game. No original photograph.", "Игровая гравюра. Исходного снимка нет.")
            : PrintCredit(sourceKey);
        plate.AccessibilityDescription = stamp.TooltipText;
        plate.AddChild(stamp);
        stamp.AddThemeFontSizeOverride("font_size", 16);
        stamp.AddThemeColorOverride("font_color", Sheet);
        TerracePresentation.UseStyle(stamp,"normal",TerraceDesign.FlatStyle(new Color("131817dc"),Colors.Transparent,5,2));
        stamp.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft,LayoutPresetMode.Minsize,8);
        var corners = new Control { MouseFilter = MouseFilterEnum.Ignore };
        plate.AddChild(corners);
        corners.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        corners.Resized += corners.QueueRedraw;
        corners.Draw += () =>
        {
            var w = corners.Size.X;
            foreach (var (x, angle) in new[] { (35f, -.52f), (w - 35, .57f) })
            {
                corners.DrawSetTransform(new Vector2(x, 8), angle);
                corners.DrawRect(new Rect2(-57, -13, 114, 26), new Color("dac89dcb"));
                corners.DrawLine(new Vector2(-56, -11), new Vector2(56, -11), new Color("fff7db66"), 2);
            }
            corners.DrawSetTransform(Vector2.Zero);
        };
        return print;
    }

    private void EmptyAlbumLeaf(Container page, Organization group)
    {
        var upcoming = _simulator.UpcomingMatchdays(group.Id).Where(game =>
            !_albumAway || _simulator.MatchdayVenueFor(group.Id, game.Id) == MatchdayVenue.Away).Take(3).ToArray();
        var title = EditorialLabel(page, _albumAway ? BiographyText("First away trip", "Первый выезд")
            : BiographyText("Your first match", "Первый матч группы"), 36, Sheet);
        title.Name = "album-first-ground";
        Rule(page, new Color("aa9b78"), 1);
        var row = Columns(page, 21);
        var photo = AlbumPrint(row, _albumAway);
        EditorialLabel(photo, BiographyText("Before kick-off", "До стартового свистка"), 20, Ink).HorizontalAlignment = HorizontalAlignment.Center;
        var programme = ColumnBody(row);
        BoldLabel(programme, BiographyText("Upcoming fixtures", "Ближайшие матчи"), 23, new Color("eacb97"));
        foreach (var game in upcoming)
        {
            Rule(programme, new Color("827664"), 1);
            var venue = _world.VenueOf(game);
            OverviewLabel(programme, MatchDate(game.Date) + "   /   " + AtlasCityLabel(venue.City), 18, Sheet);
            var open = SeasonLink(programme, FixtureLabel(game), "album-plan-" + game.Id.Value, () => OpenMatchday(game.Id));
            open.Alignment = HorizontalAlignment.Left;
        }
        if (upcoming.Length == 0)
            OverviewLabel(programme, BiographyText("No fixtures scheduled.", "Матчи пока не назначены."), 19, Sheet);
        Rule(page, new Color("aa9b78"), 1);
        OverviewLabel(page, BiographyText("A visit is filed when someone from the group attends.",
            "Запись появится, когда кто-нибудь из группы побывает на матче."), 20, Sheet);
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
        var grounds = entries.Select((entry, slot) => (entry, slot)).GroupBy(pair => pair.entry.Site)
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
                TooltipText = caption + "   /   " + StampedGround(visit) + "   /   " + MatchDate(visit.Date) };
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
        bool wide = key == "album-open-match" && GetViewportRect().Size.Y >= 970;
        var stub = DocumentSurface(parent, "ticket", new Color("dfd0b6"), 1, 16, 13);
        stub.Name = key + "-stub";
        // The original ticket already has its own vertical perforation.
        if (TerraceKitArt.Photo("ticket") != null) stub.GetParent().GetNode<Control>("paper-grain").Hide();
        stub.AddThemeConstantOverride("separation", wide ? 11 : 6);
        var game = _world.Fixtures.FirstOrDefault(f => f.Id == mark.FixtureId);
        bool clubMatch = game != null && game.Kind != FootballFixtureKind.NationalFriendly;
        // The printed tear runs through the final quarter of the stock.
        // Set the type on the main leaf and keep the serial on the counterfoil.
        var band = Columns(stub, 20);
        var banner = Columns(band, 10);
        banner.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        banner.SizeFlagsStretchRatio = 2.64f;
        var side = CareerUi(mark.Venue == MatchdayVenue.Away ? "away" : "home");
        var heading = BoldLabel(banner, side.ToUpper(UiCulture), wide ? 27 : 21, Burgundy);
        heading.AddThemeFontOverride("font", _displayFont);
        heading.AutowrapMode = TextServer.AutowrapMode.Off;
        var date = BoldLabel(banner, mark.Date.ToString("dd.MM.yyyy", UiCulture), wide ? 25 : 19, Ink);
        date.AddThemeFontOverride("font", _figureFont);
        date.AutowrapMode = TextServer.AutowrapMode.Off;
        date.VerticalAlignment = VerticalAlignment.Center;
        date.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        if (_simulator.SeasonRoundOf(mark.FixtureId) is { } place)
        {
            var serial = BoldLabel(band, BiographyText("RND", "ТУР") + $" {place.Round:00}", wide ? 20 : 16, MutedInk);
            serial.Name = key + "-edition";
            serial.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            serial.HorizontalAlignment = HorizontalAlignment.Right;
            serial.AddThemeFontOverride("font", _figureFont);
            serial.AutowrapMode = TextServer.AutowrapMode.Off;
            serial.VerticalAlignment = VerticalAlignment.Center;
            serial.TooltipText = CompetitionLabel(place.Season);
        }
        var strip = new Control { CustomMinimumSize = new Vector2(0, 9), MouseFilter = MouseFilterEnum.Ignore };
        stub.AddChild(strip);
        strip.Draw += () =>
        {
            if (!clubMatch) { strip.DrawRect(new Rect2(Vector2.Zero, strip.Size), Burgundy); return; }
            var half = strip.Size.X * .5f;
            DrawClubBinding(strip, _world.Clubs[game.HomeClubId], new Rect2(0, 0, half - 2, 9));
            DrawClubBinding(strip, _world.Clubs[game.AwayClubId], new Rect2(half + 2, 0, half - 2, 9));
        };
        strip.Resized += strip.QueueRedraw;
        var row = Columns(stub, 22);
        var description = ColumnBody(row, 2.64f);
        description.Name = key + "-leaf";
        if (clubMatch)
        {
            foreach (var team in new[] { _world.Clubs[game.HomeClubId], _world.Clubs[game.AwayClubId] })
            {
                var club = Columns(description, 10);
                ClubPrint(club, team, wide ? 58 : 46);
                var name = BoldLabel(club, ClubTableName(team.Id), wide ? 31 : 25, Ink);
                name.Name = team.Id == game.HomeClubId ? key + "-home" : key + "-visitor";
                name.TooltipText = name.AccessibilityName = name.Text;
                name.MouseFilter = MouseFilterEnum.Pass;
                name.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                name.AddThemeFontOverride("font", _displayFont);
                name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                name.VerticalAlignment = VerticalAlignment.Center;
            }
        }
        else EditorialLabel(description, WorkshopMatch(mark.FixtureId, mark.Match), 24, Ink);
        Rule(description, RuleInk, 1);
        var venueLine = OverviewLabel(description, StampedGround(mark) + "\n" + AtlasCityLabel(mark.City),
            wide ? 21 : 18, Ink);
        venueLine.Name = key + "-venue";
        venueLine.TooltipText = venueLine.AccessibilityName = venueLine.Text;
        venueLine.MouseFilter = MouseFilterEnum.Pass;
        venueLine.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        BoldLabel(description, BiographyText($"Group attendance  {mark.Party}", $"От группы  {mark.Party}"), wide ? 20 : 17, Burgundy);
        var end = ColumnBody(row, 1);
        end.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        var mount = new CenterContainer { CustomMinimumSize = new Vector2(0, 80), MouseFilter = MouseFilterEnum.Ignore };
        end.AddChild(mount);
        var seal = new PanelContainer { Name = key + "-seal", MouseFilter = MouseFilterEnum.Ignore };
        var border = PaperStyle(Colors.Transparent, StampViolet, wide ? 7 : 4, 4);
        border.SetBorderWidthAll(3);
        border.SetCornerRadiusAll(mark.Venue == MatchdayVenue.Away ? 16 : 2);
        seal.AddThemeStyleboxOverride("panel", border);
        mount.AddChild(seal);
        var score = EditorialLabel(seal, mark.Score ?? "—", wide ? 39 : 30, StampViolet);
        score.AddThemeFontOverride("font", _figureFont);
        var full = wide ? 39 : 30;
        var width = _figureFont.GetStringSize(score.Text, HorizontalAlignment.Left, -1, full).X;
        if (width > (wide ? 85 : 63))
            score.AddThemeFontSizeOverride("font_size", Math.Max(17, (int)(full * (wide ? 85 : 63) / width)));
        score.AutowrapMode = TextServer.AutowrapMode.Off;
        // Containers reset the transform of their immediate children during a sort.
        // Apply the impression after sizing and keep the dry impression in static mode.
        float angle = mark.Venue == MatchdayVenue.Away ? -.065f : .039f;
        void SetInk(float pressure)
        {
            seal.PivotOffset = seal.Size * .5f;
            seal.Rotation = angle * (1f + .7f * (1f - pressure));
            // Grow into the reserved footprint. Overshoot would cross the perforation at 720p.
            seal.Scale = Vector2.One * (.88f + .12f * pressure);
            seal.SelfModulate = score.SelfModulate = new Color(1, 1, 1, .32f + .68f * pressure);
        }
        mount.SortChildren += () => SetInk(1);
        if (!PresentationSettingsDialog.ReducedMotion && seal.IsVisibleInTree())
        {
            var imprint = seal.CreateTween();
            imprint.TweenMethod(Callable.From<float>(SetInk), 0f, 1f, .16).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
        }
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
        GroupColours(_contactsRecord, group, "contact-knit", TierName(view.Tier.Visible) + "   /   " + ClubTableName(group.ClubId));
        var dates=Terrace.Application.ContactKnowledge.ContactDates(GetSelectedOrganization().Id,view);
        var contact=dates.Length switch
        {
            0=>BiographyText("No meetings or shared work on record","Подтверждённых встреч и совместных дел пока нет"),
            1=>BiographyText("First recorded contact · ","Первый подтверждённый контакт · ")+MatchDate(dates[0]),
            _=>BiographyText("Days of direct contact · ","Дней совместной работы и встреч · ")+dates.Length+
                "   /   "+MatchDate(dates[0])+" — "+MatchDate(dates[^1])
        };
        var dated=OverviewLabel(_contactsRecord,contact,17,Ink);
        dated.Name="contact-dates";
        dated.SetMeta("days",dates.Length);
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
