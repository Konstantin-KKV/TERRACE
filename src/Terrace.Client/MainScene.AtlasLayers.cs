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
        AddButton(zoom, "−", () => _atlasView.Zoom(1 / 1.5f)).Name = "atlas-zoom-out";
        AddButton(zoom, "+", () => _atlasView.Zoom(1.5f)).Name = "atlas-zoom-in";
        AddButton(zoom, "1:1", () => _atlasView.Zoom(0)).Name = "atlas-zoom-reset";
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
                    go.TooltipText += BiographyText($" · {trip.Kilometres} km · {trip.Minutes} min each way",
                        $" · {trip.Kilometres} км · {trip.Minutes} мин в одну сторону");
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

    private void ShowAtlasLayer(AtlasCity city, Organization group)
    {
        ClearChildren(_atlasLayerFacts);
        _atlasLayerFacts.Visible = _atlasLayer != AtlasLayer.Cities;
        if (!_atlasLayerFacts.Visible) return;
        BoldLabel(_atlasLayerFacts, AtlasLayerName(_atlasLayer), 18, Burgundy);
        var items = AtlasLayerItems(city, group);
        if (items.Count == 0) OverviewLabel(_atlasLayerFacts, BiographyText("No matching records here.", "Для этого города записей нет."), 17, MutedInk);
        foreach (var item in items) OverviewLabel(_atlasLayerFacts, item, 18, Ink);
    }
}
