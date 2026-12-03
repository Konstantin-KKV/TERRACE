using System;
using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private Label _geography = null!;
    private VBoxContainer _programOptions = null!;
    private ItemList _programRecord = null!;

    private void BuildInternationalSection(VBoxContainer section)
    {
        _geography = CultureLabel(section);
        _programOptions = new VBoxContainer();
        section.AddChild(_programOptions);
        _programRecord = NewList(100);
        section.AddChild(_programRecord);
    }

    private void RefreshInternationalSection()
    {
        var organization = GetSelectedOrganization();
        _geography.Text = _world.Countries.Count == 0 ? "This campaign has no recorded geographic links yet."
            : string.Join("\n", _world.Countries.Values.OrderBy(country => country.Name).Select(country =>
                $"{country.Name}: {string.Join(", ", _world.Cities.Values.Where(city => city.CountryId == country.Id).Select(city => city.Name))}"));
        ClearChildren(_programOptions);
        foreach (var kind in Enum.GetValues<InternationalProgramKind>())
        {
            var preview = _simulator.PreviewInternationalProgram(organization.Id, kind);
            var label = CultureLabel(_programOptions);
            label.Text = $"{preview.Destination} | {FormatDate(preview.Date)} | {preview.Cost:0.00} units to arrange"
                + (preview.TravelDays > 0 ? $" | {preview.TravelDays} days' travel notice" : string.Empty);
            var selected = kind;
            SetAvailability(AddButton(_programOptions, preview.Label, () => RunCultureAction(() =>
            {
                _simulator.Execute(new Terrace.Simulation.ArrangeInternationalProgramCommand(organization.Id, selected));
                return $"{preview.Label} added to the football calendar. Confirm attendance in Matchday planning.";
            })), preview.UnavailableReason);
        }
        _programRecord.Clear();
        foreach (var program in _simulator.InternationalProgramsOf(organization.Id))
        {
            var fixture = _world.Fixtures.Single(item => item.Id == program.FixtureId);
            var (ground, city) = _world.VenueOf(fixture);
            var status = program.Outcome is { } result ? $"{result.Participants.Count} organizers' supporters attended" : "Scheduled";
            var kind = program.Kind == InternationalProgramKind.NationalMatch ? "National friendly" : "Club exchange";
            _programRecord.AddItem($"{FormatDate(fixture.Date)} | {kind} | {FixtureLabel(fixture)} | {ground}, {city} | {status}");
        }
    }
}
