using System;
using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private GroundDirectoryMap _routePlot;
    private Label _routeCaption;
    private GroundDirectoryMap.Point[] _plotPoints;
    private WorldState _plotCampaign;
    private CountryId _plotCountry;
    private bool _plotRussian;

    private void ZoomActiveAtlas(float factor)
    {
        if (_atlasView.Visible) _atlasView.Zoom(factor);
        else if (_routePlot != null)
        {
            if (factor == 0) _routePlot.ResetView();
            else _routePlot.Zoom(factor);
        }
    }

    private bool ShowCountryRoutes(CountryId country)
    {
        var register = _world.Circuits.FirstOrDefault(c => c.Regions.Any(r => r.Country == country.Value));
        if (register?.Schedule is not { } rules) return false;
        var area = register.Regions.Single(r => r.Country == country.Value);
        var cities = _atlasDirectoryCities.Where(c => c.Ids.Count == 1 && area.Cities.ContainsKey(c.Ids.Single().Value)
            && CityJourneyRegistry.Positions.ContainsKey(c.Ids.Single())).ToArray();
        var selected = Array.FindIndex(cities,c => c.Name == _atlasCity);
        if (selected < 0) return false;
        if (!IsInstanceValid(_routePlot) || _routePlot.GetParent() != _atlasLeagueSheet || _plotCampaign != _world
            || _plotCountry != country || _plotRussian != _russian)
        {
            ClearChildren(_atlasLeagueSheet);
            _plotCountry = country;
            _plotCampaign = _world;
            _plotRussian = _russian;
            _plotPoints = cities.Select(c =>
            {
                var pos = CityJourneyRegistry.Positions[c.Ids.Single()];
                var teams = _world.Clubs.Values.Where(club => ClubIsIn(club,c)).Select(club => club.Name);
                return new GroundDirectoryMap.Point(AtlasCityLabel(c.Name),string.Join(", ",teams),pos.Longitude,pos.Latitude);
            }).ToArray();
            EditorialLabel(_atlasLeagueSheet, $"{(_russian ? area.CountryRu : _world.Countries[country].Name)}   /   {rules.TopName} · {rules.FeederName}",
                26,TerracePlanView.Stock);
            _routePlot = new GroundDirectoryMap
            {
                Name = "country-route-plot", SizeFlagsVertical=SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0,320), SizeFlagsHorizontal = SizeFlags.ExpandFill,
                TooltipText = BiographyText("City centres · select a dot, zoom with the wheel or use Page Up / Down",
                    "Центры городов · выберите точку, масштабируйте колёсиком или листайте Page Up / Down")
            };
            _atlasLeagueSheet.AddChild(_routePlot);
            _routePlot.CityChosen += index => ChooseAtlasCity(cities[index].Name);
            _routeCaption = OverviewLabel(_atlasLeagueSheet,"",18,new Color("eabf8e"));
            _routeCaption.Name = "country-route-caption";
            OverviewLabel(_atlasLeagueSheet,BiographyText("City centres · GeoNames, CC BY 4.0 · simulated travel",
                "Центры городов · GeoNames, CC BY 4.0 · проезд в игре"),15,TerracePlanView.Stock);
        }
        else if (_atlasLeagueSheet.GetNodeOrNull<Control>("atlas-regional-edition") is { } rail)
        {
            _atlasLeagueSheet.RemoveChild(rail);
            rail.QueueFree();
        }
        // The route plot survives switching cities. Update only its jurisdiction strip,
        // keeping zoom, selection and the plot's pointer handlers intact.
        if(country==SymbolRegistry.Spain || country==SymbolRegistry.Belarus)
        {
            var city=cities[selected].Ids.Single();
            var old=_atlasLeagueSheet.GetNodeOrNull<Control>("atlas-issuers");
            var issuer=SymbolRegistry.IbaiArea(city)?.ToString() ?? country.Value.ToString();
            if(old==null || old.GetMeta("issuer","").AsString()!=issuer)
            {
                if(old!=null)
                {
                    _atlasLeagueSheet.RemoveChild(old);
                    old.QueueFree();
                }
                AtlasJurisdictions(country,city);
                if(_atlasLeagueSheet.GetNodeOrNull<Control>("atlas-issuers") is { } strip)
                {
                    strip.SetMeta("issuer",issuer);
                    _atlasLeagueSheet.MoveChild(strip,_routePlot.GetIndex());
                }
            }
        }
        var club = _world.Clubs[GetSelectedOrganization().ClubId];
        int start = Array.FindIndex(cities,city => ClubIsIn(club,city));
        _routePlot.SetItinerary(_plotPoints,selected,start);
        _routeCaption.Text = start >= 0 && start != selected
            && CityJourneyRegistry.Between(cities[start].Ids.Single(),cities[selected].Ids.Single()) is { } fare
                ? $"{_plotPoints[start].City} → {_plotPoints[selected].City}   /   " + BiographyText(
                    $"{fare.Kilometres} km · {TravelDuration(fare.Minutes)} · book {fare.BookingDays}d ahead",
                    $"{fare.Kilometres} км · {TravelDuration(fare.Minutes)} · бронь за {fare.BookingDays} дн.")
                : _plotPoints[selected].City + "   /   " + _plotPoints[selected].Ground;
        return true;
    }
}
