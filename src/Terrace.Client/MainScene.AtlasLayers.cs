using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private enum AtlasLayer { Cities, Clubs, Groups, Grounds, Planned, Visited, Relationships, Competitions, History }
    private AtlasLayer _atlasLayer;
    private Label _atlasLayerLegend;
    private VBoxContainer _atlasLayerFacts;
    private readonly Dictionary<string, IReadOnlyList<string>> _atlasRecords = new(StringComparer.Ordinal);

    private string AtlasLayerName(AtlasLayer layer) => layer switch
    {
        AtlasLayer.Clubs => BiographyText("Clubs", "Клубы"), AtlasLayer.Groups => BiographyText("Groups", "Группы"),
        AtlasLayer.Grounds => BiographyText("Grounds", "Стадионы"), AtlasLayer.Planned => BiographyText("Booked travel", "Запланированные выезды"),
        AtlasLayer.Visited => BiographyText("Recorded visits", "Посещённые места"), AtlasLayer.Relationships => BiographyText("Known ties", "Известные связи"),
        AtlasLayer.Competitions => BiographyText("Competitions", "Турниры"), AtlasLayer.History => BiographyText("History", "История"),
        _ => BiographyText("Cities", "Города")
    };

    private void BuildAtlasLayers(VBoxContainer canvas)
    {
        var tools = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        tools.AddThemeConstantOverride("separation", 14);
        canvas.AddChild(tools);
        var selector = new OptionButton { Name = "world-atlas-layer" };
        foreach (var layer in Enum.GetValues<AtlasLayer>()) selector.AddItem(AtlasLayerName(layer), (int)layer);
        selector.Select((int)_atlasLayer);
        tools.AddChild(selector);
        _atlasLayerLegend = OverviewLabel(tools, string.Empty, 17, MutedInk);
        _atlasLayerLegend.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _atlasLayerLegend.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        var zoom = new HBoxContainer { Name = "atlas-zoom" };
        tools.AddChild(zoom);
        AddButton(zoom, "−", () => ZoomActiveAtlas(1 / 1.5f)).Name = "atlas-zoom-out";
        AddButton(zoom, "+", () => ZoomActiveAtlas(1.5f)).Name = "atlas-zoom-in";
        AddButton(zoom, "1:1", () => ZoomActiveAtlas(0)).Name = "atlas-zoom-reset";
        selector.ItemSelected += index =>
        {
            _atlasLayer = (AtlasLayer)selector.GetItemId((int)index);
            if (_atlasCities.Count > 0)
            {
                PaintAtlasLayer();
                ShowAtlasCity();
                if (_atlasLayer != AtlasLayer.Cities && _seasonDesk.GetParent() == _atlasSide)
                    _atlasSide.MoveChild(_seasonDesk, -1);
                else ShowSeasonColumn();
            }
        };
    }

    private IReadOnlyList<string> AtlasLayerItems(AtlasCity city, Organization group)
    {
        if (_atlasLayer == AtlasLayer.Cities) return Array.Empty<string>();
        if (_atlasRecords.TryGetValue(city.Name, out var cached)) return cached;
        var clubs = _world.Clubs.Values.Where(club => club.Id != PilotWorldGeography.DomesticSelect && club.Id != PilotWorldGeography.NorhavenSelect && ClubIsIn(club, city)).ToArray();
        var clubIds = clubs.Select(club => club.Id).ToHashSet();
        var organizations = _world.Organizations.Values.Where(item => item.Locality == city.Name || (item.Locality is null && clubIds.Contains(item.ClubId))).ToArray();
        var needsFixtures = _atlasLayer is AtlasLayer.Planned or AtlasLayer.Visited or AtlasLayer.Competitions or AtlasLayer.History;
        var fixtures = needsFixtures ? _world.Fixtures.Where(fixture => FixtureIsIn(fixture, city)).ToArray() : [];
        var fixtureIds = fixtures.Select(fixture => fixture.Id).ToHashSet();
        IEnumerable<string> values = _atlasLayer switch
        {
            AtlasLayer.Clubs => clubs.Select(item => item.Name),
            AtlasLayer.Groups => organizations.Select(item => item.Name),
            AtlasLayer.Grounds => clubs.Select(ClubGround).OfType<string>(),
            AtlasLayer.Planned => _world.MatchdayPlans.Where(plan => plan.OrganizationId == group.Id && plan.Cancellation is null &&
                plan.Venue == MatchdayVenue.Away && fixtures.Any(f => f.Id == plan.FixtureId && f.Result is null && f.Date >= _world.CurrentDate))
                .Select(plan => fixtures.First(item => item.Id == plan.FixtureId)).Select(item => $"{OverviewDate(item.Date)} · {FixtureLabel(item)}"),
            AtlasLayer.Visited => _world.PassportStamps.Where(stamp => stamp.OrganizationId == group.Id && fixtureIds.Contains(stamp.FixtureId))
                .Select(stamp => $"{OverviewDate(stamp.Date)} · {stamp.Ground}"),
            AtlasLayer.Relationships => organizations.Where(item => item.Id != group.Id)
                .Select(item => RelationshipMapNode(_simulator.ViewIceberg(group.Id, item.Id))).OfType<RelationshipNetworkView.Node>()
                .Select(item => $"{item.Title} · {item.TierLabel}"),
            AtlasLayer.Competitions => _world.Seasons.Where(season => season.FixtureIds.Any(fixtureIds.Contains)).Select(season => season.CompetitionName),
            AtlasLayer.History => AtlasVisibleCityHistory(city, group, fixtureIds, clubIds),
            _ => Array.Empty<string>()
        };
        return _atlasRecords[city.Name] = values.Distinct(StringComparer.Ordinal).ToList();
    }

    private IEnumerable<string> AtlasVisibleCityHistory(AtlasCity city, Organization group, HashSet<FixtureId> fixtures, HashSet<ClubId> clubs)
    {
        var ids = fixtures.Select(item => item.Value).Concat(clubs.Select(item => item.Value)).Concat(city.Ids.Select(item => item.Value)).ToHashSet();
        var linked = _world.History.Where(record => record.RelatedEntityIds.Any(ids.Contains)).Select(record => record.Id).ToHashSet();
        return _simulator.VisibleHistory(group.Id).Where(record => linked.Contains(record.Id))
            .OrderByDescending(record => record.Date).Take(20).Select(record => $"{OverviewDate(record.Date)} · {record.Text}");
    }

    private void PaintAtlasLayer()
    {
        _atlasRecords.Clear();
        var group = GetSelectedOrganization();
        var home = _atlasCities.FirstOrDefault(city => group.Locality is { } seat ? seat == city.Name
            : _world.Clubs.TryGetValue(group.ClubId, out var club) && ClubIsIn(club, city));
        var links = new List<PilotAtlasView.Link>();
        var places = new List<PilotAtlasView.Place>();
        // Use the group's public fixture book, never the other groups' private travel plans.
        var upcoming = _atlasLayer == AtlasLayer.Cities ? _world.Fixtures
            .Where(item => item.Result is null && item.Date >= _world.CurrentDate && _world.SupporterVenueOf(group, item) is not null)
            .OrderBy(item => item.Date).ThenBy(item => item.Id.Value).ToArray() : [];
        var visits = _atlasLayer == AtlasLayer.Cities
            ? _world.PassportStamps.Where(s => s.OrganizationId == group.Id)
                .Select(s => (s.City, s.FixtureId)).Distinct().ToLookup(s => s.City)
            : null;
        foreach (var city in _atlasCities)
        {
            var next = Array.Find(upcoming, item => FixtureIsIn(item, city));
            var entries = AtlasLayerItems(city, group);
            var active = entries.Count > 0;
            if (home is not null && home != city && active && _atlasLayer is AtlasLayer.Planned or AtlasLayer.Visited)
                links.Add(new PilotAtlasView.Link(home.Name, city.Name, _atlasLayer == AtlasLayer.Planned
                    ? PilotAtlasView.LinkKind.Booked : PilotAtlasView.LinkKind.Played));
            if (city != home && home != null && next != null)
            {
                var paid = _world.MatchdayPlans.Any(p => p.OrganizationId == group.Id && p.FixtureId == next.Id
                    && p.Cancellation == null && p.Venue == MatchdayVenue.Away);
                links.Add(new PilotAtlasView.Link(home.Name, city.Name, paid ? PilotAtlasView.LinkKind.Booked : PilotAtlasView.LinkKind.Open));
            }
            var residents = _world.Clubs.Values.Where(c => c.Id != PilotWorldGeography.DomesticSelect
                && c.Id != PilotWorldGeography.NorhavenSelect && ClubIsIn(c, city)).Take(2).ToArray();
            places.Add(new PilotAtlasView.Place(city.Name, AtlasCityLabel(city.Name), city.Point)
            {
                Club = residents.Length == 1 && _atlasLayer is AtlasLayer.Cities or AtlasLayer.Clubs ? ClubBadge(residents[0].Id) : null,
                Home = city == home, Visited = _atlasLayer == AtlasLayer.Visited && active,
                Visits = visits?[city.Name].Count() ?? 0,
                Tag = _atlasLayer == AtlasLayer.Cities && next is not null ? next.Date.ToString("dd.MM", UiCulture) : !active ? "" : entries.Count.ToString(UiCulture),
                Tip = _atlasLayer == AtlasLayer.Cities && next is not null ? $"{AtlasCityLabel(city.Name)} · {MatchDate(next.Date)}\n{FixtureLabel(next)}"
                    : _atlasLayer == AtlasLayer.Cities ? null : $"{AtlasCityLabel(city.Name)} · {AtlasLayerName(_atlasLayer)}: {entries.Count}"
            });
        }
        ClearChildren(_atlasDepartures);
        // Keep only verified destinations here. The directory still opens unplotted league sheets.
        var journeys = upcoming.Select(f => (Fixture: f, City: _atlasCities.FirstOrDefault(c => FixtureIsIn(f, c))))
            .Where(item => item.City != null && item.City != home).Take(3).ToArray();
        _atlasDepartures.Visible = journeys.Length > 0;
        if (_atlasDepartures.Visible)
        {
            PressBand(_atlasDepartures, BiographyText("Next destinations", "Ближайшие выезды"));
            foreach (var (fixture, city) in journeys)
            {
                var place = _world.VenueOf(fixture);
                var go = RoomLink(_atlasDepartures,
                    MatchDate(fixture.Date) + "     " + AtlasCityLabel(city.Name) + "   /   " + place.Ground,
                    () =>
                    {
                        ChooseAtlasCity(city.Name, fixture.Id);
                        _campaignScroll.ScrollVertical = 0;
                    }, arrow: false);
                go.Name = "atlas-departure-" + fixture.Id.Value.ToString("N");
                var paid = _world.MatchdayPlans.FirstOrDefault(p => p.OrganizationId == group.Id
                    && p.FixtureId == fixture.Id && p.Cancellation == null && p.Venue == MatchdayVenue.Away);
                var trip = _simulator.RegionalJourneyFor(group.Id, fixture.Id);
                var state = paid != null ? OptionLabel(paid.OptionId) + " · " + Money(paid.Cost)
                    : BiographyText("Unbooked", "Без брони");
                go.Text += "     ·     " + state;
                go.ClipText = true;
                go.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
                go.Icon = ClubBadge(fixture.HomeClubId);
                go.AddThemeConstantOverride("icon_max_width", 32);
                go.TooltipText = go.Text + "\n" + FixtureLabel(fixture);
                if (trip != null)
                    go.TooltipText += BiographyText($" · {trip.Kilometres} km · {TravelDuration(trip.Minutes)} each way",
                        $" · {trip.Kilometres} км · {TravelDuration(trip.Minutes)} в одну сторону");
                go.Alignment = HorizontalAlignment.Left;
                go.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            }
        }
        _atlasView.SetPlaces(places, _atlasCity);
        _atlasView.SetLinks(links);
        _atlasLayerLegend.Text = _atlasLayer switch
        {
            AtlasLayer.Cities => BiographyText("Square · base   /   Date · next match here   /   Solid · booked   /   Dotted · unbooked",
                "Квадрат · база   /   Дата · ближайший матч здесь   /   Сплошная · бронь   /   Пунктир · без брони"),
            AtlasLayer.Planned or AtlasLayer.Visited => BiographyText("Lines join matchday cities · square marks home", "Линии связывают города матчей · квадрат обозначает базу"),
            _ => BiographyText("Figures count records in each city", "Числа показывают количество записей в городе")
        };
    }

    private void ShowLocalRegister(CityId place)
    {
        var summary=ResidenceRegister.Read(_world);
        var destinations=summary.Flows.Where(f=>f.From==place || f.To==place)
            .Select(f=>f.From==place ? f.To : f.From).Distinct().OrderBy(id=>id.Value).ToList();
        if (place==DepotPlacement.Destination && _world.Cities.ContainsKey(DepotPlacement.Origin)
            && !destinations.Contains(DepotPlacement.Origin) && summary.Residents.ContainsKey(DepotPlacement.Origin))
            destinations.Add(DepotPlacement.Origin);
        if (!summary.Residents.ContainsKey(place) && destinations.Count==0) return;
        var choices=new[]{place}.Concat(destinations).ToArray();
        Rule(_atlasLayerFacts,RuleInk,1);
        var title=BoldLabel(_atlasLayerFacts,BiographyText("Supporters in this career","Болельщики в этой карьере"),17,Burgundy);
        title.Name="atlas-residence";
        var options=Columns(_atlasLayerFacts,6);
        var town=new OptionButton { Name="atlas-residence-town",SizeFlagsHorizontal=SizeFlags.ExpandFill };
        var year=new OptionButton { Name="atlas-residence-year" };
        options.AddChild(town);
        options.AddChild(year);
        foreach (var city in choices) town.AddItem(AtlasCityLabel(_world.Cities[city].Name));
        town.Disabled=choices.Length==1;
        year.AddItem(BiographyText("All years","Все годы"),0);
        foreach (var y in summary.Flows.Where(f=>choices.Contains(f.From)||choices.Contains(f.To))
            .Select(f=>f.Year).Distinct().OrderDescending()) year.AddItem(y.ToString(),y);
        year.Visible=year.ItemCount>1;
        var total=BoldLabel(_atlasLayerFacts,"",18,Ink);
        total.Name="atlas-resident-count";
        var recent=OverviewLabel(_atlasLayerFacts,"",17,Ink);
        recent.Name="atlas-moves";
        var intake=OverviewLabel(_atlasLayerFacts,"",17,Ink);
        intake.Name="atlas-new-adults";
        void Show()
        {
            var city=choices[town.Selected];
            var period=year.GetSelectedId();
            var moves=summary.Changes(city,period==0 ? null : period);
            var count=summary.Residents.GetValueOrDefault(city);
            total.Text=BiographyText($"Living here now   {count}",$"Живут здесь сейчас   {count}");
            var delta=moves.In-moves.Out;
            recent.Text=BiographyText($"Moved in   {moves.In}    /    Moved out   {moves.Out}    /    Net   {delta:+0;-0;0}",
                $"Приехали   {moves.In}    /    Уехали   {moves.Out}    /    Баланс   {delta:+0;-0;0}");
            recent.SetMeta("arrived",moves.In);
            recent.SetMeta("left",moves.Out);
            var all=summary.NewAdults(city);
            var from=period==0 ? ResidenceRegister.FirstWelcomeYear(_world.CurrentDate) : period;
            var to=period==0 ? _world.CurrentDate.Year : period;
            var adults=summary.NewAdults(city,from,to);
            var span=from==to ? from.ToString() : $"{from}–{to}";
            intake.Visible=all>0;
            intake.Text=BiographyText($"Local clubs · new adult supporters    {span}   {adults}    /    All years   {all}",
                $"Взрослые болельщики · пополнение    {span}   {adults}    /    За всё время   {all}");
            intake.SetMeta("period_count",adults);
            intake.SetMeta("total_count",all);
        }
        town.ItemSelected+=_=>Show();
        year.ItemSelected+=_=>Show();
        Show();
    }

    private void ShowCityProgramme(IReadOnlyList<CityClubDates> programme)
    {
        var paper = _atlasLayerFacts;
        var switcher = new OptionButton { Name = "city-programme-clubs", FitToLongestItem = false, ClipText = true };
        foreach (var row in programme) switcher.AddItem(row.Club.Name);
        paper.AddChild(switcher);
        var page = new VBoxContainer { Name = "city-programme" };
        paper.AddChild(page);
        void Choose(long index)
        {
            ClearChildren(page);
            var team = programme[(int)index];
            _atlasClubFilter = team.Club.Id;
            page.SetMeta("team", team.Club.Id.Value.ToString());
            var line = Columns(page, 8);
            ClubPrint(line, team.Club, 40);
            var label = BoldLabel(line, team.Club.Name + " · " + team.Ground.Name, 18, Ink);
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            label.Name = "city-programme-ground";
            if (team.Groups.Length > 0)
                OverviewLabel(page, string.Join(" · ", team.Groups.Select(OrganizationName)), 17, Burgundy)
                    .Name = "city-programme-groups";
            OverviewLabel(page, BiographyText(
                $"Past 365 days · home games attended {team.HomeDays} · projects held {team.Projects}",
                $"За год · игр с поддержкой дома {team.HomeDays} · встреч групп {team.Projects}"), 16, MutedInk)
                .Name = "city-programme-year";
            if (team.Dates.Length == 0)
                OverviewLabel(page, BiographyText("No local home dates yet.", "Дома пока нет матчей в расписании."), 17, Ink);
            foreach (var match in team.Dates)
            {
                var place = _world.GroundIdOf(match) == team.Ground.Id ? "" : " · " + _world.VenueOf(match).Ground;
                var text = MatchDate(match.Date) + " · " + FixtureLabel(match) + place;
                var open = RoomLink(page, text, () => OpenAtlasFixture(match.Id));
                open.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                open.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                open.Name = "city-programme-date-" + match.Id.Value.ToString("N");
                open.SetMeta("day", match.Date.ToString("yyyy-MM-dd"));
                open.SetMeta("match", match.Id.Value.ToString());
                open.SetMeta("ours", _simulator.MatchdayVenueFor(GetSelectedOrganization().Id, match.Id) != null);
            }
        }
        switcher.ItemSelected += Choose;
        var currentClub = _atlasClubFilter ?? GetSelectedOrganization().ClubId;
        var selected = Math.Max(0, programme.ToList().FindIndex(c => c.Club.Id == currentClub));
        switcher.Select(selected);
        Choose(selected);
    }

    private void ShowAtlasLayer(AtlasCity city, Organization group)
    {
        ClearChildren(_atlasLayerFacts);
        _atlasLayerFacts.Visible = _atlasLayer != AtlasLayer.Cities;
        if (!_atlasLayerFacts.Visible) return;
        BoldLabel(_atlasLayerFacts, AtlasLayerName(_atlasLayer), 18, Burgundy);
        var items = AtlasLayerItems(city, group);
        if (items.Count == 0) OverviewLabel(_atlasLayerFacts, BiographyText("No matching records here.", "Для этого города записей нет."), 17, MutedInk);
        if (_atlasLayer == AtlasLayer.Clubs && items.Count > 1 && city.Ids.Count == 1 &&
            _simulator.CityProgramme(city.Ids.Single()) is { Count: > 1 } programme)
        {
            ShowCityProgramme(programme);
            return;
        }
        foreach (var item in items) OverviewLabel(_atlasLayerFacts, item, 18, Ink);
        if (_atlasLayer==AtlasLayer.Groups && city.Ids.Count==1) ShowLocalRegister(city.Ids.Single());
    }
}
