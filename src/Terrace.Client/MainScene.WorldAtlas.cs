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
    private Label _atlasCityTitle = null!;
    private Label _atlasHomeMark = null!;
    private VBoxContainer _atlasFacts = null!;
    private VBoxContainer _atlasTrips = null!;
    private const int AtlasTripLimit = 5;
    private Label _atlasFixtureDate = null!;
    private Label _atlasFixtureTitle = null!;
    private Label _atlasFixtureDetail = null!;
    private Button _atlasFixtureButton = null!;
    private Button _atlasAwayButton = null!;
    private FixtureId? _atlasAwayFixture;
    private Label _atlasUnplotted = null!;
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
        _atlasLayerLegend.AddThemeColorOverride("font_color", TerracePlanView.Pencil);
        var spread = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        spread.AddThemeConstantOverride("separation", 0);
        _atlasRoot.AddChild(spread);

        _atlasView = new PilotAtlasView
        {
            Name = "world-atlas-map",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 2.8f,
            ScopeCaption = AtlasUi("canvas-scope"),
            ChooseTip = label => AtlasUi("select-tip", label)
        };
        _atlasView.PlaceChosen += ChooseAtlasCity;
        spread.AddChild(_atlasView);
        _atlasView.SetMap(PilotAtlasData.Bounds, PilotAtlasData.Land);
        _atlasLeagueSheet = Panel(spread, (StyleBox)TerraceKitArt.Skin("panel_dark", 16) ?? PlanSpreadStyle(), 2.45f);
        ((Control)_atlasLeagueSheet.GetParent()).Hide();

        // The inspector reads as a filed sheet beside the map: burgundy spine, city, then what the campaign records there.
        var inspector = new PanelContainer
        {
            Name = "world-atlas-inspector", SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(310, 0)
        };
        using var spine = PaperStyle(Sheet, Burgundy, 22, 18);
        spine.SetBorderWidthAll(0);
        spine.BorderWidthLeft = 4;
        inspector.AddThemeStyleboxOverride("panel", spine);
        spread.AddChild(inspector);
        var sheet = new VBoxContainer();
        sheet.AddThemeConstantOverride("separation", 8);
        inspector.AddChild(sheet);
        _atlasDirectory = new OptionButton { Name = "world-atlas-city-directory", ClipText = true, FitToLongestItem = false };
        _atlasDirectory.ItemSelected += index =>
        {
            if (index > 0) ChooseAtlasCity(_atlasDirectoryCities[(int)index - 1].Name);
            else ChooseAtlasCity(DefaultDomesticAtlasCity());
        };
        sheet.AddChild(_atlasDirectory);
        _atlasCityTitle = EditorialLabel(sheet, string.Empty, 34, Ink);
        _atlasCityTitle.Name = "world-atlas-city-title";
        _atlasHomeMark = BoldLabel(sheet, string.Empty, 18, Burgundy);
        _atlasHomeMark.Name = "world-atlas-home";
        _atlasHomeMark.Hide();

        // The one decision a city offers, set apart as a ticket: the next unplayed fixture and where it leads.
        var ticket = new PanelContainer { Name = "world-atlas-next", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var ticketStyle = PaperStyle(new Color("ece4d2"), Burgundy, 16, 12);
        ticketStyle.SetBorderWidthAll(0);
        ticketStyle.BorderWidthTop = 3;
        TerracePresentation.UseStyle(ticket, "panel", (StyleBox)TerraceKitArt.Skin("document", 14) ?? ticketStyle);
        sheet.AddChild(ticket);
        var next = new VBoxContainer();
        next.AddThemeConstantOverride("separation", 4);
        ticket.AddChild(next);
        OverviewLabel(next, AtlasUi("next"), 16, MutedInk);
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

        // What the campaign records in the city, read after the decision.
        BoldLabel(sheet, AtlasUi("recorded-here"), 17, MutedInk);
        _atlasFacts = new VBoxContainer();
        _atlasFacts.AddThemeConstantOverride("separation", 6);
        _atlasLayerFacts = new VBoxContainer { Name = "atlas-layer-records" };
        sheet.AddChild(_atlasLayerFacts);
        sheet.AddChild(_atlasFacts);

        // The selected group's own matchdays as a route: each row selects its host city on the map.
        _atlasTrips = new VBoxContainer { Name = "world-atlas-trips" };
        _atlasTrips.AddThemeConstantOverride("separation", 4);
        sheet.AddChild(_atlasTrips);


        _atlasUnplotted = OverviewLabel(_atlasRoot, string.Empty, 18, MutedInk);
        _atlasUnplotted.Name = "world-atlas-unplotted";
        // Hidden until a refresh finds geometry and at least one matching city: no empty canvas without data.
        _atlasRoot.Visible = false;
    }

    private void RefreshWorldAtlas()
    {
        _atlasFixtureId = null;
        _atlasAwayFixture = null;
        _atlasAwayButton.Hide();
        _atlasCities = _atlasView.HasMap ? PlottedAtlasCities(PilotAtlasData.Cities) : [];
        var norhaven = NorhavenLeague.IsEnrolled(_world);
        var directoryCountries = RegionalLeagueCatalog.Enrolled(_world).Select(league => league.Country).ToHashSet();
        if (VeylandLeague.IsEnrolled(_world)) directoryCountries.Add(InternationalExchangeCatalogue.VeylandCountry);
        if (norhaven) directoryCountries.Add(PilotWorldGeography.Norhaven);
        _atlasDirectoryCities = _world.Cities.Values.Where(city => directoryCountries.Contains(city.CountryId))
            .OrderBy(city => city.Name, StringComparer.Ordinal)
            .Select(city => new AtlasCity(city.Name, new HashSet<CityId> { city.Id }, Vector2.Zero)).ToList();
        _atlasRoot.Visible = _atlasCities.Count > 0;
        if (_atlasCities.Count == 0) return;

        _atlasDirectory.Clear();
        _atlasDirectory.AddItem(AtlasUi(norhaven ? "foreign-directory" : "veyland-directory"));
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

    private void ChooseAtlasCity(string name) => ChooseAtlasCity(name, null);

    private void ChooseAtlasCity(string name, FixtureId? preferredFixture)
    {
        var directoryIndex = _atlasDirectoryCities.FindIndex(city => city.Name == name);
        if (directoryIndex < 0 && _atlasCities.All(city => city.Name != name)) return;
        _atlasCity = name;
        _atlasPreferredFixture = preferredFixture;
        _atlasView.Select(name);
        _atlasDirectory.Select(directoryIndex + 1);
        ShowAtlasCity();
    }

    private void ShowAtlasCity()
    {
        var city = _atlasCities.Concat(_atlasDirectoryCities).FirstOrDefault(item => item.Name == _atlasCity);
        ClearChildren(_atlasFacts);
        ClearChildren(_atlasTrips);
        _atlasHomeMark.Hide();
        _atlasFixtureId = null;
        if (city is null) return;
        var foreign = _atlasDirectoryCities.Contains(city);
        _atlasView.Visible = !foreign;
        ((Control)_atlasLeagueSheet.GetParent()).Visible = foreign;
        if (foreign) BuildAtlasLeagueSheet(_world.Cities[city.Ids.Single()].CountryId);

        var organization = GetSelectedOrganization();
        _atlasCityTitle.Text = AtlasCityLabel(city.Name);
        ShowAtlasLayer(city, organization);

        var clubs = _world.Clubs.Values
            .Where(club => club.Id != PilotWorldGeography.DomesticSelect && club.Id != PilotWorldGeography.NorhavenSelect && ClubIsIn(club, city))
            .OrderBy(club => club.Name, StringComparer.Ordinal)
            .ToList();
        FieldLine(_atlasFacts, AtlasUi("clubs"), clubs.Count == 0 ? AtlasUi("no-clubs")
            : string.Join("\n", clubs.Select(club => ClubGround(club) is { } ground ? AtlasUi("club-ground", club.Name, ground) : club.Name)));

        var clubIds = clubs.Select(club => club.Id).ToHashSet();
        var groups = _world.Organizations.Values
            .Where(group => clubIds.Contains(group.ClubId) || string.Equals(group.Locality, city.Name, StringComparison.Ordinal))
            .OrderBy(group => group.Id == organization.Id ? 0 : 1).ThenBy(group => group.Name, StringComparer.Ordinal)
            .ToList();
        FieldLine(_atlasFacts, AtlasUi("groups"), groups.Count == 0 ? AtlasUi("no-groups") : string.Join("\n", groups.Select(group =>
        {
            var text = group.Locality is { } locality && !string.Equals(locality, city.Name, StringComparison.Ordinal)
                ? AtlasUi("group-based", group.Name, AtlasCityLabel(locality))
                : group.Name;
            return group.Id == organization.Id ? AtlasUi("group-yours", text) : text;
        })));
        var homeHere = organization.Locality is { } home
            ? string.Equals(home, city.Name, StringComparison.Ordinal)
            : clubIds.Contains(organization.ClubId);
        _atlasHomeMark.Text = homeHere ? AtlasUi("home-city", organization.Name) : string.Empty;
        _atlasHomeMark.Visible = homeHere;
        ShowAtlasTrips(organization, city);

        var fixtures = _world.Fixtures
            .Where(fixture => fixture.Result is null && fixture.Date >= _world.CurrentDate && FixtureIsIn(fixture, city))
            .OrderBy(fixture => fixture.Date)
            .ToList();
        var next = fixtures.FirstOrDefault(item => item.Id == _atlasPreferredFixture) ?? fixtures.FirstOrDefault();
        _atlasFixtureId = next?.Id;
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
        var ground = _world.VenueOf(next).Ground;
        if (_simulator.SeasonRoundOf(next.Id) is { } placement)
            lines.Add(AtlasUi("ground-round", ground, AtlasUi("round", placement.Season.CompetitionName, placement.Round)));
        else if (next.Kind != FootballFixtureKind.Club)
            lines.Add(AtlasUi("ground-round", ground, AtlasUi(next.Kind == FootballFixtureKind.NationalFriendly ? "national" : "exchange")));
        else
            lines.Add(ground);

        var venue = _simulator.MatchdayVenueFor(organization.Id, next.Id);
        var implication = venue switch
        {
            MatchdayVenue.Home => AtlasUi("for-home", organization.Name),
            MatchdayVenue.Away => AtlasUi("for-away", organization.Name),
            _ => AtlasUi("for-none", organization.Name)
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
            _atlasAwayButton.TooltipText = _world.VenueOf(ownAway).Ground;
        }

    }

    private void BuildAtlasLeagueSheet(CountryId country)
    {
        ClearChildren(_atlasLeagueSheet);
        var regional = RegionalLeagueCatalog.Enrolled(_world).FirstOrDefault(league => league.Country == country);
        var heading = regional is null ? AtlasUi(country == PilotWorldGeography.Norhaven ? "norhaven-league" : "veyland-league")
            : $"{regional.CountryName} · {regional.Name}";
        if (SerrandiaPyramid.IsEnrolled(_world) && regional?.Competition == SerrandiaPyramid.Upper)
            BuildSerrandiaRailSheet(country);
        else EditorialLabel(_atlasLeagueSheet, heading, 33, TerracePlanView.Stock);
        var upcoming = _world.Fixtures.Where(fixture => fixture.Result is null && fixture.Date >= _world.CurrentDate
                && _world.CountryOf(fixture)?.Id == country)
            .OrderBy(fixture => fixture.Date).ThenBy(fixture => fixture.Id.Value).Take(4).ToList();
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

    private void BuildSerrandiaRailSheet(CountryId country)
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

        var last = _world.History.LastOrDefault(record => record.Type == SerrandiaPyramid.DecisionHistoryType);
        if (last is not null)
        {
            var clubs = last.RelatedEntityIds.Skip(8).Select(id => new ClubId(id)).Where(_world.Clubs.ContainsKey).ToArray();
            var decision = clubs.Length == 2 ? (_russian
                ? $"Повышение · {_world.Clubs[clubs[0]].Name}   Выбывание · {_world.Clubs[clubs[1]].Name}"
                : $"Promoted · {_world.Clubs[clubs[0]].Name}   Relegated · {_world.Clubs[clubs[1]].Name}")
                : BiographyText("Both divisions retain their clubs.", "Переходов между дивизионами не было.");
            var notice = Panel(_atlasLeagueSheet, (StyleBox)TerraceKitArt.Skin("museum_label", 14)
                ?? PaperStyle(new Color("d6c6a9"), Burgundy, 14, 8), 1);
            BoldLabel(notice, MatchDate(last.Date), 18, Burgundy).Name = "serrandia-division-date";
            EditorialLabel(notice, decision, 24, Ink).Name = "serrandia-division-movement";
        }
        var tables = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        tables.AddThemeConstantOverride("separation", 20);
        _atlasLeagueSheet.AddChild(tables);
        foreach (var group in _world.Seasons.Where(season => season.CompetitionId == SerrandiaPyramid.Upper
            || season.CompetitionId == SerrandiaPyramid.Lower).GroupBy(season => season.CompetitionId))
        {
            var season = group.Last();
            var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            tables.AddChild(list);
            BoldLabel(list, season.CompetitionName, 19, TerracePlanView.Stock);
            OverviewLabel(list, string.Join(" · ", season.Participants.Select(club => _world.Clubs[club].Name)), 17, TerracePlanView.Pencil);
        }
        var rule = BiographyText("The inland champion exchanges places with the bottom coast club. A shared place keeps both in their division.",
            "Победитель второго дивизиона меняется местами с последним клубом первого. При полностью равных показателях составы сохраняются.");
        OverviewLabel(_atlasLeagueSheet, rule, 17, TerracePlanView.Pencil).Name = "serrandia-division-rule";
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
        _atlasTrips.Visible = trips.Count > 0;
        if (trips.Count == 0) return;

        Rule(_atlasTrips, RuleInk, 1);
        BoldLabel(_atlasTrips, AtlasUi("trips-title", organization.Name), 17, MutedInk);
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
        club.HomeVenueId is { } id && _world.Venues.TryGetValue(id, out var venue) ? venue.Name
            : string.IsNullOrWhiteSpace(club.Ground) ? null : club.Ground;

    private string AtlasCityLabel(string name) =>
        _russian && AtlasText.TryGetValue("city." + name, out var alias) && !string.IsNullOrEmpty(alias.Russian) ? alias.Russian : name;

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
            ["city.Moscow"] = ("Moscow", "Москва"),
            ["city.Saint Petersburg"] = ("Saint Petersburg", "Санкт-Петербург"),
            ["city.Kazan"] = ("Kazan", "Казань"),
            ["city.Yekaterinburg"] = ("Yekaterinburg", "Екатеринбург"),
            ["city.Kalinovka"] = ("Kalinovka", "Калиновка"),
            ["city.Northport"] = ("Northport", "Нортпорт")
        };
}
