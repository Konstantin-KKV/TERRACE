using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    /// <summary>
    /// The design sectors of the home end. They are pressed on the stadium drawing itself (buttons named
    /// <c>stadium-sector-{id}</c> placed over the geometry); the sheet below the drawing describes the selected one and opens it
    /// in the dated workshop. They are the workshop's own fictional grid for a display, not blocks or seats of the ground.
    /// </summary>
    private void BuildMatchdaySectors(VBoxContainer ground, Organization organization, Fixture fixture)
    {
        if (fixture.Kind == FootballFixtureKind.NationalFriendly
            || _simulator.MatchdayVenueFor(organization.Id, fixture.Id) != MatchdayVenue.Home) return;

        var russian = _russian;
        var panel = new FoldableContainer
        {
            Name = "stadium-sector-sheet", Folded = false,
            Title = russian ? "Секторы эскиза на домашней стороне" : "Design sectors of the home end"
        };
        ground.AddChild(panel);
        var board = DocumentSurface(panel, "document", Sheet, 1, 14, 11);
        var gridTitle = BoldLabel(board, "", 20, Burgundy);
        gridTitle.AddThemeFontOverride("font", _figureFont);
        Rule(board, Burgundy, 2);

        var display = _simulator.ChoreographyFor(organization.Id, fixture.Id);
        var committed = display?.Cancellation == null ? display?.Design : null;
        var selected = StandDesignCatalog.FindSector(committed?.SectorId ?? StandDesignCatalog.LowerBlock)!;
        var summary = RelationshipBody(board);
        summary.Name = "stadium-sector-detail";
        var access = _world.StadiumIdentificationOn(fixture) is not null;
        var played=fixture.Result!=null;
        var roster = played ? null : _simulator.PreviewMatchdayOptions(organization.Id, fixture.Id).FirstOrDefault()?.EligibleRoster;
        var actual = played ? _simulator.MatchdayPlanFor(organization.Id,fixture.Id)?.Outcome?.Attendance : null;
        if(actual is { } entries) summary.SetMeta("attended",entries);
        var canDesign = fixture.Result is null && display is null;
        var open = AddButton(board, russian ? "Открыть эскиз сектора" : "Open sector in workshop", () =>
            OpenStandWorkshopForFixture(fixture.Id, selected.Id));
        open.Name = "stadium-open-sector-workshop";
        open.Visible = canDesign;
        PrimaryStyle(open);
        open.AutowrapMode = TextServer.AutowrapMode.WordSmart;

        void ShowSector()
        {
            var state = display?.Cancellation is { } stopped ? DisplayCalledOff(stopped) + "\n" : committed is null
                ? display is null ? string.Empty : russian ? "Оформление оплачено без эскиза сектора.\n" : "The display is paid without a sector design.\n"
                : committed.SectorId == selected.Id
                    ? fixture.Result is null
                        ? russian ? "План: эскиз подтверждён для этого сектора.\n" : "Planned: a design is confirmed for this sector.\n"
                        : display?.Outcome is { } result
                            ? ResultLabel(result.Result) + " · " + (russian ? $"участвовали {result.Participants}" : $"{result.Participants} took part") + "\n"
                            : string.Empty
                    : russian ? "Эскиз подтверждён для другого сектора.\n" : "A design is confirmed for the other sector.\n";
            gridTitle.Text = WorkshopSector(selected).ToUpper(UiCulture);
            summary.Text = russian
                ? $"Сетка {selected.Rows} × {selected.Columns} · сектор вмещает до {selected.Capacity} держателей.\n"
                    + (actual is { } entered ? $"По заявке группы пришли {entered} чел.\n" : string.Empty)
                    + (roster is { } count ? $"Сегодня могут участвовать: {count}\n" : string.Empty)
                    + state
                    + (access ? played ? "Для входа требовался Fan ID." : "Для входа нужен Fan ID." : string.Empty)
                : $"Grid {selected.Rows} × {selected.Columns} · sector fits up to {selected.Capacity} holders.\n"
                    + (actual is { } enteredEn ? $"Group admissions · {enteredEn}\n" : string.Empty)
                    + (roster is { } countEn ? $"Eligible today: {countEn}\n" : string.Empty)
                    + state
                    + (access ? played ? "A Fan ID was required." : "Entry requires Fan ID." : string.Empty);
            summary.Text = summary.Text.TrimEnd('\n');
        }

        var regions = StandDesignCatalog.PilotSectors.Select(sector => new GroundLocator.Region(sector.Id, $"stadium-sector-{sector.Id}",
            SectorShortName(sector), WorkshopSector(sector))).ToList();
        if (_groundLocator is { } locator && IsInstanceValid(locator))
            locator.SetRegions(regions, selected.Id, id =>
            {
                selected = StandDesignCatalog.FindSector(id) ?? selected;
                ShowSector();
            });
        else
        {
            // Without the drawing the same named choices stay reachable on the sheet.
            var sectors = new HFlowContainer { Theme = _campaignFrame };
            board.AddChild(sectors);
            board.MoveChild(sectors, 0);
            var buttons = new ButtonGroup();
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
        }
        ShowSector();
    }

    private string SectorShortName(StandSector sector) => sector.Id switch
    {
        StandDesignCatalog.LowerBlock => _russian ? "Нижний ярус" : "Lower block",
        StandDesignCatalog.CentreSection => _russian ? "Центр" : "Centre section",
        _ => WorkshopSector(sector)
    };
}
