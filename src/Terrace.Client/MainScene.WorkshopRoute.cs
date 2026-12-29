using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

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
        _choreoCommit.Pressed += ReturnToConfirmedStand;
        _workshopReturn.Name = "workshop-return-fixture";
        _workshopReturn.Hide();
    }

    private Button _designReview = null!;
    private FixtureId? _reviewedStandFixture;
    private Label _bookingTitle;
    private Button _allBookingTerms;

    // Workshop review has a single payable order. The ordinary banner or fare is a separate purchase.
    private void SetRevisionReview(bool reviewing)
    {
        _bookingTitle.Text = reviewing
            ? BiographyText("Workshop order", "Заказ из мастерской")
            : Ui("matchday-bookings-title");
        _allBookingTerms.Visible = reviewing;
        _matchdayDetails.Visible = _matchdayButtons.Visible = _matchdayOutcomes.Visible = !reviewing;
        _choreoRecord.Visible = !reviewing;
    }

    private bool SavedStandMatchesDraft(StandDesign design) => design.Name == _designName.Text.Trim()
        && design.Latest.SectorId == DraftField(_designSector) && StandDesignGeometry.SameArtwork(design.Latest.Layers, _draftLayers);

    private void RefreshReviewSavedStand(Organization organization, Fixture fixture)
    {
        if (_designReview is null) return;
        // Independent of the fixture below: any design with an earlier saved revision can be compared, booked or not.
        RefreshRevisionProof();
        _designReview.Visible = fixture is not null && _editedDesign is not null && _simulator.ChoreographyFor(organization.Id, fixture.Id) is null;
        if (!_designReview.Visible) return;
        var design = _simulator.GetStandDesign(_editedDesign.Value);
        _designReview.Text = BiographyText($"Review revision {design.Latest.Number} for {OverviewDate(fixture.Date)} →",
            $"К матчу {OverviewDate(fixture.Date)} · версия {design.Latest.Number} →");
        SetAvailability(_designReview, SavedStandMatchesDraft(design) ? null : BiographyText("Save the current changes first.", "Сначала сохраните изменения."));
    }

    private void ReviewSavedStand()
    {
        if (_designReview.Disabled || _editedDesign is not { } id || WorkshopEstimateFixture(GetSelectedOrganization()) is not { } fixture) return;
        ReviewRevisionForFixture(id, _simulator.GetStandDesign(id).Latest.Number, fixture.Id);
    }

    private void ReviewEarlierStand()
    {
        if (_editedDesign is not { } id || !int.TryParse(DraftField(_revisionProofPicker), out var number)
            || WorkshopEstimateFixture(GetSelectedOrganization()) is not { } fixture) return;
        ReviewRevisionForFixture(id, number, fixture.Id);
    }

    private void ReviewRevisionForFixture(StandDesignId id, int revision, FixtureId fixture)
    {
        _choreoLayoutId = StandDesignCatalog.LayoutIdFor(id, revision);
        _choreoPartnerId = null;
        _reviewedStandFixture = fixture;
        OpenMatchday(fixture, legacy: true);
    }

    private void ReturnToConfirmedStand()
    {
        if (_reviewedStandFixture is not { } fixture || _simulator.ChoreographyFor(GetSelectedOrganization().Id, fixture) is null) return;
        _reviewedStandFixture = null;
        OpenMatchday(fixture);
    }

    private Fixture WorkshopEstimateFixture(Organization organization, IReadOnlyList<Fixture> upcoming = null)
    {
        var home = (upcoming ?? _simulator.UpcomingMatchdays(organization.Id)).Where(f => f.HomeClubId == organization.ClubId);
        return (_workshopFixture is { } id ? home.FirstOrDefault(f => f.Id == id) : null)
            ?? home.FirstOrDefault(f => f.Kind == FootballFixtureKind.Club && _simulator.ChoreographyFor(organization.Id, f.Id) is null)
            ?? home.FirstOrDefault();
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
        ShowDesign();
        ShowWorkspace(Workspace.Culture);
        _designSector.GrabFocus();
    }
}
