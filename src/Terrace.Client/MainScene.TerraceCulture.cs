using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private OptionButton _designPicker = null!;
    private OptionButton _designSector = null!;
    private LineEdit _designName = null!;
    private ItemList _designLayerList = null!;
    private OptionButton _elementKind = null!;
    private OptionButton _elementMaterial = null!;
    private OptionButton _elementColour = null!;
    private OptionButton _elementAccent = null!;
    private OptionButton _elementShape = null!;
    private LineEdit _elementLetters = null!;
    private SpinBox _elementRow = null!;
    private SpinBox _elementColumn = null!;
    private SpinBox _elementWidth = null!;
    private SpinBox _elementHeight = null!;
    private GridContainer _designCanvas = null!;
    private Label _designBoardName = null!;
    private Label _designBoardSector = null!;
    private Label _designQuote = null!;
    private Label _designRecord = null!;
    private Button _addLayer = null!;
    private Button _replaceLayer = null!;
    private Button _lowerLayer = null!;
    private Button _raiseLayer = null!;
    private Button _removeLayer = null!;
    private Button _saveDesign = null!;
    private readonly List<DesignElement> _draftLayers = new();
    private StandDesignId? _editedDesign;
    private int _selectedLayer = -1;

    private LineEdit _bannerName = null!;
    private LineEdit _bannerSlogan = null!;
    private OptionButton _bannerMaker = null!;
    private OptionButton _bannerMaterial = null!;
    private OptionButton _bannerColour = null!;
    private OptionButton _bannerTextColour = null!;
    private SpinBox _bannerWidth = null!;
    private SpinBox _bannerHeight = null!;
    private Label _bannerQuote = null!;
    private ColorRect _bannerCloth = null!;
    private Label _bannerClothText = null!;
    private Label _bannerClothSize = null!;
    private Label _bannerBookingReason = null!;
    private Button _bannerMatchdayLink = null!;
    private BannerId? _justMadeBanner;
    private Button _makeBanner = null!;
    private OptionButton _bannerPicker = null!;
    private OptionButton _bannerFixture = null!;
    private Label _bannerRecord = null!;
    private Button _bookBanner = null!;
    private Button _retireBanner = null!;
    private OptionButton _passportHolder = null!;
    private Label _passportSummary = null!;
    private ItemList _passportEntries = null!;
    private Label _cultureError = null!;

    private void BuildTerraceCulture(VBoxContainer right)
    {
        EditorialLabel(right, "Terrace Workshop", 37, Ink);
        var tabs = new TabContainer();
        right.AddChild(tabs);
        BuildStandEditor(AddDetailTab(tabs, "Stand designs"));
        BuildBannerArchive(AddDetailTab(tabs, "Banners"));
        var passports = AddDetailTab(tabs, "Passports");
        _passportHolder = CultureSelect(passports, "Passport holder");
        _passportHolder.ItemSelected += _ => ShowPassport();
        _passportSummary = CultureLabel(passports);
        _passportEntries = NewList(90);
        passports.AddChild(_passportEntries);
        _cultureError = NewErrorLabel(right);
    }

    private void BuildStandEditor(VBoxContainer section)
    {
        var header = new HFlowContainer();
        section.AddChild(header);
        _designPicker = CultureSelect(header, "Saved design");
        _designPicker.ItemSelected += _ => LoadDesign(DraftField(_designPicker));
        _designSector = CultureSelect(header, "Sector");
        Fill(_designSector, StandDesignCatalog.PilotSectors.Select(sector => (sector.Label, sector.Id)), StandDesignCatalog.LowerBlock);
        _designSector.ItemSelected += _ => ShowDesign();
        _designName = DraftText(section, "Design name", StandDesignCatalog.MaximumNameLength, ShowDesign);
        var bench = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        bench.AddThemeConstantOverride("separation", 20);
        section.AddChild(bench);
        var board = Panel(bench, PaperStyle(Ink, Ink, 18, 14), 1.65f);
        _designBoardName = EditorialLabel(board, string.Empty, 31, Sheet);
        _designBoardSector = OverviewLabel(board, string.Empty, 20, new Color("dfd8ca"));
        _designCanvas = new GridContainer { SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        board.AddChild(_designCanvas);
        var job = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        bench.AddChild(job);
        EditorialLabel(job, "Work order", 25, Ink);
        _designQuote = CultureLabel(job);
        _saveDesign = AddButton(job, "Save stand design", SaveDesign);
        _saveDesign.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        PrimaryStyle(_saveDesign);
        _designRecord = CultureLabel(job);
        EditorialLabel(section, "Layers", 23, Ink);
        _designLayerList = NewList(72);
        section.AddChild(_designLayerList);
        _designLayerList.ItemSelected += index => ReadLayer((int)index);
        var element = new HFlowContainer();
        section.AddChild(element);
        _elementKind = CultureEnum<DesignElementKind>(element, "Element", StandDesignCatalog.KindLabel);
        _elementKind.ItemSelected += _ => SelectMaterials(DraftField(_elementMaterial));
        _elementMaterial = CultureSelect(element, "Material");
        _elementColour = CultureEnum<DesignColour>(element, "Colour");
        _elementAccent = CultureSelect(element, "Second colour");
        Fill(_elementAccent, new[] { ("None", string.Empty) }.Concat(Enum.GetValues<DesignColour>().Select(colour => (colour.ToString(), colour.ToString()))), string.Empty);
        _elementShape = CultureEnum<DesignShape>(element, "Shape");
        _elementLetters = DraftText(element, "Element text", StandDesignGeometry.MaximumTextLength);
        _elementRow = CultureNumber(element, "Row", 1, 6, 1);
        _elementColumn = CultureNumber(element, "Column", 1, 16, 1);
        _elementWidth = CultureNumber(element, "Width", 1, 16, 3);
        _elementHeight = CultureNumber(element, "Height", 1, 6, 1);

        var actions = new HFlowContainer();
        section.AddChild(actions);
        _addLayer = AddButton(actions, "Add layer", () => EditLayer(add: true));
        _replaceLayer = AddButton(actions, "Replace selected layer", () => EditLayer(add: false));
        _lowerLayer = AddButton(actions, "Move layer down", () => MoveLayer(-1));
        _raiseLayer = AddButton(actions, "Move layer up", () => MoveLayer(1));
        _removeLayer = AddButton(actions, "Remove selected layer", RemoveLayer);
        SelectMaterials(string.Empty);
    }

    private void BuildBannerArchive(VBoxContainer section)
    {
        var bench = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        bench.AddThemeConstantOverride("separation", 20);
        section.AddChild(bench);
        var clothBoard = Panel(bench, PaperStyle(Ink, Ink, 18, 14), 1.2f);
        EditorialLabel(clothBoard, "Cloth and lettering", 26, Sheet);
        _bannerCloth = new ColorRect { SizeFlagsHorizontal = SizeFlags.ShrinkCenter, ClipContents = true };
        clothBoard.AddChild(_bannerCloth);
        _bannerClothText = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _bannerClothText.AddThemeFontOverride("font", _editorialFont);
        _bannerClothText.AddThemeFontSizeOverride("font_size", 25);
        _bannerCloth.AddChild(_bannerClothText);
        _bannerClothText.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _bannerClothSize = OverviewLabel(clothBoard, string.Empty, 20, Sheet);

        var form = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.3f };
        bench.AddChild(form);
        var text = new HFlowContainer();
        form.AddChild(text);
        _bannerName = DraftText(text, "Banner name", BannerCatalog.MaximumNameLength, ShowBannerQuote);
        _bannerName.CustomMinimumSize = new Vector2(190, 0);
        _bannerSlogan = DraftText(text, "Banner lettering", BannerCatalog.MaximumSloganLength, ShowBannerQuote);
        _bannerSlogan.CustomMinimumSize = new Vector2(210, 0);
        var options = new HFlowContainer();
        form.AddChild(options);
        _bannerMaker = CultureSelect(options, "Maker");
        _bannerMaterial = CultureEnum<BannerMaterial>(options, "Material", BannerCatalog.MaterialLabel);
        _bannerColour = CultureEnum<DesignColour>(options, "Fabric colour");
        _bannerTextColour = CultureEnum<DesignColour>(options, "Letter colour", selected: DesignColour.White);
        foreach (var picker in new[] { _bannerMaker, _bannerMaterial, _bannerColour, _bannerTextColour })
            picker.ItemSelected += _ => ShowBannerQuote();
        _bannerWidth = CultureNumber(options, "Width (m)", BannerCatalog.MinimumWidth, BannerCatalog.MaximumWidth, 3, ShowBannerQuote);
        _bannerHeight = CultureNumber(options, "Height (m)", BannerCatalog.MinimumHeight, BannerCatalog.MaximumHeight, 1, ShowBannerQuote);
        _bannerQuote = CultureLabel(form);
        _makeBanner = AddButton(form, "Make banner", MakeBanner);
        _makeBanner.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        PrimaryStyle(_makeBanner);

        section.AddChild(new HSeparator());
        EditorialLabel(section, "Banner register", 26, Ink);
        var archive = new HFlowContainer();
        section.AddChild(archive);
        _bannerPicker = CultureSelect(archive, "Banner");
        _bannerFixture = CultureSelect(archive, "Fixture");
        _bannerPicker.ItemSelected += _ => ShowBanner();
        _bannerFixture.ItemSelected += _ => ShowBanner();
        _bookBanner = AddButton(archive, "Book banner for fixture", BookBanner);
        _retireBanner = AddButton(archive, "Retire banner", RetireBanner);
        _bannerBookingReason = OverviewLabel(section, string.Empty, 19, MutedInk);
        _bannerMatchdayLink = RoomLink(section, "Open matchday booking", () =>
        {
            if (Guid.TryParse(DraftField(_bannerFixture), out var fixtureId)) OpenMatchday(new FixtureId(fixtureId), legacy: true);
        });
        _bannerRecord = CultureLabel(section);
    }

    private void RefreshTerraceCulture()
    {
        var organization = GetSelectedOrganization();
        var designs = _simulator.StandDesignsOf(organization.Id);
        if (_editedDesign is { } design && designs.All(item => item.Id != design))
            ResetCultureDraft();
        Fill(_designPicker, new[] { ("New design", string.Empty) }.Concat(designs.Select(item => (item.Name, item.Id.Value.ToString()))),
            _editedDesign?.Value.ToString() ?? string.Empty);
        ShowDesign();

        var maker = DraftField(_bannerMaker);
        var members = organization.Members.Where(entry => WorldState.IsCurrentMember(entry.Value)).Select(entry => entry.Key)
            .OrderBy(id => CharacterName(id), StringComparer.Ordinal).ToList();
        Fill(_bannerMaker, members.Select(id => (CharacterName(id), id.Value.ToString())), maker);
        EnsureDraftSelection(_bannerMaker);
        ShowBannerQuote();
        var banners = _simulator.BannersOf(organization.Id);
        Fill(_bannerPicker, banners.Select(item => (item.Name, item.Id.Value.ToString())),
            _justMadeBanner?.Value.ToString() ?? DraftField(_bannerPicker));
        _justMadeBanner = null;
        EnsureDraftSelection(_bannerPicker);
        var upcoming = _simulator.UpcomingMatchdays(organization.Id);
        Fill(_bannerFixture, upcoming.Select(item => ($"{FormatDate(item.Date)} {FixtureLabel(item)}", item.Id.Value.ToString())), DraftField(_bannerFixture));
        EnsureDraftSelection(_bannerFixture);
        ShowBanner();

        Fill(_passportHolder, new[] { ("Organization passport", string.Empty) }.Concat(organization.Members.Keys
            .OrderBy(id => CharacterName(id), StringComparer.Ordinal).Select(id => (CharacterName(id) + " passport", id.Value.ToString()))),
            DraftField(_passportHolder));
        EnsureDraftSelection(_passportHolder);
        ShowPassport();
    }

    private void ResetCultureDraft()
    {
        _editedDesign = null;
        _selectedLayer = -1;
        _draftLayers.Clear();
        _designName.Text = string.Empty;
        _designName.Editable = true;
        SetDraftField(_designSector, StandDesignCatalog.LowerBlock);
    }

    private void LoadDesign(string value)
    {
        ResetCultureDraft();
        if (Guid.TryParse(value, out var guid))
        {
            var design = _simulator.GetStandDesign(new StandDesignId(guid));
            _editedDesign = design.Id;
            _designName.Text = design.Name;
            _designName.Editable = false;
            SetDraftField(_designSector, design.Latest.SectorId);
            _draftLayers.AddRange(design.Latest.Layers);
            if (_draftLayers.Count > 0) ReadLayer(0);
        }
        ShowDesign();
    }

    private void EditLayer(bool add)
    {
        if (add && _draftLayers.Count >= StandDesignCatalog.MaximumLayers) return;
        if (!add && _selectedLayer < 0) return;
        var kind = DraftEnum<DesignElementKind>(_elementKind);
        var element = new DesignElement(kind, (int)_elementRow.Value - 1, (int)_elementColumn.Value - 1,
            (int)_elementHeight.Value, (int)_elementWidth.Value, DraftEnum<DesignColour>(_elementColour), DraftEnum<DesignMaterial>(_elementMaterial))
        {
            SecondaryColour = Enum.TryParse<DesignColour>(DraftField(_elementAccent), out var accent) ? accent : null,
            Text = kind == DesignElementKind.Text ? _elementLetters.Text : null,
            Shape = kind == DesignElementKind.Shape ? DraftEnum<DesignShape>(_elementShape) : null
        };
        if (add)
        {
            _selectedLayer = _draftLayers.Count;
            _draftLayers.Add(element);
        }
        else
            _draftLayers[_selectedLayer] = element;
        ShowDesign();
    }

    private void ReadLayer(int index)
    {
        if (index < 0 || index >= _draftLayers.Count) return;
        _selectedLayer = index;
        var element = _draftLayers[index];
        SetDraftField(_elementKind, element.Kind.ToString());
        SelectMaterials(element.Material.ToString());
        SetDraftField(_elementColour, element.Colour.ToString());
        SetDraftField(_elementAccent, element.SecondaryColour?.ToString() ?? string.Empty);
        SetDraftField(_elementShape, (element.Shape ?? DesignShape.Rectangle).ToString());
        _elementLetters.Text = element.Text ?? string.Empty;
        _elementRow.Value = element.Row + 1;
        _elementColumn.Value = element.Column + 1;
        _elementHeight.Value = element.Height;
        _elementWidth.Value = element.Width;
        UpdateLayerControls();
    }

    private void SelectMaterials(string current)
    {
        var kind = DraftEnum<DesignElementKind>(_elementKind);
        Fill(_elementMaterial, StandDesignCatalog.MaterialsFor(kind).Select(material => (StandDesignCatalog.MaterialLabel(material), material.ToString())), current);
        EnsureDraftSelection(_elementMaterial);
        _elementLetters.Visible = kind == DesignElementKind.Text;
        _elementShape.GetParent<Control>().Visible = kind == DesignElementKind.Shape;
    }

    private void MoveLayer(int direction)
    {
        var destination = _selectedLayer + direction;
        if (_selectedLayer < 0 || destination < 0 || destination >= _draftLayers.Count) return;
        (_draftLayers[destination], _draftLayers[_selectedLayer]) = (_draftLayers[_selectedLayer], _draftLayers[destination]);
        _selectedLayer = destination;
        ShowDesign();
    }

    private void RemoveLayer()
    {
        if (_selectedLayer < 0) return;
        _draftLayers.RemoveAt(_selectedLayer);
        _selectedLayer = -1;
        ShowDesign();
    }

    private void ShowDesign()
    {
        if (_designQuote is null) return;
        var organization = GetSelectedOrganization();
        var sectorId = DraftField(_designSector);
        var quote = _simulator.EstimateStandDesign(organization.Id, sectorId, _draftLayers);
        _designBoardName.Text = string.IsNullOrWhiteSpace(_designName.Text) ? "New stand design" : _designName.Text;
        var sector = StandDesignCatalog.FindSector(sectorId);
        _designBoardSector.Text = sector is null ? string.Empty : $"{sector.Label} · {sector.Columns} places across × {sector.Rows} rows";
        var lines = new List<string>
        {
            $"{quote.Budget:0.##} units · {quote.MinimumParticipants} participants\n{quote.PreparationDays} days to prepare · quality estimate {quote.EstimatedQuality}/100"
        };
        if (_simulator.UpcomingMatchdays(organization.Id).FirstOrDefault(fixture => fixture.HomeClubId == organization.ClubId) is { } next)
            lines.Add($"{OverviewDate(next.Date)} · {_simulator.ProjectedMatchdayMembers(organization.Id, next.Id).Count} own members projected for the ground");
        lines.AddRange(quote.Problems);
        var saveReason = _simulator.StandDesignUnavailableReason(organization.Id, _editedDesign, _designName.Text, sectorId, _draftLayers);
        if (saveReason is not null && !lines.Contains(saveReason)) lines.Add(saveReason);
        _designQuote.Text = string.Join("\n", lines);
        _designLayerList.Clear();
        for (var index = 0; index < _draftLayers.Count; index++)
        {
            var element = _draftLayers[index];
            _designLayerList.AddItem($"{index + 1}. {StandDesignCatalog.KindLabel(element.Kind)} | {element.Width} × {element.Height} | row {element.Row + 1}, column {element.Column + 1}");
        }
        if (_selectedLayer >= 0) _designLayerList.Select(_selectedLayer);
        UpdateLayerControls();

        if (sector is not null)
        {
            var validLayers = _draftLayers.Where(element => StandDesignGeometry.ElementProblem(element, sector.Rows, sector.Columns) is null).ToList();
            var top = StandDesignGeometry.Compose(sector.Rows, sector.Columns, validLayers);
            var pattern = StandDesignGeometry.Pattern(sector.Rows, sector.Columns, validLayers);
            DrawCultureGrid(_designCanvas, pattern, (row, column) => top[row, column] < 0
                ? null : StandDesignGeometry.Letter(validLayers[top[row, column]], row, column), cellSize: 28);
        }
        SetAvailability(_saveDesign, saveReason);
        _designRecord.Text = _editedDesign is { } id
            ? $"Saved revision {_simulator.GetStandDesign(id).Latest.Number}\n" + string.Join("\n",
                _simulator.StandDesignUses(id).Select(use => $"{FormatDate(use.FixtureDate)} {use.Match} | revision {use.Revision}"))
            : string.Empty;
    }

    private void SaveDesign() => RunCultureAction(() =>
    {
        var organization = GetSelectedOrganization();
        _simulator.Execute(new SaveStandDesignCommand(organization.Id, _editedDesign, _designName.Text, DraftField(_designSector), _draftLayers.ToArray(), null));
        _editedDesign ??= _simulator.StandDesignsOf(organization.Id).Last().Id;
        _designName.Editable = false;
        return $"Saved {_designName.Text}, revision {_simulator.GetStandDesign(_editedDesign.Value).Latest.Number}.";
    });

    private void UpdateLayerControls()
    {
        _addLayer.Disabled = _draftLayers.Count >= StandDesignCatalog.MaximumLayers;
        _replaceLayer.Disabled = _removeLayer.Disabled = _selectedLayer < 0;
        _lowerLayer.Disabled = _selectedLayer <= 0;
        _raiseLayer.Disabled = _selectedLayer < 0 || _selectedLayer == _draftLayers.Count - 1;
    }

    private BannerSpecification BannerDraft() => new(_bannerName.Text, _bannerSlogan.Text, DraftEnum<BannerMaterial>(_bannerMaterial),
        DraftEnum<DesignColour>(_bannerColour), DraftEnum<DesignColour>(_bannerTextColour), (int)_bannerWidth.Value, (int)_bannerHeight.Value,
        Guid.TryParse(DraftField(_bannerMaker), out var maker) ? new CharacterId(maker) : default);

    private void ShowBannerQuote()
    {
        if (_bannerQuote is null) return;
        var draft = BannerDraft();
        var quote = _simulator.QuoteBanner(GetSelectedOrganization().Id, draft);
        DrawBannerCloth(draft.Colour, draft.TextColour, draft.WidthMetres, draft.HeightMetres, draft.Slogan, quote.Carriers);
        _bannerQuote.Text = $"{quote.Cost:0.##} units · {quote.BalanceAfter:0.##} left after making it\nWear per use · home {quote.HomeWear}, away {quote.AwayWear}"
            + (quote.UnavailableReason is { } reason ? $"\n{reason}" : string.Empty);
        SetAvailability(_makeBanner, quote.UnavailableReason);
    }

    private void ShowBanner()
    {
        var organization = GetSelectedOrganization();
        _bannerBookingReason.Text = string.Empty;
        _bannerMatchdayLink.Hide();
        if (!Guid.TryParse(DraftField(_bannerPicker), out var id))
        {
            _bannerRecord.Text = "No banners in the archive.";
            SetAvailability(_bookBanner, "Make a banner first.");
            SetAvailability(_retireBanner, "Make a banner first.");
            return;
        }
        var bannerId = new BannerId(id);
        var banner = _simulator.GetBanner(bannerId);
        if (string.IsNullOrWhiteSpace(_bannerName.Text) && string.IsNullOrWhiteSpace(_bannerSlogan.Text))
            DrawBannerCloth(banner.Colour, banner.TextColour, banner.WidthMetres, banner.HeightMetres, banner.Slogan,
                BannerCatalog.CarriersFor(banner.WidthMetres));
        _bannerRecord.Text = $"{banner.Name} | {banner.Status} | Condition {banner.Condition}/100\n"
            + string.Join("\n", _simulator.BannerRecord(bannerId));
        SetAvailability(_retireBanner, _simulator.BannerRetirementUnavailableReason(organization.Id, bannerId));
        var fixtureId = Guid.TryParse(DraftField(_bannerFixture), out var fixture) ? new FixtureId(fixture) : (FixtureId?)null;
        var reason = fixtureId is { } upcoming
            ? _simulator.BannerBookingUnavailableReason(organization.Id, bannerId, upcoming)
            : "No upcoming fixture.";
        SetAvailability(_bookBanner, reason);
        _bannerBookingReason.Text = reason ?? string.Empty;
        _bannerMatchdayLink.Visible = banner.Status == BannerStatus.Active && fixtureId is { } pending
            && _simulator.MatchdayPlanFor(organization.Id, pending) is null;
    }

    private void DrawBannerCloth(DesignColour fabric, DesignColour ink, int width, int height, string lettering, int carriers)
    {
        const int scale = 44;
        _bannerCloth.Color = CultureCellColour(StandDesignGeometry.Code(fabric));
        _bannerCloth.CustomMinimumSize = new Vector2(width * scale, height * scale);
        _bannerCloth.TooltipText = lettering;
        _bannerClothText.Text = lettering;
        _bannerClothText.AddThemeColorOverride("font_color", CultureCellColour(StandDesignGeometry.Code(ink)));
        _bannerClothSize.Text = $"{width} × {height} m · {carriers} {(carriers == 1 ? "carrier" : "carriers")}";
    }

    private void MakeBanner() => RunCultureAction(() =>
    {
        var draft = BannerDraft();
        var group = GetSelectedOrganization().Id;
        _simulator.Execute(new CreateBannerCommand(group, draft));
        _justMadeBanner = _simulator.BannersOf(group).Last().Id;
        _bannerName.Text = string.Empty;
        _bannerSlogan.Text = string.Empty;
        return $"Made {draft.Name.Trim()} and recorded its cost.";
    });

    private void BookBanner() => RunCultureAction(() =>
    {
        _simulator.Execute(new BookBannerCommand(GetSelectedOrganization().Id, new BannerId(Guid.Parse(DraftField(_bannerPicker))),
            new FixtureId(Guid.Parse(DraftField(_bannerFixture)))));
        return "Banner booked.";
    });

    private void RetireBanner() => RunCultureAction(() =>
    {
        _simulator.Execute(new RetireBannerCommand(GetSelectedOrganization().Id, new BannerId(Guid.Parse(DraftField(_bannerPicker)))));
        return "Banner moved to the permanent archive.";
    });

    private void ShowPassport()
    {
        var organizationId = GetSelectedOrganization().Id;
        var supporter = Guid.TryParse(DraftField(_passportHolder), out var person) ? new CharacterId(person) : (CharacterId?)null;
        var passport = supporter is { } id ? _simulator.IndividualPassport(id) : _simulator.OrganizationPassport(organizationId);
        _passportSummary.Text = $"{passport.Holder} | {passport.HomeMatches} home, {passport.AwayMatches} away | {passport.Grounds.Count} grounds, "
            + $"{passport.Cities.Count} cities, {passport.Countries.Count} countries";
        _passportEntries.Clear();
        foreach (var entry in passport.Entries)
            _passportEntries.AddItem($"{FormatDate(entry.Date)} | {entry.Venue} | {entry.Match} | {entry.Ground}, {entry.City}"
                + (entry.Country is null ? string.Empty : $", {entry.Country}"));
        foreach (var visit in _simulator.CommunityVisits(organizationId, supporter))
            _passportEntries.AddItem($"{FormatDate(visit.Date)} | Event | {visit.Name} | {visit.Venue}, {visit.Locality}");
    }

    private void RunCultureAction(Func<string> action)
    {
        try
        {
            var message = action();
            RefreshAll();
            ShowError(_cultureError, string.Empty);
            _statusLabel.Text = message;
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            ShowError(_cultureError, exception.Message);
            _statusLabel.Text = exception.Message;
        }
    }

    private static void DrawCultureGrid(GridContainer grid, IReadOnlyList<string> pattern, Func<int, int, char?> letter = null, int cellSize = 16)
    {
        ClearChildren(grid);
        grid.Columns = Math.Max(1, pattern.Count == 0 ? 1 : pattern.Max(row => row.Length));
        for (var row = 0; row < pattern.Count; row++)
        {
            var cells = pattern[row].PadRight(grid.Columns, '.');
            for (var column = 0; column < grid.Columns; column++)
            {
                var cell = new ColorRect
                {
                    CustomMinimumSize = new Vector2(cellSize, cellSize - 1),
                    Color = CultureCellColour(cells[column]),
                    MouseFilter = Control.MouseFilterEnum.Ignore
                };
                if (letter?.Invoke(row, column) is { } glyph)
                {
                    var text = new Label { Text = glyph.ToString(), HorizontalAlignment = HorizontalAlignment.Center };
                    text.AddThemeFontSizeOverride("font_size", cellSize - 5);
                    text.AddThemeColorOverride("font_color", cells[column] is 'W' or 'Y' ? Colors.Black : Colors.White);
                    cell.AddChild(text);
                    text.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
                }
                grid.AddChild(cell);
            }
        }
    }

    private static Color CultureCellColour(char cell) => cell switch
    {
        'R' => Colors.Firebrick, 'W' => Colors.WhiteSmoke, 'K' => Colors.Black, 'B' => Colors.RoyalBlue,
        'Y' => Colors.Gold, 'G' => Colors.SeaGreen, 'O' => Colors.DarkOrange, 'P' => Colors.MediumPurple,
        _ => new Color(0.2f, 0.2f, 0.22f)
    };

    private static Label CultureLabel(Container parent)
    {
        var label = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        parent.AddChild(label);
        return label;
    }

    private static OptionButton CultureSelect(Container parent, string label)
    {
        var group = new HBoxContainer();
        parent.AddChild(group);
        group.AddChild(new Label { Text = label });
        var field = new OptionButton();
        group.AddChild(field);
        return field;
    }

    private static OptionButton CultureEnum<T>(Container parent, string label, Func<T, string> format = null, T selected = default) where T : struct, Enum
    {
        var field = CultureSelect(parent, label);
        Fill(field, Enum.GetValues<T>().Select(value => (format?.Invoke(value) ?? value.ToString(), value.ToString())), selected.ToString());
        EnsureDraftSelection(field);
        return field;
    }

    private static SpinBox CultureNumber(Container parent, string label, int minimum, int maximum, int value, Action changed = null)
    {
        var group = new HBoxContainer();
        parent.AddChild(group);
        group.AddChild(new Label { Text = label });
        var field = new SpinBox { MinValue = minimum, MaxValue = maximum, Step = 1, Value = value };
        group.AddChild(field);
        if (changed is not null) field.ValueChanged += _ => changed();
        return field;
    }

    private static LineEdit DraftText(Container parent, string placeholder, int maximum, Action changed = null)
    {
        var field = new LineEdit { PlaceholderText = placeholder, MaxLength = maximum, CustomMinimumSize = new Vector2(140, 0) };
        parent.AddChild(field);
        if (changed is not null) field.TextChanged += _ => changed();
        return field;
    }

    private static string DraftField(OptionButton field) => field.Selected < 0 ? string.Empty : field.GetItemMetadata(field.Selected).AsString();
    private static T DraftEnum<T>(OptionButton field) where T : struct, Enum => Enum.Parse<T>(DraftField(field));
    private static void EnsureDraftSelection(OptionButton field)
    {
        if (field.Selected < 0 && field.ItemCount > 0) field.Select(0);
    }

    private static void SetDraftField(OptionButton field, string value)
    {
        for (var index = 0; index < field.ItemCount; index++)
            if (field.GetItemMetadata(index).AsString() == value)
            {
                field.Select(index);
                return;
            }
    }
}
