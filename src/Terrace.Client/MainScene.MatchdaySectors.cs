using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    /// <summary>
    /// The design sectors of the home stand, kept directly under the venue plan in the stadium panel. They are the workshop's
    /// own fictional grid for a display, not blocks of the ground: the plan above only marks the home end.
    /// </summary>
    private void BuildMatchdaySectors(VBoxContainer ground, Organization organization, Fixture fixture)
    {
        if (fixture.Kind == FootballFixtureKind.NationalFriendly
            || _simulator.MatchdayVenueFor(organization.Id, fixture.Id) != MatchdayVenue.Home) return;

        var russian = _russian;
        var panel = new FoldableContainer
        {
            Name = "stadium-sector-sheet", Folded = true,
            Title = russian ? "Секторы домашней трибуны" : "Home stand sectors"
        };
        ground.AddChild(panel);
        var board = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        panel.AddChild(board);

        var committed = _simulator.ChoreographyFor(organization.Id, fixture.Id)?.Design;
        var selected = StandDesignCatalog.FindSector(committed?.SectorId ?? StandDesignCatalog.LowerBlock)!;
        var sectors = new HFlowContainer { Theme = _campaignFrame };
        board.AddChild(sectors);
        using var buttons = new ButtonGroup();
        var summary = RelationshipBody(board);
        summary.Name = "stadium-sector-detail";
        var access = _world.StadiumIdentificationOn(fixture) is not null;
        var planned = committed is not null;
        var roster = _simulator.PreviewMatchdayOptions(organization.Id, fixture.Id).FirstOrDefault()?.EligibleRoster;
        var canDesign = fixture.Result is null && _simulator.ChoreographyFor(organization.Id, fixture.Id) is null;
        var open = AddButton(board, russian ? "Открыть эскиз сектора" : "Open sector in workshop", () =>
            OpenStandWorkshopForFixture(fixture.Id, selected.Id));
        open.Name = "stadium-open-sector-workshop";
        open.Visible = canDesign;

        void ShowSector()
        {
            summary.Text = russian
                ? $"{WorkshopSector(selected)} · вместимость по макету {selected.Capacity}\n"
                    + $"Сетка эскиза {selected.Rows} × {selected.Columns} · вымышленная схема\n"
                    + (roster is { } count ? $"Участвовать могут {count}\n" : string.Empty)
                    + (committed?.SectorId == selected.Id ? "Подтверждён эскиз для этого сектора.\n" : planned ? "Эскиз подтверждён для другого сектора.\n" : string.Empty)
                    + (access ? "Для входа нужен Fan ID." : string.Empty)
                : $"{WorkshopSector(selected)} · planned sector capacity {selected.Capacity}\n"
                    + $"{selected.Rows} × {selected.Columns} design grid · fictional layout\n"
                    + (roster is { } countEn ? $"{countEn} eligible participants\n" : string.Empty)
                    + (committed?.SectorId == selected.Id ? "A design is confirmed for this sector.\n" : planned ? "A design is confirmed for another sector.\n" : string.Empty)
                    + (access ? "Entry requires Fan ID." : string.Empty);
        }

        foreach (var sector in StandDesignCatalog.PilotSectors)
        {
            var choice = AddButton(sectors, WorkshopSector(sector), () =>
            {
                selected = sector;
                ShowSector();
            });
            choice.Name = $"stadium-sector-{sector.Id}";
            choice.ButtonGroup = buttons;
            choice.ToggleMode = true;
            choice.SetPressedNoSignal(sector.Id == selected.Id);
        }
        ShowSector();
    }
}
