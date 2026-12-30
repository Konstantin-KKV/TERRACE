using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

/// <summary>
/// G-001a pilot atlas at the top of World &amp; calendar. Only cities with geometry in <c>PilotAtlasData</c> and a matching
/// domestic <see cref="WorldCity"/> (or, for older saves without venue links, a club recorded in that exact city) are plotted.
/// Fixtures outside the mapped cities remain in the calendar. The inspector reads the live <see cref="WorldState"/>.
/// </summary>
public partial class MainScene
{
    private sealed record AtlasCity(string Name, HashSet<CityId> Ids, Vector2 Point);

    private VBoxContainer _atlasRoot = null!;
    private PilotAtlasView _atlasView = null!;
    private VBoxContainer _atlasPlot;
    private HBoxContainer _atlasByline;
    private VBoxContainer _atlasSide;
    private VBoxContainer _atlasDepartures;
    private Label _atlasCityTitle = null!;
    private Button _atlasCityLife;
    private Label _atlasHomeMark = null!;
    private VBoxContainer _atlasFacts = null!;
    private VBoxContainer _atlasTrips = null!;
    private Label _atlasFactTitle;
    private const int AtlasTripLimit = 5;
    private const int PlacePageSize = 6;
    private int _atlasPage;
    private string _atlasQuery = "";
    private Button _atlasReturn;
    private (string Query, int Page, string City)? _atlasPrevious;
    private WeakReference<WorldState> _atlasSearchWorld;
    private OrganizationId? _atlasSearchOwner;
    private Label _atlasRegistration;
    private Label _atlasFixtureDate = null!;
    private Label _atlasFixturePlace = null!;
    private ClubId? _atlasClubFilter;
    private PanelContainer _atlasNextTicket = null!;

    private void KeepDistinctNextMatch()
    {
        if (_atlasNextTicket==null) return;
        _atlasNextTicket.Visible=_atlasLayer is not (AtlasLayer.Groups or AtlasLayer.Clubs) || _atlasFixtureId==null ||
            _seasonDeskLead==null || _seasonDeskLead.GetMeta("fixture_id","").AsString()!=_atlasFixtureId.Value.Value.ToString();
    }
    private VBoxContainer _atlasLeagueColumn = null!;
    private VBoxContainer _awayTicketDock = null!;
    private VBoxContainer _fixturePrintDock = null!;
    private Label _atlasFixtureTitle = null!;
    private Label _atlasFixtureDetail = null!;
    private Button _atlasFixtureButton = null!;
    private Button _atlasAwayButton = null!;
    private FixtureId? _atlasAwayFixture;
    private Label _atlasUnplotted = null!;
    private LineEdit _atlasFind;
    private VBoxContainer _atlasMatches;
    private OptionButton _atlasDirectory = null!;
    private VBoxContainer _atlasLeagueSheet = null!;
    private List<AtlasCity> _atlasCities = [];
    private List<AtlasCity> _atlasDirectoryCities = [];
    // Kept across language rebuilds and campaign loads; resolved again by exact city name on every refresh.
    private string _atlasCity;
    private FixtureId? _atlasFixtureId;
    private FixtureId? _atlasPreferredFixture;

    private void BuildWorldAtlas(VBoxContainer world)
    {
        _atlasRoot = new VBoxContainer { Name = "world-atlas", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        world.AddChild(_atlasRoot);
        var atlasMast = Panel(_atlasRoot, (StyleBox)TerraceKitArt.Skin("panel_dark", 12) ?? PlanSpreadStyle(), 1);
        var mast = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        mast.AddThemeConstantOverride("separation", 20);
        atlasMast.AddChild(mast);
        var title = EditorialLabel(mast, AtlasUi("title"), 33, TerracePlanView.Stock);
        title.AutowrapMode = TextServer.AutowrapMode.Off;
        title.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        var layers = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        mast.AddChild(layers);
        BuildAtlasLayers(layers);
        // The week book lives lower on the page; the mast opens it on the current week without scanning the sections between.
        var weekBook = RoomLink(mast, AtlasUi("week-book"), OpenWeekBook);
        weekBook.Name = "world-atlas-week-book";
        weekBook.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        weekBook.TooltipText = AtlasUi("week-book-tip");
        var directory = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        atlasMast.AddChild(directory);
        _atlasFind = new LineEdit
        {
            Name = "atlas-find", PlaceholderText = BiographyText("City, ground, club or group", "Город, стадион, клуб или группа"),
            ClearButtonEnabled = true, SizeFlagsHorizontal = SizeFlags.ExpandFill, MaxLength = 100
        };
        _atlasFind.AccessibilityName = _atlasFind.PlaceholderText;
        directory.AddChild(_atlasFind);
        _atlasReturn = RoomLink(directory, BiographyText("← Results", "← К поиску"), ReturnToAtlasSearch, arrow:false);
        _atlasReturn.Name = "atlas-search-return";
        _atlasReturn.Hide();
        _atlasMatches = new VBoxContainer { Name = "atlas-matches", Visible = false };
        atlasMast.AddChild(_atlasMatches);
        _atlasFind.TextChanged += FindAtlasPlaces;
        _atlasFind.TextSubmitted += _ =>
        {
            if (_atlasMatches.Visible && _atlasMatches.GetChildren().OfType<Button>().FirstOrDefault() is { } first)
                first.EmitSignal(BaseButton.SignalName.Pressed);
        };
        var reports = RoomLink(directory, BiographyText("Match reports", "Протоколы"), () =>
            OpenMatchbook(_bookNumber == null ? Matchbook.First.Reports[0].Number : null),arrow:false);
        reports.Name = "atlas-reports";
        reports.TooltipText = BiographyText("Club city and match ground · logistics practice", "Город клуба и поле матча · практика логистики");
        var groundBook = RoomLink(directory, FanzineCopy("World ground atlas", "Атлас стадионов мира"), OpenVerifiedGroundBook);
        groundBook.Name = "world-open-ground-atlas";
        groundBook.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        _bookShelf = new VBoxContainer { Name="matchbook", Visible=false };
        _atlasRoot.AddChild(_bookShelf);
        var spread = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        spread.AddThemeConstantOverride("separation", 0);
        _atlasRoot.AddChild(spread);

        _atlasView = new PilotAtlasView
        {
            Name = "world-atlas-map",
            CustomMinimumSize = new Vector2(0, 488),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 2.8f,
            ScopeCaption = AtlasUi("canvas-scope"),
            ChooseTip = label => AtlasUi("select-tip", label)
        };
        _atlasView.TooltipText = BiographyText("Ctrl + wheel to zoom. Drag to move the map.",
            "Ctrl + колесо меняет масштаб. Перетащите карту для перемещения.");
        _atlasView.PlaceChosen += ChooseAtlasCity;
        // The size of the map is independent of the number of records in the inspector.
        _atlasPlot = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 2.8f };
        spread.AddChild(_atlasPlot);
        _atlasByline = new HBoxContainer { Name = "atlas-local-edition" };
        _atlasPlot.AddChild(_atlasByline);
        _atlasPlot.AddChild(_atlasView);
        _atlasView.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        _atlasDepartures = new VBoxContainer { Name = "atlas-departures" };
        _atlasPlot.AddChild(_atlasDepartures);
        _atlasView.SetMap(PilotAtlasData.Bounds, PilotAtlasData.Land);
        _atlasLeagueColumn = new VBoxContainer { Name="regional-journeys", Visible=false,
            SizeFlagsHorizontal=SizeFlags.ExpandFill, SizeFlagsStretchRatio=2.45f };
        _atlasLeagueColumn.AddThemeConstantOverride("separation",8);
        spread.AddChild(_atlasLeagueColumn);
        _atlasLeagueSheet = Panel(_atlasLeagueColumn, (StyleBox)TerraceKitArt.Skin("panel_dark", 16) ?? PlanSpreadStyle(), 1f);
        ((Control)_atlasLeagueSheet.GetParent()).SizeFlagsVertical = SizeFlags.ExpandFill;

        // The inspector reads as a filed sheet beside the map: burgundy spine, city, then what the campaign records there.
        var inspector = new PanelContainer
        {
            Name = "world-atlas-inspector", SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(486, 0)
        };
        using var spine = PaperStyle(Sheet, Burgundy, 22, 18);
        spine.SetBorderWidthAll(0);
        spine.BorderWidthLeft = 4;
        inspector.AddThemeStyleboxOverride("panel", spine);
        _atlasSide = new VBoxContainer { Name = "world-match-column", SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.65f };
        spread.AddChild(_atlasSide);
        _atlasSide.AddChild(inspector);
        var sheet = new VBoxContainer();
        sheet.AddThemeConstantOverride("separation", 8);
        inspector.AddChild(sheet);
        RoomLink(sheet, BiographyText("Club fixtures", "Матчи клуба"), ShowSeasonColumn).Name = "atlas-club-fixtures";
        _atlasDirectory = new OptionButton { Name = "world-atlas-city-directory", ClipText = true, FitToLongestItem = false };
        _atlasDirectory.ItemSelected += index =>
        {
            if (index > 0) ChooseAtlasCity(_atlasDirectoryCities[(int)index - 1].Name);
            else ChooseAtlasCity(DefaultDomesticAtlasCity());
        };
        _atlasDirectory.CustomMinimumSize = new Vector2(296, 0);
        directory.AddChild(_atlasDirectory);
        _atlasCityTitle = EditorialLabel(sheet, string.Empty, 34, Ink);
        _atlasCityTitle.Name = "world-atlas-city-title";
        _atlasCityLife = RoomLink(sheet,BiographyText("Personal career · Local meetings",
            "Личная карьера · Встречи в городе"),OpenAtlasMeetings);
        _atlasCityLife.Name = "atlas-city-life";
        _atlasCityLife.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _atlasCityLife.Alignment = HorizontalAlignment.Left;
        _atlasCityLife.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _atlasCityLife.Hide();
        _atlasRegistration = OverviewLabel(sheet, string.Empty, 17, Ink);
        _atlasRegistration.Name = "atlas-registration";
        _atlasRegistration.Hide();
        _atlasHomeMark = BoldLabel(sheet, string.Empty, 18, Burgundy);
        _atlasHomeMark.Name = "world-atlas-home";
        _atlasHomeMark.Hide();

        // The one decision a city offers, set apart as a ticket: the next unplayed fixture and where it leads.
        var ticket = _atlasNextTicket = new PanelContainer { Name = "world-atlas-next", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var ticketStyle = PaperStyle(new Color("ece4d2"), Burgundy, 16, 12);
        ticketStyle.SetBorderWidthAll(0);
        ticketStyle.BorderWidthTop = 3;
        TerracePresentation.UseStyle(ticket, "panel", (StyleBox)TerraceKitArt.Skin("document", 14) ?? ticketStyle);
        sheet.AddChild(ticket);
        var next = new VBoxContainer();
        next.AddThemeConstantOverride("separation", 4);
        ticket.AddChild(next);
        _atlasFixturePlace=OverviewLabel(next, AtlasUi("next"), 16, MutedInk);
        _atlasFixtureDate = EditorialLabel(next, string.Empty, 24, Burgundy);
        _atlasFixtureTitle = EditorialLabel(next, string.Empty, 24, Ink);
        _atlasFixtureDetail = OverviewLabel(next, string.Empty, 19, Ink);
        _atlasFixtureButton = RoomLink(next, AtlasUi("open-calendar"), OpenAtlasFixture);
        _atlasFixtureButton.Name = "world-atlas-fixture";
        _atlasAwayButton = RoomLink(next, string.Empty, () =>
        {
            if (_atlasAwayFixture is { } fixture) OpenAtlasFixture(fixture);
        });
        _atlasAwayButton.Name = "world-atlas-own-trip";
        _atlasAwayButton.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _atlasAwayButton.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _atlasAwayButton.Alignment = HorizontalAlignment.Left;
        _atlasAwayButton.Hide();

        // City and journey files use a separate spread. A season of visits must never leave
        // a blank column below the map or push the club calendar down a multi-page sidebar.
        var files = Columns(_atlasRoot, 8);
        var cityFile = DocumentSurface(files, "document", Sheet, 1.18f, 18, 12);
        var fileHead = Columns(cityFile);
        _atlasFactTitle = EditorialLabel(fileHead, "", 30, Ink);
        _atlasFactTitle.Name = "atlas-city-file";
        _atlasFactTitle.FocusMode = FocusModeEnum.Click;
        _atlasFactTitle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _atlasFactTitle.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont));
        var index = BoldLabel(fileHead, AtlasUi("recorded-here").ToUpper(UiCulture), 16, Burgundy);
        index.AutowrapMode = TextServer.AutowrapMode.Off;
        index.VerticalAlignment = VerticalAlignment.Center;
        Rule(cityFile, Burgundy, 3);
        _atlasLayerFacts = new VBoxContainer { Name = "atlas-layer-records" };
        sheet.AddChild(_atlasLayerFacts);
        sheet.MoveChild(_atlasLayerFacts, _atlasHomeMark.GetIndex() + 1);
        _atlasFacts = new VBoxContainer();
        _atlasFacts.AddThemeConstantOverride("separation", 6);
        cityFile.AddChild(_atlasFacts);

