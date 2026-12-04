using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private FixtureId? _workshopFixture;
    private Button _workshopReturn = null!;

    private void BuildWorkshopReturn(VBoxContainer workshop)
    {
        _workshopReturn = RoomLink(workshop, string.Empty, () =>
        {
            if (_workshopFixture is { } fixture) OpenMatchday(fixture, legacy: true);
        });
        _workshopReturn.Name = "workshop-return-fixture";
        _workshopReturn.Hide();
    }

    private Fixture WorkshopEstimateFixture(Organization organization)
    {
        var home = _simulator.UpcomingMatchdays(organization.Id).Where(f => f.HomeClubId == organization.ClubId);
        return (_workshopFixture is { } id ? home.FirstOrDefault(f => f.Id == id) : null) ?? home.FirstOrDefault();
    }

    private void RefreshWorkshopReturn()
    {
        var organization = GetSelectedOrganization();
        var fixture = _workshopFixture is { } id
            ? _simulator.UpcomingMatchdays(organization.Id).FirstOrDefault(item => item.Id == id && item.HomeClubId == organization.ClubId)
            : null;
        _workshopReturn.Visible = fixture is not null;
        if (fixture is null) _workshopFixture = null;
        else _workshopReturn.Text = Ui("workshop-return-fixture", MatchDate(fixture.Date)) + "  →";
    }

    private void OpenStandWorkshopForFixture(FixtureId fixture, string sectorId = null)
    {
        _workshopFixture = fixture;
        RefreshWorkshopReturn();
        _workshopTabs.CurrentTab = 0;
        if (sectorId is not null && _editedDesign is null && _draftLayers.Count == 0)
        {
            for (var index = 0; index < _designSector.ItemCount; index++)
            {
                if (_designSector.GetItemMetadata(index).AsString() != sectorId) continue;
                _designSector.Select(index);
                ShowDesign();
                break;
            }
        }
        ShowWorkspace(Workspace.Culture);
        _workshopReturn.GrabFocus();
    }
}
