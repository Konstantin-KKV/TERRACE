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

    private void OpenStandWorkshopForFixture(FixtureId fixture)
    {
        _workshopFixture = fixture;
        RefreshWorkshopReturn();
        if (_workspaces[Workspace.Culture].GetNodeOrNull<TabContainer>("workshop-tabs") is { } tabs)
            tabs.CurrentTab = 0;
        ShowWorkspace(Workspace.Culture);
        _workshopReturn.GrabFocus();
    }
}