        _atlasTrips = DocumentSurface(files, "archive_folder", Sheet, 1f, 16, 12);
        _atlasTrips.Name = "world-atlas-trips";
        _atlasTrips.AddThemeConstantOverride("separation", 4);


        _atlasUnplotted = OverviewLabel(_atlasRoot, string.Empty, 18, MutedInk);
        _atlasUnplotted.Name = "world-atlas-unplotted";
        // Hidden until a refresh finds geometry and at least one matching city: no empty canvas without data.
        _atlasRoot.Visible = false;
    }

    private void RefreshWorldAtlas()
    {
        var owner = GetSelectedOrganization().Id;
        if (_atlasSearchWorld == null || !_atlasSearchWorld.TryGetTarget(out var prior) ||
            !ReferenceEquals(prior, _world) || _atlasSearchOwner != owner)
        {
            _atlasFind.Text = "";
            _atlasPrevious = null;
            _atlasSearchOwner = owner;
            _atlasClubFilter = null;
            _atlasSearchWorld = new WeakReference<WorldState>(_world);
        }
        _atlasFixtureId = null;
        _atlasAwayFixture = null;
        _atlasAwayButton.Hide();
        _atlasCities = _atlasView.HasMap ? PlottedAtlasCities(PilotAtlasData.Cities) : [];
        var norhaven = NorhavenLeague.IsEnrolled(_world);
        var directoryCountries = RegionalLeagueCatalog.Enrolled(_world).Select(league => league.Country).ToHashSet();
        if (VeylandLeague.IsEnrolled(_world)) directoryCountries.Add(InternationalExchangeCatalogue.VeylandCountry);
        foreach (var country in _world.Circuits.Where(c => c.Schedule != null))
            foreach (var area in country.Regions) directoryCountries.Add(new CountryId(area.Country));
        if (norhaven) directoryCountries.Add(PilotWorldGeography.Norhaven);
        if (_world.Sandbox is { } local)
            foreach (var c in local.Countries) directoryCountries.Add(new CountryId(c.Key("country")));
        _atlasDirectoryCities = _world.Cities.Values.Where(city => directoryCountries.Contains(city.CountryId))
            .OrderBy(city => city.Name, StringComparer.Ordinal)
            .Select(city => new AtlasCity(city.Name, new HashSet<CityId> { city.Id }, Vector2.Zero)).ToList();
        _atlasRoot.Visible = _atlasCities.Count > 0;
        // A season remains playable even when the save has no plotted cities.
        var deskParent = _atlasRoot.Visible ? _atlasSide : _atlasRoot.GetParent<VBoxContainer>();
        if (_seasonDesk.GetParent() != deskParent)
        {
            _seasonDesk.Reparent(deskParent, false);
            deskParent.MoveChild(_seasonDesk, 0);
        }
        if (_atlasCities.Count == 0) return;

        FindAtlasPlaces(_atlasFind.Text);
        ShowMatchbook();
        _atlasDirectory.Clear();
        _atlasDirectory.AddItem(_world.Sandbox != null ? BiographyText("Pilot map", "Карта пилотной лиги") : AtlasUi(norhaven ? "foreign-directory" : "veyland-directory"));
        foreach (var city in _atlasDirectoryCities)
            _atlasDirectory.AddItem(AtlasCityLabel(city.Name));
        _atlasDirectory.Visible = _atlasDirectoryCities.Count > 0;
        if (_atlasCity is null || !_atlasCities.Concat(_atlasDirectoryCities).Any(city => city.Name == _atlasCity))
            _atlasCity = DefaultAtlasCity();
        PaintAtlasLayer();
        _atlasDirectory.Select(_atlasDirectoryCities.FindIndex(city => city.Name == _atlasCity) + 1);

        var unplotted = UnplottedPlaceNames();
        _atlasUnplotted.Visible = unplotted.Count > 0;
        _atlasUnplotted.Text = unplotted.Count > 0 ? AtlasUi("unplotted", string.Join(", ", unplotted.Select(AtlasCityLabel))) : string.Empty;
        ShowAtlasCity();
    }

    private void ReturnToAtlasSearch()
    {
        if (_atlasPrevious is not { } last) return;
        _atlasPrevious = null;
        _atlasFind.Text = _atlasQuery = last.Query;
        _atlasPage = last.Page;
        FindAtlasPlaces(last.Query);
        var target = _atlasMatches.GetChildren().OfType<Button>()
            .FirstOrDefault(b => b.HasMeta("city") && b.GetMeta("city").AsString() == last.City);
        Control next = (Control)target ?? _atlasFind;
        next.GrabFocus();
        _campaignScroll.EnsureControlVisible(next);
    }

    private void FindAtlasPlaces(string text)
    {
        ClearChildren(_atlasMatches);
        var query = text.Trim();
        if (query != _atlasQuery) _atlasPage = 0;
        _atlasQuery = query;
        _atlasReturn.Visible = _atlasPrevious.HasValue && query.Length == 0;
        _atlasReturn.TooltipText = _atlasPrevious?.Query ?? "";
        _atlasMatches.Visible = query.Length > 0;
        if (!_atlasMatches.Visible) return;
        const System.Globalization.CompareOptions fold = System.Globalization.CompareOptions.IgnoreCase
            | System.Globalization.CompareOptions.IgnoreNonSpace;
        bool Match(string value) => UiCulture.CompareInfo.IndexOf(value, query, fold) >= 0;
        bool Whole(string value) => UiCulture.CompareInfo.Compare(value, query, fold) == 0;
        // The public fixture directory is the only search corpus. No claims, membership or undisclosed edges.
        // Index only public names. Association membership and current administrative location are different links.
        var otherNames = new Dictionary<CityId, HashSet<string>>();
        void Index(CityId id, string label)
        {
            if (!otherNames.TryGetValue(id, out var names)) otherNames[id] = names = new(StringComparer.Ordinal);
            if (!string.IsNullOrWhiteSpace(label)) names.Add(label);
        }
        foreach (var place in _world.Cities.Values)
        {
            if (_world.Countries.TryGetValue(place.CountryId, out var country)) Index(place.Id, country.Name);
            if (_world.CircuitOrigin != null && _world.RegionFor(place.Id) is { } area)
            {
                Index(place.Id, Terrace.Application.CircuitNames.OtherNames(place.Id));
                Index(place.Id, area.Name);
                Index(place.Id, area.Ru);
                Index(place.Id, area.CountryRu);
                Index(place.Id, area.Cities[place.Id.Value]);
            }
        }
        if(_world.NorthernFile is {} office)
        {
            foreach(var ru in new[]{true,false})
            {
                Index(office.City,NorhavenRegister.Area(false,ru));
                if(_world.CurrentDate>=office.Council) Index(office.City,NorhavenRegister.Area(true,ru));
            }
        }
        foreach (var venue in _world.Venues.Values)
        {
            Index(venue.CityId, venue.Name);
            if (Terrace.Application.PilotNames.Ground(venue.Id, venue.Name).Russian is { } alternative)
                Index(venue.CityId, alternative);
        }
        foreach (var side in _world.Clubs.Values)
        {
            if (side.HomeVenueId is not { } address || !_world.Venues.TryGetValue(address, out var venue)) continue;
            if (Terrace.Application.PilotNames.Of(side).Russian is not { } alias) continue;
            Index(venue.CityId, side.Name);
            Index(venue.CityId, alias);
        }
        foreach (var group in _world.Organizations.Values)
        {
            var team = _world.Clubs[group.ClubId];
            if (team.HomeVenueId is not { } home || !_world.Venues.TryGetValue(home, out var venue)) continue;
            Index(venue.CityId, group.Name);
            if (Terrace.Application.PilotNames.Of(group).Russian is { } label) Index(venue.CityId, label);
            if (_world.CircuitOrigin != null && _world.RegisterFor(team.Id)?.AssociationOn(team.Id, _world.CurrentDate) is { } association)
            {
                Index(venue.CityId, association.Name);
                Index(venue.CityId, association.Ru);
            }
        }
        var matches = _atlasCities.Concat(_atlasDirectoryCities)
            .Select(city => (City: city, Clubs: _world.Clubs.Values.Where(club => ClubIsIn(club, city)
                && !NationsCup.IsSelect(club.Id))
                .Select(club => ClubTableName(club.Id)).OrderBy(n => n, StringComparer.Ordinal).ToList()))
            .Where(item => Match(item.City.Name) || Match(AtlasCityLabel(item.City.Name)) || item.Clubs.Any(Match)
                || item.City.Ids.Any(id => otherNames.TryGetValue(id, out var names) && names.Any(Match)))
            .OrderByDescending(item => Whole(item.City.Name) || Whole(AtlasCityLabel(item.City.Name))
                || item.City.Ids.Any(id => _world.RegionFor(id) is { } area && Whole(area.Cities[id.Value])))
            .ThenBy(item => item.City.Name, StringComparer.Ordinal).ToList();
        var sheets = ReportSearch(Match);
        if (matches.Count == 0 && sheets.Length == 0)
            OverviewLabel(_atlasMatches, BiographyText("No matching places", "Мест не найдено"), 18, TerraceDesign.Text);
        int lastPage = Math.Max(0, matches.Count - 1) / PlacePageSize;
        _atlasPage = Math.Clamp(_atlasPage, 0, lastPage);
        foreach (var item in matches.Skip(_atlasPage * PlacePageSize).Take(PlacePageSize))
        {
            var title = AtlasCityLabel(item.City.Name);
            if (item.Clubs.Count != 0) title += "   /   " + string.Join(", ", item.Clubs);
            var pick = RoomLink(_atlasMatches, title, () =>
            {
                _atlasPrevious = (query, _atlasPage, item.City.Name);
                ChooseAtlasCity(item.City.Name);
                _atlasFind.Text = "";
                FindAtlasPlaces("");
                _atlasFind.GrabFocus();
            });
            pick.SetMeta("city", item.City.Name);
        }
        if (_atlasPage == 0)
        {
            foreach (var sheet in sheets)
            {
                var title = BiographyText("Report", "Протокол") + $"   {sheet.On:dd.MM.yyyy}   /   " + BookCaption(sheet);
                RoomLink(_atlasMatches,title,() => OpenMatchbook(sheet.Number)).Name = "atlas-report-"+sheet.Number;
            }
        }
        if (lastPage > 0)
        {
            var pages = Columns(_atlasMatches, 10);
            void Page(int direction)
            {
                _atlasPage += direction;
                FindAtlasPlaces(query);
                if (_atlasMatches.GetChildren().OfType<Button>().FirstOrDefault() is { } first)
                {
                    first.GrabFocus();
                    _campaignScroll.EnsureControlVisible(first);
                }
            }
            if (_atlasPage > 0)
                RoomLink(pages, BiographyText("← Previous", "← Назад"), () => Page(-1), arrow:false).Name = "atlas-search-previous";
            var start = _atlasPage * PlacePageSize;
            var count = OverviewLabel(pages, $"{start + 1}–{Math.Min(start + PlacePageSize, matches.Count)}   /   {matches.Count}", 18, TerraceDesign.Text);
            count.Name = "atlas-search-count";
            count.AutowrapMode = TextServer.AutowrapMode.Off;
            count.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            if (_atlasPage < lastPage)
                RoomLink(pages, BiographyText("Next", "Далее"), () => Page(1)).Name = "atlas-search-next";
        }
    }

    private void ShowSeasonColumn()
    {
        _seasonDesk.GetParent().MoveChild(_seasonDesk, 0);
        _campaignScroll.ScrollVertical = 0;
    }

    private void ChooseAtlasCity(string name) => ChooseAtlasCity(name, null);

    private void ChooseAtlasCity(string name, FixtureId? preferredFixture)
    {
        var directoryIndex = _atlasDirectoryCities.FindIndex(city => city.Name == name);
        if (directoryIndex < 0 && _atlasCities.All(city => city.Name != name)) return;
        if (_seasonDesk.GetParent() == _atlasSide) _atlasSide.MoveChild(_seasonDesk, -1);
        if (_atlasCity != name) _atlasClubFilter = null;
        _atlasCity = name;
        _atlasPreferredFixture = preferredFixture;
        _atlasView.Select(name);
        _atlasDirectory.Select(directoryIndex + 1);
        ShowAtlasCity();
    }

    private void RefreshAtlasMeetings()
    {
        if (_atlasCityLife == null) return;
        _atlasCityLife.Hide();
        if (_world.Career is not { IsPersonalMode: false } || _atlasCity == null) return;
        var hosts = _simulator.LocalHosts(_atlasCity);
        _atlasCityLife.Visible = hosts.Count > 0;
        _atlasCityLife.TooltipText = string.Join("\n",hosts.Select(host => host.Name));
    }

    private void OpenAtlasMeetings()
    {
        if (_world.Career is not { IsPersonalMode: false } career || _atlasCity == null) return;
        var hosts = _simulator.LocalHosts(_atlasCity);
        if (hosts.Count == 0) return;
        var last = career.CityVisits?.LastOrDefault(visit => visit.On == _world.CurrentDate);
        _cityHost = (hosts.FirstOrDefault(host => host.Id == last?.Group) ??
            hosts.FirstOrDefault(host => host.Id == GetSelectedOrganization().Id) ?? hosts[0]).Id;
        _townFilter = null;
        _visitDate = null;
        ToggleCareerMode();
        OpenPersonalReport(null);
    }

    private void ShowAtlasCity()
    {
        var city = _atlasCities.Concat(_atlasDirectoryCities).FirstOrDefault(item => item.Name == _atlasCity);
        ClearChildren(_atlasFacts);
        ClearChildren(_atlasTrips);
        _atlasHomeMark.Hide();
        _atlasRegistration.Hide();
        _atlasFixtureId = null;
        _atlasCityLife.Hide();
        if (city is null) return;
        RefreshAtlasMeetings();
        var foreign = _atlasDirectoryCities.Contains(city);
        _atlasPlot.Visible = _atlasView.Visible = !foreign;
        _atlasLayerLegend.Visible = _atlasPlot.Visible;
        _atlasLeagueColumn.Visible = foreign;
        if (foreign) BuildAtlasLeagueSheet(_world.Cities[city.Ids.Single()].CountryId);
        DockAwayTicket();

        foreach (var key in new[] {"atlas-zoom-in","atlas-zoom-out","atlas-zoom-reset"})
            if (_atlasRoot.FindChild(key,true,false) is Button zoom) zoom.Disabled = foreign && _routePlot == null;
        var organization = GetSelectedOrganization();
        _atlasFactTitle.Text = _atlasCityTitle.Text = AtlasCityLabel(city.Name);
        ClearChildren(_atlasByline);
        ShowAtlasLayer(city, organization);

        var clubs = _world.Clubs.Values
            .Where(club => !NationsCup.IsSelect(club.Id) && ClubIsIn(club, city))
            .OrderBy(club => club.Name, StringComparer.Ordinal)
            .ToList();
        if (_world.CircuitOrigin != null && clubs.Count > 0 && city.Ids.Count == 1
            && _world.RegionFor(city.Ids.Single()) is { } area
            && _world.RegisterFor(clubs[0].Id)?.AssociationOn(clubs[0].Id, _world.CurrentDate) is { } union)
        {
            var territory=_russian ? area.Ru : area.Name;
            var association=_russian ? union.Ru : union.Name;
            _atlasRegistration.Text = association.StartsWith(territory+" · ",StringComparison.Ordinal) ||
                association==territory ? association : territory+"   /   "+association;
            var context=Terrace.Application.CircuitNames.Context(union.Id,_russian);
            if(context.Length>0) _atlasRegistration.Text+="\n"+context;
            if (_world.LinkedCircuit != null)
            {
                var remote = _world.IsBackgroundClub(clubs[0].Id);
                _atlasRegistration.Text += "\n" + (remote
                    ? BiographyText("Background · monthly news", "Фоновая лига · сводки за месяц")
                    : BiographyText("Active · every match", "Активная лига · каждый матч"));
                foreach (var club in clubs)
                {
                    var games = _world.Fixtures.Where(f => f.Result.HasValue &&
                        f.Date.DayNumber > _world.CurrentDate.DayNumber - 30 &&
                        (f.HomeClubId == club.Id || f.AwayClubId == club.Id)).ToList();
                    if (games.Count == 0) continue;
                    var wins = games.Count(f => f.Result.Value.HomeGoals != f.Result.Value.AwayGoals &&
                        (f.HomeClubId == club.Id) == (f.Result.Value.HomeGoals > f.Result.Value.AwayGoals));
                    var draws = games.Count(f => f.Result.Value.HomeGoals == f.Result.Value.AwayGoals);
                    _atlasRegistration.Text += $"\n{ClubTableName(club.Id)}   /   " + BiographyText("30 days · W D L","30 дней · В Н П") +
                        $"   {wins}  {draws}  {games.Count-wins-draws}";
                }
            }
            foreach (var club in clubs)
                if (_simulator.RecentPublicArrival(club.Id) is { } publicDebut)
                    _atlasRegistration.Text += "\n" + BiographyText("New on the stand", "Новый болельщик") +
                        $"   /   {publicDebut.Since:dd.MM.yy}   {publicDebut.Person.Name}" +
                        (clubs.Count > 1 ? $" · {ClubTableName(club.Id)}" : "");
            if (_world.Harbour is { } port && city.Ids.Contains(port.City))
                _atlasRegistration.Text += "\n"+HarbourReport(port,_world.CurrentDate);
            _atlasRegistration.Show();
        }
        if (city.Ids.Count == 1 && _world.Clubs[GetSelectedOrganization().ClubId].HomeVenueId is { } departureVenue
            && _world.Venues.TryGetValue(departureVenue,out var from) && from.CityId != city.Ids.Single()
            && CityJourneyRegistry.Between(from.CityId,city.Ids.Single()) is { } trip)
        {
            OverviewLabel(_atlasFacts, BiographyText(
                $"Simulated route · {trip.Kilometres} km · {TravelDuration(trip.Minutes)} · book {trip.BookingDays}d ahead",
                $"Маршрут в игре · {trip.Kilometres} км · {TravelDuration(trip.Minutes)} · бронь за {trip.BookingDays} дн."),17,MutedInk)
                .Name = "atlas-route-distance";
        }
        if(_world.NorthernFile is {} office && city.Ids.Contains(office.City))
            ShowNorthportRegister(office);
        var register = new HBoxContainer { Name = "atlas-club-prints" };
        _atlasFacts.AddChild(register);
        foreach (var team in clubs.Take(5)) ClubPrint(register, team, 46);
        register.Visible = clubs.Count > 0;
        if(city.Ids.Contains(GroundTransfer.City)) PastGroundNotice(_atlasFacts,organization.Id);
        var visits = _world.PassportStamps.Where(s => s.OrganizationId == organization.Id && s.City == city.Name)
            .OrderByDescending(s => s.Date).DistinctBy(s => s.FixtureId).ToArray();
        if (visits.Length > 0)
        {
            var last = visits[0];
            var note = BiographyText($"Visits  {visits.Length}", $"Посещений  {visits.Length}") + "   /   " + MatchDate(last.Date) + "   " + last.Ground;
            RoomLink(_atlasFacts, note, () => OpenArchiveRecord(last.HistoryId)).Name = "atlas-last-visit";
        }
        FieldLine(_atlasFacts, AtlasUi("clubs"), clubs.Count == 0 ? AtlasUi("no-clubs")
            : string.Join("\n", clubs.Select(club => ClubGround(club) is { } ground ? AtlasUi("club-ground", ClubTableName(club.Id), ground) : ClubTableName(club.Id))));

        var clubIds = clubs.Select(club => club.Id).ToHashSet();
        var groups = _world.Organizations.Values
            .Where(group => clubIds.Contains(group.ClubId) || string.Equals(group.Locality, city.Name, StringComparison.Ordinal))
            .OrderBy(group => group.Id == organization.Id ? 0 : 1).ThenBy(group => group.Name, StringComparer.Ordinal)
            .ToList();
        FieldLine(_atlasFacts, AtlasUi("groups"), groups.Count == 0 ? AtlasUi("no-groups") : string.Join("\n", groups.Select(group =>
        {
            var text = group.Locality is { } locality && !string.Equals(locality, city.Name, StringComparison.Ordinal)
                ? AtlasUi("group-based", OrganizationName(group.Id), AtlasCityLabel(locality))
                : OrganizationName(group.Id);
            return group.Id == organization.Id ? AtlasUi("group-yours", text) : text;
        })));
        var stories = new List<(Organization Group, IcebergEntry Note)>();
        foreach (var group in groups.Where(group => group.Id != organization.Id))
        {
            var dossier = _simulator.ViewIceberg(organization.Id, group.Id);
            var known = RelationshipMapNode(dossier);
            var witness = PublicCityNote(group);
            if (witness != null) stories.Add((group, witness));
            if (known is null && witness == null) continue;
            Rule(_atlasFacts, RuleInk, 1);
            var heading = known == null ? OrganizationName(group.Id) : OrganizationName(group.Id) + "   /   " + known.TierLabel;
            var inspect = RoomLink(_atlasFacts, heading, () => OpenRelationshipsFor(group.Id));
            inspect.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            inspect.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            inspect.Alignment = HorizontalAlignment.Left;
            inspect.Name = $"atlas-dossier-{group.Id.Value:N}";
            if (witness is null) continue;
            var source = witness.Date is { } day ? MatchDate(day) + "   /   " : "";
            BoldLabel(_atlasFacts, source + IcebergEvidenceBasis(witness), 16, Burgundy);
            OverviewLabel(_atlasFacts, IcebergEvidenceWording(witness), 19, Ink).Name=$"atlas-note-{group.Id.Value:N}";
        }
        var homeHere = organization.Locality is { } home
            ? string.Equals(home, city.Name, StringComparison.Ordinal)
            : clubIds.Contains(organization.ClubId);
        _atlasHomeMark.Text = homeHere ? AtlasUi("home-city", OrganizationName(organization.Id)) : string.Empty;
        _atlasHomeMark.Visible = homeHere;
        ShowAtlasTrips(organization, city);

        var fixtures = _world.Fixtures
            .Where(fixture => fixture.Result is null && fixture.Date >= _world.CurrentDate && FixtureIsIn(fixture, city))
            .OrderBy(fixture => fixture.Date)
            .ToList();
        var next = fixtures.FirstOrDefault(item => item.Id == _atlasPreferredFixture) ?? fixtures.FirstOrDefault();
        _atlasFixtureId = next?.Id;
        _atlasFixturePlace.Text=_atlasLayer is AtlasLayer.Groups or AtlasLayer.Clubs
            ? BiographyText("NEXT FIXTURE","БЛИЖАЙШИЙ МАТЧ")+"   /   "+AtlasCityLabel(city.Name)
            : AtlasUi("next");
        KeepDistinctNextMatch();
        PrintCityEdition(city, clubs, stories, next, foreign);
        if (next != null && StandSectionProof.ForFixture(_world.GroundIdOf(next)?.Value) is { } view
            && StandSectionProof.GroundPhoto(view) is { } picture)
        {
            var plate = TerraceKitArt.Plate(picture, "atlas-ground-print", 120);
            plate.StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;
            plate.TooltipText = GroundName(next);
            _atlasFacts.AddChild(plate);
            _atlasFacts.MoveChild(plate, 0);
        }
        if (next is null)
        {
            _atlasFixtureDate.Text = string.Empty;
            _atlasFixtureDate.Visible = false;
            _atlasFixtureTitle.Text = AtlasUi("none");
            _atlasFixtureDetail.Text = string.Empty;
            _atlasFixtureDetail.Visible = false;
            _atlasFixtureButton.Text = AtlasUi("no-fixture-button");
            _atlasFixtureButton.Disabled = true;
            _atlasFixtureButton.TooltipText = string.Empty;
            _atlasAwayFixture = null;
            _atlasAwayButton.Hide();
            return;
        }

        _atlasFixtureDate.Visible = true;
        _atlasFixtureDetail.Visible = true;
        _atlasFixtureDate.Text = MatchDate(next.Date);
        _atlasFixtureTitle.Text = FixtureLabel(next);
        var lines = new List<string>();
        var ground = GroundName(next);
        if (_simulator.SeasonRoundOf(next.Id) is { } placement)
            lines.Add(AtlasUi("ground-round", ground, AtlasUi("round", CompetitionLabel(placement.Season), placement.Round)));
        else if (next.Kind != FootballFixtureKind.Club)
            lines.Add(AtlasUi("ground-round", ground, AtlasUi(next.Kind == FootballFixtureKind.NationalFriendly ? "national" : "exchange")));
        else
            lines.Add(ground);

        var venue = _simulator.MatchdayVenueFor(organization.Id, next.Id);
        var implication = venue switch
        {
            MatchdayVenue.Home => AtlasUi("for-home", OrganizationName(organization.Id)),
            MatchdayVenue.Away => AtlasUi("for-away", OrganizationName(organization.Id)),
            _ => AtlasUi("for-none", OrganizationName(organization.Id))
        };
        if (_simulator.CancelledMatchdayPlanFor(organization.Id, next.Id)?.Cancellation is { } cancelled)
            implication = CancelledTravelText(cancelled);
        else if (venue is not null && _simulator.MatchdayPlanFor(organization.Id, next.Id) is not null)
            implication += AtlasUi("planned");
        lines.Add(implication);
        if (fixtures.Count > 1) lines.Add(AtlasUi("later", fixtures.Count - 1));
        _atlasFixtureDetail.Text = string.Join("\n", lines);

        _atlasFixtureButton.Disabled = false;
        _atlasFixtureButton.Text = AtlasUi(venue is null ? "open-calendar" : "open-matchday") + "  →";
        _atlasFixtureButton.TooltipText = FixtureLabel(next);

        var ownAway = fixtures.FirstOrDefault(item =>
            _simulator.MatchdayVenueFor(organization.Id, item.Id) == MatchdayVenue.Away);
        _atlasAwayFixture = ownAway is not null && ownAway.Id != next.Id ? ownAway.Id : null;
        _atlasAwayButton.Visible = _atlasAwayFixture is not null;
        if (_atlasAwayButton.Visible)
        {
            _atlasAwayButton.Text = AtlasUi("own-trip", MatchDate(ownAway.Date), FixtureLabel(ownAway)) + "  →";
            _atlasAwayButton.TooltipText = GroundName(ownAway);
        }

    }

    // The full dossier also contains matters known only to the two parties. The paper
    // can print a public statement, stated principles or the name of a leader, never
    // private correspondence. Avoid traversing decades of history for each quotation.
    private IcebergEntry PublicCityNote(Organization group)
    {
        var statement = _world.RelationshipFacts.Where(f => f.Kind == RelationshipFactKind.PublicStatement
            && f.Visibility == FactVisibility.Public && f.From == group.Id && f.RecordedOn <= _world.CurrentDate)
            .MaxBy(f => (f.RecordedOn, f.Id.Value));
        if (statement is not null)
            return new IcebergEntry(statement.Description, "Public statement", statement.RecordedOn);
        if (group.Principles.Count > 0)
            return new IcebergEntry("", "Public", null)
                { WordingKey = "principles", WordingValues = [string.Join(", ", group.Principles)] };
        if (group.LeaderId is { } id && _world.Characters.TryGetValue(id, out var leader))
            return new IcebergEntry("", "Public", null) { WordingKey = "leader", WordingValues = [leader.Name] };
        return null;
    }

    private void PrintCityEdition(AtlasCity city, List<FootballClub> clubs,
        List<(Organization Group, IcebergEntry Note)> stories, Fixture next, bool foreign)
    {
        var rail = _atlasByline;
        if (foreign)
        {
            rail = new HBoxContainer { Name = "atlas-regional-edition" };
            _atlasLeagueSheet.AddChild(rail);
            _atlasLeagueSheet.MoveChild(rail, 0);
        }
        var venue = next != null ? _world.GroundIdOf(next)
            : clubs.FirstOrDefault() is { } local ? _world.HomeGroundOn(local, _world.CurrentDate) : null;
        var print = StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(venue?.Value));
        var cityLabel = AtlasCityLabel(city.Name);
        var country = clubs.FirstOrDefault() is { } club ? _world.CountryOf(club.Id)?.Name : null;
        if (_russian && _world.CircuitOrigin != null && city.Ids.Count == 1
            && _world.RegionFor(city.Ids.Single()) is { } region) country = region.CountryRu;
        var title = string.IsNullOrEmpty(country) ? cityLabel : cityLabel + "   /   " + (_russian && country == "Russia" ? "Россия" : country);
        var ground = next == null ? clubs.Select(ClubGround).FirstOrDefault(g => g != null) : GroundName(next);
        var place = PhotoLink(rail, "atlas-city-cutting", print, title,
            (ground ?? BiographyText("City file", "Досье города")) + "   →", () =>
            {
                _atlasFactTitle.GrabFocus();
                _campaignScroll.ScrollVertical += (int)Math.Floor(_atlasFactTitle.GlobalPosition.Y - _campaignScroll.GlobalPosition.Y) - 16;
            }, 108);
        var (subject, snippet) = stories.OrderByDescending(s => s.Note.Date).FirstOrDefault();
        if (subject != null)
        {
            var credit = snippet.Date is { } date ? OverviewDate(date) + "   /   " : "";
            var teaser = snippet.WordingKey == "leader" ? IcebergEvidenceWording(snippet) : IcebergEvidenceBasis(snippet);
            var link = PhotoLink(rail, "atlas-neighbour-cutting", TerraceKitArt.Photo("world_ground_gate"),
                OrganizationName(subject.Id), credit + teaser + "   →", () => OpenRelationshipsFor(subject.Id), 108);
            link.AccessibilityDescription = IcebergEvidenceWording(snippet);
            link.TooltipText += "\n" + link.AccessibilityDescription;
            place.SizeFlagsStretchRatio = .8f;
        }
        else
        {
            var last = _world.Fixtures.Where(f => f.Result != null && f.Date <= _world.CurrentDate && FixtureIsIn(f, city))
                .MaxBy(f => f.Date);
            // The calendar only indexes forthcoming matches. A played score opens its
            // published result on file, even when the new season has no fixture yet.
            var filed = last == null ? null : _world.History.LastOrDefault(e => e.Type == "FixtureResult"
                && e.RelatedEntityIds.FirstOrDefault() == last.Id.Value && e.RestrictedTo == null);
            if (filed != null && last.Result is { } score)
                PhotoLink(rail, "atlas-local-fixture", TerraceKitArt.Photo("world_ground_gate"),
                    BiographyText("Last here", "Последняя игра") + "   /   " + OverviewDate(last.Date),
                    $"{score.HomeGoals}–{score.AwayGoals}   " + FixtureLabel(last), () => OpenArchiveRecord(filed.Id), 108);
            else if (next != null)
                PhotoLink(rail, "atlas-local-fixture", TerraceKitArt.Photo("world_ground_gate"),
                    BiographyText("Next here", "Ближайший матч") + "   /   " + OverviewDate(next.Date),
                    FixtureLabel(next), () => OpenAtlasFixture(next.Id), 108);
        }
        if (clubs.Count > 0)
        {
            var rates = _world.EconomyAt(clubs[0].Id, _world.CurrentDate);
            var ratesLine = BiographyText($"Local rates   /   travel {rates.Transport:P0}   ·   materials {rates.Materials:P0}",
                $"Местные ставки   /   проезд {rates.Transport:P0}   ·   материалы {rates.Materials:P0}");
            OverviewLabel(_atlasFacts, ratesLine, 17, MutedInk);
        }
    }

    private void BuildAtlasLeagueSheet(CountryId country)
    {
        if (ShowCountryRoutes(country)) return;
        _routePlot = null;
        ClearChildren(_atlasLeagueSheet);
        var selectedCity = _atlasDirectoryCities.FirstOrDefault(c => c.Name == _atlasCity);
        if (selectedCity is { Ids.Count:1 } && _world.Cities[selectedCity.Ids.Single()].CountryId == country)
            AtlasJurisdictions(country,selectedCity.Ids.Single());
        var regional = RegionalLeagueCatalog.Enrolled(_world).FirstOrDefault(league => league.Country == country);
        var custom=_world.Sandbox?.Countries.FirstOrDefault(c=>c.Key("country")==country.Value);
        var heading = custom!=null ? $"{custom.Name} · {custom.League}" : regional is null ? AtlasUi(country == PilotWorldGeography.Norhaven ? "norhaven-league" : "veyland-league")
            : regional.Name switch
            {
                "Serrandia Coast League" => BiographyText(regional.Name,"Прибрежная лига Серрандии"),
                "Lorvenne Valley League" => BiographyText(regional.Name,"Лига долины Лорвенна"),
                "Serrandia Inland Division" => BiographyText(regional.Name,"Внутренний дивизион Серрандии"),
                _ => $"{regional.CountryName} · {regional.Name}"
            };
        var reviewing = false;
        if (SerrandiaPyramid.IsEnrolled(_world) && regional?.Competition == SerrandiaPyramid.Upper)
            reviewing = BuildSerrandiaRailSheet(country);
        else EditorialLabel(_atlasLeagueSheet, heading, 33, TerracePlanView.Stock);
        var upcoming = _world.Fixtures.Where(fixture => fixture.Result is null && fixture.Date >= _world.CurrentDate
                && _world.CountryOf(fixture)?.Id == country)
            .OrderBy(fixture => fixture.Date).ThenBy(fixture => fixture.Id.Value).Take(4).ToList();
        // While a past year is under review, the fixtures below still belong to the live campaign; say so.
        if (reviewing && upcoming.Count > 0)
            BoldLabel(_atlasLeagueSheet, AtlasUi("live-fixtures"), 18, TerracePlanView.Stock).Name = "serrandia-live-fixtures";
        if (upcoming.Count == 0)
            OverviewLabel(_atlasLeagueSheet, AtlasUi("no-country-fixtures"), 21, TerracePlanView.Pencil);
        foreach (var fixture in upcoming)
        {
            Rule(_atlasLeagueSheet, TerracePlanView.Dim, 1);
            var line = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            line.AddThemeConstantOverride("separation", 14);
            _atlasLeagueSheet.AddChild(line);
            var date = OverviewLabel(line, MatchDate(fixture.Date), 19, new Color("d0a57b"));
            date.AutowrapMode = TextServer.AutowrapMode.Off;
            var fixtureNote = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            line.AddChild(fixtureNote);
            var link = RoomLink(fixtureNote, FixtureLabel(fixture), () => OpenAtlasFixture(fixture.Id));
            link.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            link.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var (ground, city) = _world.VenueOf(fixture);
            OverviewLabel(fixtureNote, $"{city} · {ground}", 18, TerracePlanView.Pencil);
        }
    }

    /// <returns>True when a past season is under review rather than the current one.</returns>
    private bool BuildSerrandiaRailSheet(CountryId country)
    {
        var photo = TerraceKitArt.Photo("stadium_mountain_ground");
        var landscape = new PanelContainer { Name = "serrandia-corridor-print", CustomMinimumSize = new Vector2(0, photo is null ? 0 : 174) };
        _atlasLeagueSheet.AddChild(landscape);
        TerracePresentation.UseStyle(landscape, "panel", new StyleBoxEmpty());
        if (photo is not null)
            landscape.AddChild(new TextureRect { Texture = photo, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = MouseFilterEnum.Ignore });
        var caption = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkEnd,
            MouseFilter = MouseFilterEnum.Ignore };
        TerracePresentation.UseStyle(caption, "panel", PaperStyle(new Color("222323"), new Color("222323"), 15, 6));
        landscape.AddChild(caption);
        EditorialLabel(caption, BiographyText("Serrandia · coast to inland", "Серрандия · от побережья вглубь страны"), 34, TerracePlanView.Stock);
        var stations = RegionalLeagueCatalog.Enrolled(_world).Where(league => league.Country == country)
            .SelectMany(league => league.StationKilometres)
            .Select(mark => new SerrandiaRailMap.Station(_world.Clubs[mark.Key].City, mark.Value)).ToArray();
        var rail = new SerrandiaRailMap { Name = "serrandia-corridor", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _atlasLeagueSheet.AddChild(rail);
        var unit = _russian ? "км" : "km";
        rail.TooltipText = BiographyText("Rail distance from Puerto Calandra", "Расстояние по железной дороге от Пуэрто-Каландры");
        var origin = _world.Clubs[GetSelectedOrganization().ClubId].City;
        rail.SetStations(stations, _atlasCity, origin, unit, ChooseAtlasCity);
        var from = stations.FirstOrDefault(station => station.City == origin);
        var destination = stations.FirstOrDefault(station => station.City == _atlasCity);
        var routeText = from is not null && destination is not null && from != destination
            ? $"{from.City} → {destination.City}   ·   {Math.Abs(destination.Kilometre - from.Kilometre)} {unit}"
            : BiographyText("Rail distance from Puerto Calandra", "Километраж от Пуэрто-Каландры");
        SpreadLabel(_atlasLeagueSheet, routeText, 18, TerracePlanView.Stock).Name = "serrandia-selected-line";

        // Season review: one year of the paired divisions at a time, read from the stored seasons, fixtures and history.
        // Choosing a year only changes what this sheet shows; the campaign, its table picker and its calendar are untouched.
        var upperSeasons = _world.Seasons.Where(season => season.CompetitionId == SerrandiaPyramid.Upper).ToList();
        var lowerSeasons = _world.Seasons.Where(season => season.CompetitionId == SerrandiaPyramid.Lower).ToList();
        var years = upperSeasons.Select(season => season.Name).Where(name => lowerSeasons.Any(season => season.Name == name))
            .Distinct(StringComparer.Ordinal).ToList();
        var current = years.LastOrDefault();
        if (!ReferenceEquals(_serrandiaReviewWorld, _world)) _serrandiaReviewYear = null;
        _serrandiaReviewWorld = _world;
        if (_serrandiaReviewYear is not null && !years.Contains(_serrandiaReviewYear)) _serrandiaReviewYear = null;
        var year = _serrandiaReviewYear ?? current;
        var reviewing = year is not null && year != current;
        if (years.Count > 0) BuildSerrandiaYearSelector(country, years, year, current, reviewing);

        var decisions = _world.History.Where(record => record.Type == SerrandiaPyramid.DecisionHistoryType).ToList();
        var upperYear = year is null ? null : upperSeasons.Last(season => season.Name == year);
        var lowerYear = year is null ? null : lowerSeasons.Last(season => season.Name == year);
        // The selected group's own club is read first, before the division notices and rosters it summarises.
        if (upperYear is not null && lowerYear is not null) SerrandiaOwnStanding(upperYear, lowerYear, decisions, current);
        var into = upperYear is null ? null : decisions.LastOrDefault(record => RelatedAt(record, 2) == upperYear.Id.Value);
        if (!reviewing) into ??= decisions.LastOrDefault();
        if (into is not null)
            SerrandiaMoveNotice(into, AtlasUi("moves-into", year ?? string.Empty), "serrandia-division", legacyNames: true);
        else if (reviewing && upperYear?.Id == SerrandiaPyramid.FoundingUpper)
            OverviewLabel(_atlasLeagueSheet, AtlasUi("founding-rosters", year), 17, TerracePlanView.Pencil).Name = "serrandia-review-founding";

        var tables = new HBoxContainer { Name = "serrandia-division-rosters", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        tables.AddThemeConstantOverride("separation", 20);
        _atlasLeagueSheet.AddChild(tables);
        if (reviewing)
            foreach (var season in new[] { upperYear, lowerYear })
                SerrandiaReviewTable(tables, season);
        else
            foreach (var group in _world.Seasons.Where(season => season.CompetitionId == SerrandiaPyramid.Upper
                || season.CompetitionId == SerrandiaPyramid.Lower).GroupBy(season => season.CompetitionId))
            {
                var season = group.Last();
                var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
                tables.AddChild(list);
                BoldLabel(list, season.CompetitionName, 19, TerracePlanView.Stock);
                OverviewLabel(list, string.Join(" · ", season.Participants.Select(club => ClubTableName(club))), 17, TerracePlanView.Pencil);
            }

        if (reviewing && upperYear is not null)
        {
            var after = decisions.LastOrDefault(record => RelatedAt(record, 0) == upperYear.Id.Value);
            if (after is not null) SerrandiaMoveNotice(after, AtlasUi("moves-after", year), "serrandia-review-after", legacyNames: false);
            else OverviewLabel(_atlasLeagueSheet, AtlasUi("no-moves-after", year), 17, TerracePlanView.Pencil).Name = "serrandia-review-after-none";
        }
        var rule = BiographyText("The inland champion exchanges places with the bottom coast club. A shared place keeps both in their division.",
            "Победитель второго дивизиона меняется местами с последним клубом первого. При полностью равных показателях составы сохраняются.");
        OverviewLabel(_atlasLeagueSheet, rule, 17, TerracePlanView.Pencil).Name = "serrandia-division-rule";
        return reviewing;
    }

    // Null follows the current season; otherwise the stored name of the year under review. Read-only: never written to the world.
    private string _serrandiaReviewYear;
    private WorldState _serrandiaReviewWorld;

    private static Guid? RelatedAt(HistoricalEvent record, int index) =>
        record.RelatedEntityIds.Count > index ? record.RelatedEntityIds.ElementAt(index) : null;

    private void BuildSerrandiaYearSelector(CountryId country, IReadOnlyList<string> years, string year, string current, bool reviewing)
    {
        var row = new HFlowContainer { Name = "serrandia-season-review" };
        row.AddThemeConstantOverride("h_separation", 12);
        _atlasLeagueSheet.AddChild(row);
        var caption = BoldLabel(row, AtlasUi("season-year"), 18, TerracePlanView.Stock);
        caption.AutowrapMode = TextServer.AutowrapMode.Off;
        caption.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        var picker = new OptionButton { Name = "serrandia-season-year", AccessibilityName = AtlasUi("season-year"),
            TooltipText = AtlasUi("season-year-tip") };
        // Newest first, so the current season is the first choice and earlier years follow in order.
        foreach (var name in years.Reverse())
        {
            picker.AddItem(name == current ? AtlasUi("season-current", name) : name);
            picker.SetItemMetadata(picker.ItemCount - 1, name);
        }
        picker.Select(years.Count - 1 - years.ToList().IndexOf(year));
        picker.ItemSelected += index =>
        {
            var chosen = picker.GetItemMetadata((int)index).AsString();
            _serrandiaReviewYear = chosen == current ? null : chosen;
            ShowSerrandiaYear(country, "serrandia-season-year");
        };
        row.AddChild(picker);
        if (!reviewing) return;
        var back = RoomLink(row, AtlasUi("season-back", current), () =>
        {
            _serrandiaReviewYear = null;
            ShowSerrandiaYear(country, "serrandia-season-year");
        });
        back.Name = "serrandia-season-current";
        back.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        var note = OverviewLabel(_atlasLeagueSheet, AtlasUi("season-review-note", year, current), 17, TerracePlanView.Pencil);
        note.Name = "serrandia-season-review-note";
    }

    private void ShowSerrandiaYear(CountryId country, string focus)
    {
        BuildAtlasLeagueSheet(country);
        FocusAtlas(focus);
    }

    /// <summary>
    /// One recorded division decision with what stands behind each change: the decision record itself, each division's final table
    /// as projected from its played fixtures, the club's last played fixture of that season and the season completion records.
    /// </summary>
    private void SerrandiaMoveNotice(HistoricalEvent record, string heading, string key, bool legacyNames)
    {
        var ids = record.RelatedEntityIds.ToArray();
        var clubs = ids.Skip(8).Select(id => new ClubId(id)).Where(_world.Clubs.ContainsKey).ToArray();
        var decision = clubs.Length == 2 ? (_russian
            ? $"Повышение · {_world.Clubs[clubs[0]].Name}   Выбывание · {_world.Clubs[clubs[1]].Name}"
            : $"Promoted · {_world.Clubs[clubs[0]].Name}   Relegated · {_world.Clubs[clubs[1]].Name}")
            : BiographyText("Both divisions retain their clubs.", "Переходов между дивизионами не было.");
        var notice = Panel(_atlasLeagueSheet, (StyleBox)TerraceKitArt.Skin("museum_label", 14)
            ?? PaperStyle(new Color("d6c6a9"), Burgundy, 14, 8), 1);
        ((Control)notice.GetParent()).Name = key + "-notice";
        BoldLabel(notice, heading, 15, MutedInk).Name = key + "-heading";
        BoldLabel(notice, MatchDate(record.Date), 18, Burgundy).Name = legacyNames ? "serrandia-division-date" : key + "-date";
        EditorialLabel(notice, decision, 24, Ink).Name = legacyNames ? "serrandia-division-movement" : key + "-movement";

        var decidedUpper = ids.Length > 0 ? _world.Seasons.FirstOrDefault(season => season.Id.Value == ids[0]) : null;
        var decidedLower = ids.Length > 1 ? _world.Seasons.FirstOrDefault(season => season.Id.Value == ids[1]) : null;
        var evidence = new VBoxContainer { Name = key + "-evidence" };
        evidence.AddThemeConstantOverride("separation", 2);
        notice.AddChild(evidence);
        if (clubs.Length == 2)
        {
            if (decidedLower is not null) OverviewLabel(evidence, SerrandiaMoveBasis(AtlasUi("move-promoted"), decidedLower, clubs[0]), 16, Ink);
            if (decidedUpper is not null) OverviewLabel(evidence, SerrandiaMoveBasis(AtlasUi("move-relegated"), decidedUpper, clubs[1]), 16, Ink);
        }
        else
        {
            if (decidedUpper is not null && SerrandiaSharedPlace(decidedUpper, top: false) is { } bottom) OverviewLabel(evidence, bottom, 16, Ink);
            if (decidedLower is not null && SerrandiaSharedPlace(decidedLower, top: true) is { } top) OverviewLabel(evidence, top, 16, Ink);
        }

        var links = new HFlowContainer();
        links.AddThemeConstantOverride("h_separation", 10);
        notice.AddChild(links);
        SerrandiaRecordLink(links, record.Id, AtlasUi("decision-record"), key + "-record");
        foreach (var season in new[] { decidedUpper, decidedLower })
            if (season?.CompletionHistoryId is { } completed)
                SerrandiaRecordLink(links, completed, AtlasUi("completion-record", season.CompetitionName, season.Name),
                    $"{key}-completion-{season.Id.Value:N}");
    }

    private void SerrandiaRecordLink(Container parent, EventId record, string text, string name)
    {
        // Only records the selected group may read are offered; the archive would refuse the rest.
        if (_simulator.HistoryTextFor(record, GetSelectedOrganization().Id) is null) return;
        var link = RoomLink(parent, text, () => OpenArchiveRecord(record));
        link.Name = name;
    }

    private IReadOnlyList<Fixture> SerrandiaSeasonFixtures(LeagueSeason season)
    {
        var ids = season.FixtureIds.ToHashSet();
        return _world.Fixtures.Where(fixture => ids.Contains(fixture.Id)).ToList();
    }

    private string SerrandiaMoveBasis(string move, LeagueSeason season, ClubId club)
    {
        var fixtures = SerrandiaSeasonFixtures(season);
        var row = LeagueTable.Project(season, fixtures).FirstOrDefault(item => item.ClubId == club);
        var text = row is null ? $"{move} · {ClubTableName(club)}"
            : AtlasUi("move-basis", move, ClubTableName(club), SerrandiaPosition(row), season.Participants.Count, LeagueEdition(season), row.Points);
        var last = fixtures.Where(fixture => fixture.Result is not null && (fixture.HomeClubId == club || fixture.AwayClubId == club))
            .OrderBy(fixture => fixture.Date).LastOrDefault();
        return last is null ? text : text + "\n" + AtlasUi("move-last-fixture", MatchDate(last.Date), SerrandiaScoreLine(last));
    }

    private string SerrandiaSharedPlace(LeagueSeason season, bool top)
    {
        var rows = LeagueTable.Project(season, SerrandiaSeasonFixtures(season));
        if (rows.Count == 0) return null;
        var position = top ? rows[0].Position : rows[^1].Position;
        var shared = rows.Where(row => row.Position == position).ToList();
        if (shared.Count < 2) return null;
        return AtlasUi(top ? "shared-top" : "shared-bottom", LeagueEdition(season),
            string.Join(", ", shared.Select(row => ClubTableName(row.ClubId))), shared[0].Points);
    }

    private string SerrandiaScoreLine(Fixture fixture) => fixture.Result is { } score
        ? $"{ClubTableName(fixture.HomeClubId)} {score.HomeGoals}–{score.AwayGoals} {ClubTableName(fixture.AwayClubId)}"
        : FixtureLabel(fixture);

    private static string SerrandiaPosition(LeagueStandingRow row) => row.SharedPosition ? $"{row.Position}=" : $"{row.Position}";

    /// <summary>
    /// The selected group's club in the year shown, filed as one card: its place in its own division of that year (projected from the
    /// season's stored fixtures, never beyond the results played), the recorded division decisions that bracket that year, and a way
    /// back to the live campaign week. The club is matched by saved <see cref="ClubId"/> against the participants of the two seasons of
    /// that same year; a decision is used only when its stored season identities are exactly that pair.
    /// </summary>
    private void SerrandiaOwnStanding(LeagueSeason upperYear, LeagueSeason lowerYear, IReadOnlyList<HistoricalEvent> decisions, string current)
    {
        var organization = GetSelectedOrganization();
        var club = organization.ClubId;
        var style = PaperStyle(new Color("ece4d2"), Burgundy, 16, 12);
        style.SetBorderWidthAll(0);
        style.BorderWidthTop = 3;
        var card = Panel(_atlasLeagueSheet, (StyleBox)TerraceKitArt.Skin("document", 14) ?? style, 1);
        card.AddThemeConstantOverride("separation", 4);
        ((Control)card.GetParent()).Name = "season-own-panel";
        BoldLabel(card, AtlasUi("own-heading", OrganizationName(organization.Id), upperYear.Name), 15, MutedInk).Name = "season-own-heading";

        var season = upperYear.Participants.Contains(club) ? upperYear : lowerYear.Participants.Contains(club) ? lowerYear : null;
        var clubName = _world.Clubs.TryGetValue(club, out var ownClub) ? ownClub.Name : null;
        if (season is null || clubName is null)
        {
            OverviewLabel(card, AtlasUi("own-absent", clubName ?? OrganizationName(organization.Id), upperYear.Name), 18, Ink).Name = "season-own-standing";
        }
        else
        {
            var fixtures = SerrandiaSeasonFixtures(season);
            var rows = LeagueTable.Project(season, fixtures);
            var row = rows.First(item => item.ClubId == club);
            var place = AtlasUi(row.SharedPosition ? "own-place-shared" : "own-place", SerrandiaOrdinal(row.Position), rows.Count);
            EditorialLabel(card, place, 32, Ink).Name = "season-own-place";
            BoldLabel(card, AtlasUi("own-standing", clubName, row.Played, row.Points), 19, Ink).Name = "season-own-standing";
            OverviewLabel(card, LeagueEdition(season), 18, Ink).Name = "season-own-division";
            var basis = new List<string>
            {
                season.CompletedOn is { } closed ? AtlasUi("table-final", MatchDate(closed))
                    : AtlasUi("table-partial", fixtures.Count(fixture => fixture.Result is not null), fixtures.Count)
            };
            var level = rows.Where(item => item.Position == row.Position && item.ClubId != club).Select(item => ClubTableName(item.ClubId)).ToList();
            if (row.SharedPosition && level.Count > 0) basis.Add(AtlasUi("own-shared-with", string.Join(", ", level)));
            OverviewLabel(card, string.Join("\n", basis), 16, MutedInk).Name = "season-own-basis";

            var consequence = new List<(string Text, bool DivisionChanged)>();
            var into = decisions.LastOrDefault(record => RelatedAt(record, 2) == upperYear.Id.Value && RelatedAt(record, 3) == lowerYear.Id.Value);
            if (into is not null && SerrandiaOwnMove(into, club) is { } arrived)
            {
                var previous = _world.Seasons.FirstOrDefault(item => item.Id.Value == RelatedAt(into, 0));
                consequence.Add((AtlasUi(arrived ? "own-arrived-promoted" : "own-arrived-relegated", previous?.Name ?? string.Empty,
                    MatchDate(into.Date)), true));
            }
            var after = decisions.LastOrDefault(record => RelatedAt(record, 0) == upperYear.Id.Value && RelatedAt(record, 1) == lowerYear.Id.Value);
            if (after is not null)
            {
                var next = new[] { RelatedAt(after, 2), RelatedAt(after, 3) }
                    .Select(id => _world.Seasons.FirstOrDefault(item => item.Id.Value == id))
                    .FirstOrDefault(item => item is not null && item.Participants.Contains(club));
                var move = SerrandiaOwnMove(after, club);
                if (move.HasValue)
                {
                    var route = next is null ? LeagueEdition(season) : LeagueEdition(season) + " → " + next.DisplayName;
                    consequence.Add((AtlasUi(move.Value ? "own-promoted-after" : "own-relegated-after", upperYear.Name,
                        MatchDate(after.Date), route), true));
                }
                else
                {
                    var retained = next?.DisplayName ?? season.CompetitionName;
                    consequence.Add((AtlasUi(after.RelatedEntityIds.Count >= 10 ? "own-kept-after" : "own-unchanged-after",
                        retained, MatchDate(after.Date)), false));
                }
            }
            if (consequence.Count > 0) Rule(card, RuleInk, 1);
            for (var index = 0; index < consequence.Count; index++)
            {
                var (text, changed) = consequence[index];
                var line = changed ? BoldLabel(card, text, 18, Burgundy) : OverviewLabel(card, text, 18, Ink);
                line.Name = index == 0 ? "season-own-consequence" : "season-own-next-consequence";
                line.SetMeta("division_changed", changed);
            }
        }

        var back = RoomLink(card, AtlasUi("return-week"), OpenCurrentSeasonDesk);
        back.Name = "season-return-week";
        back.TooltipText = AtlasUi("return-week-tip", current ?? upperYear.Name);
    }

    /// <summary>True when the decision promoted the club, false when it relegated it, null when the club was not exchanged.</summary>
    private static bool? SerrandiaOwnMove(HistoricalEvent record, ClubId club) =>
        RelatedAt(record, 8) == club.Value ? true : RelatedAt(record, 9) == club.Value ? false : null;

    private string SerrandiaOrdinal(int position)
    {
        if (_russian) return $"{position}-е";
        var suffix = (position % 100) is >= 11 and <= 13 ? "th" : (position % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
        return $"{position}{suffix}";
    }

    /// <summary>A prior year's roster in final (or, if unfinished, latest) table order, with the date the table was closed.</summary>
    private void SerrandiaReviewTable(HBoxContainer tables, LeagueSeason season)
    {
        if (season is null) return;
        var fixtures = SerrandiaSeasonFixtures(season);
        var list = new VBoxContainer { Name = $"serrandia-review-table-{season.Id.Value:N}", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 2);
        tables.AddChild(list);
        BoldLabel(list, LeagueEdition(season), 19, TerracePlanView.Stock);
        var own = GetSelectedOrganization().ClubId;
        foreach (var row in LeagueTable.Project(season, fixtures))
        {
            var text = AtlasUi("table-row", SerrandiaPosition(row), ClubTableName(row.ClubId), row.Played, row.Points);
            // The group's own club is set in the bold stock ink so the eye finds it in the archived roster.
            if (row.ClubId == own) BoldLabel(list, text, 17, TerracePlanView.Stock);
            else OverviewLabel(list, text, 17, TerracePlanView.Pencil);
        }
        var played = fixtures.Count(fixture => fixture.Result is not null);
        OverviewLabel(list, season.CompletedOn is { } closed ? AtlasUi("table-final", MatchDate(closed))
            : AtlasUi("table-partial", played, fixtures.Count), 15, TerracePlanView.Pencil);
    }

    /// <summary>
    /// The selected group's next matchdays as a route through the atlas: date, host city, side and whether a plan is recorded.
    /// A row whose city is plotted or listed selects that city; the row for the city already shown, or for a host the atlas does
    /// not cover, opens the fixture itself.
    /// </summary>
    private void ShowAtlasTrips(Organization organization, AtlasCity shown)
    {
        ClearChildren(_atlasTrips);
        var trips = _simulator.UpcomingMatchdays(organization.Id).Take(AtlasTripLimit).ToList();
        // Passport marks are per person. The itinerary counts each attended fixture once.
        var visits = _world.PassportStamps.Where(s => s.OrganizationId == organization.Id && s.Venue == MatchdayVenue.Away
                && (shown is null || s.City == shown.Name))
            .GroupBy(s => s.FixtureId).Select(g => (Mark: g.First(), Visitors: g.Count()))
            .OrderByDescending(v => v.Mark.Date).ToArray();
        _atlasTrips.GetParent<Control>().Visible = trips.Count > 0 || visits.Length > 0 && _atlasLayer!=AtlasLayer.Visited;
        if (visits.Length > 0 && _atlasLayer!=AtlasLayer.Visited)
        {
            Rule(_atlasTrips, RuleInk, 1);
            var years = new OptionButton { Name = "atlas-visit-year", FitToLongestItem = true };
            _atlasTrips.AddChild(years);
            foreach (var group in visits.GroupBy(v => v.Mark.Date.Year))
                years.AddItem(BiographyText($"Away visits · {group.Key}  /  {group.Count()}", $"Выезды · {group.Key}  /  {group.Count()}"), group.Key);
            var register = new VBoxContainer { Name = "atlas-ground-register" };
            _atlasTrips.AddChild(register);
            void ShowVisits()
            {
                ClearChildren(register);
                var year = years.GetSelectedId();
                foreach (var v in visits.Where(v => v.Mark.Date.Year == year))
                {
                    var s = v.Mark;
                    var line = $"{OverviewDate(s.Date)}   /   {AtlasCityLabel(s.City)} · {s.Ground}   /   "
                        + BiographyText($"visitors {v.Visitors}", $"ездили {v.Visitors}");
                    var row = AddButton(register, line, () => OpenAtlasFixture(s.FixtureId));
                    row.Name = $"atlas-attended-{s.FixtureId.Value}";
                    row.Alignment = HorizontalAlignment.Left;
                    row.ClipText = true;
                    row.TooltipText = line;
                }
            }
            years.ItemSelected += _ => ShowVisits();
            ShowVisits();
        }
        if (trips.Count == 0) return;

        BoldLabel(_atlasTrips, AtlasUi("trips-title", OrganizationName(organization.Id)), 21, Burgundy);
        Rule(_atlasTrips, Ink, 2);
        var places = _atlasCities.Concat(_atlasDirectoryCities).ToList();
        foreach (var fixture in trips)
        {
            var host = places.FirstOrDefault(place => FixtureIsIn(fixture, place));
            var cityName = host?.Name ?? _world.VenueOf(fixture).City;
            var side = AtlasUi(_simulator.MatchdayVenueFor(organization.Id, fixture.Id) == MatchdayVenue.Away ? "trip-away" : "trip-home");
            var state = _simulator.CancelledMatchdayPlanFor(organization.Id, fixture.Id)?.Cancellation is not null ? AtlasUi("trip-cancelled")
                : _simulator.MatchdayPlanFor(organization.Id, fixture.Id) is not null ? AtlasUi("trip-planned")
                : AtlasUi("trip-open");
            var here = host is not null && host.Name == shown.Name;
            var id = fixture.Id;
            var key = $"world-atlas-trip-{fixture.Id.Value}";
            var row = new Button
            {
                Name = key,
                Text = $"{OverviewDate(fixture.Date)} · {AtlasCityLabel(cityName)} · {side} · {state}",
                ToggleMode = true,
                Alignment = HorizontalAlignment.Left,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                TooltipText = FixtureLabel(fixture)
            };
            row.Icon = ClubBadge(fixture.HomeClubId);
            row.AddThemeConstantOverride("icon_max_width", 26);
            row.AddThemeConstantOverride("h_separation", 12);
            row.SetPressedNoSignal(here);
            row.AddThemeStyleboxOverride("normal", RowStyle(false));
            row.AddThemeStyleboxOverride("hover", RowStyle(true));
            row.AddThemeStyleboxOverride("pressed", RowStyle(true));
            row.AddThemeStyleboxOverride("hover_pressed", RowStyle(true));
            foreach (var colour in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color", "font_focus_color" })
                row.AddThemeColorOverride(colour, Ink);
            row.AddThemeFontSizeOverride("font_size", 18);
            row.Pressed += () =>
            {
                if (host is not null && host.Name != _atlasCity)
                {
                    ChooseAtlasCity(host.Name, id);
                    FocusAtlas(key);
                }
                else OpenAtlasFixture(id);
            };
            _atlasTrips.AddChild(row);
        }
    }

    private void FocusAtlas(string key) => Callable.From(() =>
    {
        if (_atlasRoot.IsVisibleInTree() && _atlasRoot.FindChild(key, true, false) is Control target && target.IsVisibleInTree())
            target.GrabFocus();
    }).CallDeferred();

    /// <summary>Matchday when the selected group has a side in the fixture; otherwise the same fixture selected in the calendar.</summary>
    private void OpenAtlasFixture()
    {
        if (_atlasFixtureId is { } id) OpenAtlasFixture(id);
    }

    private void OpenAtlasFixture(FixtureId id)
    {
        if (_world.Fixtures.All(fixture => fixture.Id != id)) return;
        if (_simulator.MatchdayVenueFor(GetSelectedOrganization().Id, id) is not null)
        {
            OpenMatchday(id);
            return;
        }

        var index = _calendarFixtures.FindIndex(fixture => fixture.Id == id);
        if (index < 0) return;
        _calendarList.Select(index);
        _calendarList.EnsureCurrentIsVisible();
        ShowWorldFixture(index);
        _calendarList.GrabFocus();
        Callable.From(() =>
        {
            if (!_calendarList.IsVisibleInTree()) return;
            _campaignScroll.EnsureControlVisible(_calendarList);
            if (_calendarStamp.GetParent()?.GetParent() is Control ticket) _campaignScroll.EnsureControlVisible(ticket);
        }).CallDeferred();
    }

    private string DefaultAtlasCity()
    {
        var organization = GetSelectedOrganization();
        if (_world.Clubs.TryGetValue(organization.ClubId, out var selectedClub)
            && _atlasDirectoryCities.FirstOrDefault(city => ClubIsIn(selectedClub, city)) is { } foreignHome)
            return foreignHome.Name;
        return DefaultDomesticAtlasCity();
    }

    private string DefaultDomesticAtlasCity()
    {
        var organization = GetSelectedOrganization();
        foreach (var fixture in _simulator.UpcomingMatchdays(organization.Id))
            if (_atlasCities.FirstOrDefault(city => FixtureIsIn(fixture, city)) is { } host)
                return host.Name;
        if (_world.Clubs.TryGetValue(organization.ClubId, out var club) && _atlasCities.FirstOrDefault(city => ClubIsIn(club, city)) is { } own)
            return own.Name;
        return _atlasCities[0].Name;
    }

    private List<AtlasCity> PlottedAtlasCities(IReadOnlyDictionary<string, Vector2> geometry)
    {
        var plotted = new List<AtlasCity>();
        foreach (var (name, point) in geometry)
        {
            if (string.IsNullOrWhiteSpace(name) || !float.IsFinite(point.X) || !float.IsFinite(point.Y)) continue;
            // Exact name, and only in the pilot's domestic country: a modded city of the same name elsewhere is not this point.
            var ids = _world.Cities.Values
                .Where(city => city.CountryId == PilotWorldGeography.DomesticCountry && string.Equals(city.Name, name, StringComparison.Ordinal))
                .Select(city => city.Id)
                .ToHashSet();
            if (ids.Count == 0 && !_world.Clubs.Values.Any(club => !HasVenueLink(club) && string.Equals(club.City, name, StringComparison.Ordinal)))
                continue;
            plotted.Add(new AtlasCity(name, ids, point));
        }
        return plotted.OrderBy(city => city.Point.X).ToList();
    }

    private List<string> UnplottedPlaceNames()
    {
        return _calendarFixtures.Where(fixture => _atlasCities.Concat(_atlasDirectoryCities).All(city => !FixtureIsIn(fixture, city)))
            .Select(fixture => _world.VenueOf(fixture).City)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();
    }

    private bool HasVenueLink(FootballClub club) => club.HomeVenueId is { } id && _world.Venues.ContainsKey(id);

    private bool ClubIsIn(FootballClub club, AtlasCity city) =>
        club.HomeVenueId is { } id && _world.Venues.TryGetValue(id, out var venue)
            ? city.Ids.Contains(venue.CityId)
            : string.Equals(club.City, city.Name, StringComparison.Ordinal);

    private bool FixtureIsIn(Fixture fixture, AtlasCity city)
    {
        if (_world.GroundIdOf(fixture) is { } id && _world.Venues.TryGetValue(id, out var venue)) return city.Ids.Contains(venue.CityId);
        return _world.Clubs.TryGetValue(fixture.HomeClubId, out var host) && string.Equals(host.City, city.Name, StringComparison.Ordinal);
    }

    private string ClubGround(FootballClub club) =>
        _world.HomeGroundOn(club, _world.CurrentDate) is { } id && _world.Venues.TryGetValue(id, out var venue) ? Terrace.Application.PilotNames.Ground(id, venue.Name).In(_russian)
            : string.IsNullOrWhiteSpace(club.Ground) ? null : club.Ground;

    internal static string KnownCityLabel(string name, bool russian) =>
        russian && AtlasText.TryGetValue("city." + name, out var alias) && !string.IsNullOrEmpty(alias.Russian)
            ? alias.Russian : name;

    private string AtlasCityLabel(string name)
    {
        if (!_russian) return name;
        var known = KnownCityLabel(name, true);
        if (known != name) return known;
        if (_world.Cities.Values.FirstOrDefault(c => c.Name == name) is { } place)
        {
            if (_world.RegionFor(place.Id) is { } region) return region.Cities[place.Id.Value];
            // Imported regional packs can precede career registration. Translate the known city
            // identifier without assigning its inhabitants to a league or changing historical data.
            if (_world.CircuitOrigin == null && CityJourneyRegistry.Covers(_world))
                foreach (var key in new[] { "terrace-rhine", "terrace-danube", "terrace-berezina", "terrace-neretva", "terrace-ibai", "terrace-firth", "terrace-lough", "terrace-drini", "terrace-lana", "terrace-mesaoria", "terrace-turna", "terrace-vatra", "terrace-filigrana", "terrace-carmel", "terrace-varzea", "terrace-zellij" })
                    if (CircuitRegister.For(key).Regions[0].Cities.TryGetValue(place.Id.Value, out var label))
                        return label;
        }
        return name;
    }

    private string AtlasUi(string key, params object[] args) => LocalText(AtlasText, key, args);

    private static readonly IReadOnlyDictionary<string, (string English, string Russian)> AtlasText =
        new Dictionary<string, (string English, string Russian)>(StringComparer.Ordinal)
        {
            ["title"] = ("Host cities", "Города матчей"),
            ["canvas-scope"] = ("European Russia and the Urals · Natural Earth", "Европейская часть России и Урал · Natural Earth"),
            ["foreign-directory"] = ("Domestic map", "Карта внутренней лиги"),
            ["norhaven-league"] = ("Norhaven League", "Лига Норхейвена"),
            ["veyland-directory"] = ("Domestic map", "Карта страны пилотной лиги"),
            ["veyland-league"] = ("Veyland · upcoming fixtures", "Вейланд · ближайшие матчи"),
            ["no-country-fixtures"] = ("No upcoming fixtures here.", "Здесь пока нет ближайших матчей."),
            ["unplotted"] = ("Other host cities in the calendar: {0}.", "Другие города матчей в календаре: {0}."),
            ["select-tip"] = ("Show {0} beside the map", "Показать: {0}"),
            ["clubs"] = ("Clubs", "Клубы"),
            ["no-clubs"] = ("No club is based here.", "Своего клуба здесь нет."),
            ["club-ground"] = ("{0}, {1}", "{0}, {1}"),
            ["groups"] = ("Groups", "Группы"),
            ["no-groups"] = ("No supporter group follows a club from here.", "Групп болельщиков местных клубов нет."),
            ["group-yours"] = ("{0} (selected)", "{0} (выбрана)"),
            ["group-based"] = ("{0}, based in {1}", "{0}, база: {1}"),
            ["home-city"] = ("Home city of {0}.", "Родной город группы {0}."),
            ["next"] = ("NEXT FIXTURE HERE", "БЛИЖАЙШИЙ МАТЧ ЗДЕСЬ"),
            ["none"] = ("No unplayed fixture is scheduled in this city.", "Несыгранных матчей в этом городе нет."),
            ["ground-round"] = ("{0} · {1}", "{0} · {1}"),
            ["round"] = ("{0}, round {1}", "{0}, тур {1}"),
            ["national"] = ("National friendly", "Товарищеский матч сборных"),
            ["exchange"] = ("Club exchange", "Клубный обмен"),
            ["for-home"] = ("Home fixture for {0}.", "Домашний матч для группы {0}."),
            ["for-away"] = ("Away trip for {0}.", "Выезд для группы {0}."),
            ["for-none"] = ("{0} has no side in this fixture.", "Группа {0} в этом матче не участвует."),
            ["planned"] = (" A matchday plan is recorded.", " План на матч уже записан."),
            ["later"] = ("Unplayed fixtures here after this one: {0}.", "Ещё матчей здесь после этого: {0}."),
            ["own-trip"] = ("Your away fixture · {0} · {1}", "Ваш выезд · {0} · {1}"),
            ["open-matchday"] = ("Open in Matchday", "Открыть день матча"),
            ["open-calendar"] = ("Show in the calendar", "Показать в календаре"),
            ["no-fixture-button"] = ("No fixture to open", "Матча нет"),
            ["recorded-here"] = ("On record in this city", "В записях об этом городе"),
            ["trips-title"] = ("Next matchdays for {0}", "Ближайшие матчи группы {0}"),
            ["trip-home"] = ("home", "дома"),
            ["trip-away"] = ("away", "выезд"),
            ["trip-planned"] = ("plan recorded", "план записан"),
            ["trip-cancelled"] = ("travel cancelled", "поездка отменена"),
            ["trip-open"] = ("no plan yet", "плана пока нет"),
            ["week-book"] = ("This week's book", "Недельник на эту неделю"),
            ["week-book-tip"] = ("Open the group's week book on the current week", "Открыть недельник объединения на текущей неделе"),
            ["season-year"] = ("Season", "Сезон"),
            ["season-year-tip"] = ("Review an earlier season's rosters and moves; the campaign is not changed",
                "Просмотр составов и переходов прошлого сезона; кампания не меняется"),
            ["season-current"] = ("{0} · current", "{0} · текущий"),
            ["season-back"] = ("Back to {0}", "Вернуться к {0}"),
            ["season-review-note"] = ("Reviewing the {0} season from the record. The current campaign ({1}) is unchanged.",
                "Просмотр сезона {0} по записям. Текущая кампания ({1}) не меняется."),
            ["moves-into"] = ("Moves into {0}", "Переходы перед сезоном {0}"),
            ["moves-after"] = ("Moves after {0}", "Переходы по итогам сезона {0}"),
            ["founding-rosters"] = ("{0} opened with the founding rosters; no earlier division decision exists.",
                "Сезон {0} открылся стартовыми составами; более раннего решения о дивизионах нет."),
            ["no-moves-after"] = ("No division decision has been recorded after {0} yet.", "Решения о дивизионах после сезона {0} пока не записано."),
            ["move-promoted"] = ("Promoted", "Повышение"),
            ["move-relegated"] = ("Relegated", "Выбывание"),
            ["move-basis"] = ("{0} · {1}: place {2} of {3} in {4}, {5} pts", "{0} · {1}: место {2} из {3}, {4}, очков: {5}"),
            ["move-last-fixture"] = ("Last match {0}: {1}", "Последний матч {0}: {1}"),
            ["shared-top"] = ("{0}: first place shared by {1} on {2} pts", "{0}: первое место делят {1}, очков: {2}"),
            ["shared-bottom"] = ("{0}: last place shared by {1} on {2} pts", "{0}: последнее место делят {1}, очков: {2}"),
            ["decision-record"] = ("Division decision record", "Запись о решении по дивизионам"),
            ["completion-record"] = ("{0} {1} final table record", "Итоговая таблица: {0} {1}"),
            ["table-row"] = ("{0}. {1} · {2} played · {3} pts", "{0}. {1} · игр: {2} · очков: {3}"),
            ["table-final"] = ("Final table closed {0}", "Таблица закрыта {0}"),
            ["table-partial"] = ("Table after {0} of {1} fixtures", "Таблица после {0} из {1} матчей"),
            ["live-fixtures"] = ("Next fixtures in the current campaign", "Ближайшие матчи текущей кампании"),
            ["own-heading"] = ("Club of {0} · {1}", "Клуб группы {0} · {1}"),
            ["own-absent"] = ("{0} is on neither Serrandian roster for {1}.", "{0}: нет ни в одном составе Серрандии за {1}."),
            ["own-place"] = ("{0} of {1}", "{0} место из {1}"),
            ["own-place-shared"] = ("joint {0} of {1}", "{0} место из {1}, поровну"),
            ["own-standing"] = ("{0} · {1} played · {2} pts", "{0} · игр: {1} · очков: {2}"),
            ["own-shared-with"] = ("Level on every criterion with {0}.", "Все показатели равны с: {0}."),
            ["own-arrived-promoted"] = ("Arrived promoted after {0} · decided {1}", "Поднялся по итогам сезона {0} · решение {1}"),
            ["own-arrived-relegated"] = ("Arrived relegated after {0} · decided {1}", "Опустился по итогам сезона {0} · решение {1}"),
            ["own-promoted-after"] = ("Promoted after {0} · decided {1}: {2}", "Повышение по итогам сезона {0} · решение {1}: {2}"),
            ["own-relegated-after"] = ("Relegated after {0} · decided {1}: {2}", "Выбывание по итогам сезона {0} · решение {1}: {2}"),
            ["own-kept-after"] = ("Stayed in {0} · decided {1}", "Остался в {0} · решение {1}"),
            ["own-unchanged-after"] = ("Stayed in {0} · tied places, no exchange · {1}",
                "Остался в {0} · обмена не было из-за равенства показателей · {1}"),
            ["return-week"] = ("Back to the current week", "К текущей неделе"),
            ["return-week-tip"] = ("Open the campaign's current week ({0}); the season review changes nothing.",
                "Открыть текущую неделю кампании ({0}); просмотр сезона ничего не меняет."),
            ["city.Moscow"] = ("Moscow", "Москва"),
            ["city.Saint Petersburg"] = ("Saint Petersburg", "Санкт-Петербург"),
            ["city.Kazan"] = ("Kazan", "Казань"),
            ["city.Yekaterinburg"] = ("Yekaterinburg", "Екатеринбург"),
            ["city.Kalinovka"] = ("Kalinovka", "Калиновка"),
            ["city.Northport"] = ("Northport", "Нортпорт")
        };
}
