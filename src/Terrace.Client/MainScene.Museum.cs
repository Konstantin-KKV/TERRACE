using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

/// <summary>
/// The group's accession register and display, sourced from its saved banners and souvenirs.
/// </summary>
public partial class MainScene
{
    private HBoxContainer _galleryRail;
    private VBoxContainer _museumFeature;
    private enum MuseumShelf { All, Banners, Souvenirs }

    /// <summary>Each accession comes from a banner, a community souvenir or a donated ticket.</summary>
    private sealed record MuseumEntry(Guid Id, DateOnly AccessionedOn, string Name, BannerArtifact Banner, SupporterCollectible Souvenir)
    {
        public bool IsBanner => Banner is not null;
        public CommunityEvent Source { get; init; }
        public MuseumTicket Gift { get; init; }
        public GroundTransfer GroundPlate { get; init; }
    }

    // Selection state lives on the scene, not on the nodes, so it survives RefreshAll, save/reload and the language rebuild.
    private Guid? _museumSelection;
    private OrganizationId? _museumOwner;
    private MuseumShelf _museumShelf = MuseumShelf.All;

    private ItemList _museumList = null!;
    private Control _museumRegister = null!;
    private OptionButton _museumFilter = null!;
    private OptionButton _museumYear = null!;
    private int _accessionYear;
    private Control _museumFilterRow = null!;
    private Label _museumCount = null!;
    private Label _museumKicker = null!;
    private Label _museumTitle = null!;
    private Label _museumNotice = null!;
    private Control _museumRecord = null!;
    private Button _museumRecentPaper;
    private EventId? _museumRecentRecord;
    private VBoxContainer _museumPlate = null!;
    private Label _museumAccessioned = null!;
    private Label _museumProvenance = null!;
    private Label _museumCustody = null!;
    private Control _museumBodyRule = null!;
    private VBoxContainer _museumBody = null!;
    private VBoxContainer _museumIntake = null!;
    private Label _museumGalleryOwner = null!;
    private Label _bannerTotal, _souvenirTotal, _editionTotal, _visitTotal;
    private Button _museumExhibitionsTab = null!;
    private Control _museumCatalogueFile = null!;

    private void MuseumFileCover(VBoxContainer page, bool register)
    {
        // Keep the object itself above the fold once there is something in the case.
        var cover = Panel(page, PaperStyle(Ink, Ink, 26, 17), 1f);
        var plate = cover.GetParent<Control>();
        plate.Name = register ? "museum-register-cover" : "museum-intake-cover";
        plate.CustomMinimumSize = new Vector2(0, GetViewportRect().Size.Y < 970 ? 145 : 205);
        var photo = PhaseSixArt.Environment(register ? "gallery" : "workshop-threshold")
            ?? GD.Load<Texture2D>(register ? "res://art/room-rented.jpg" : "res://art/room-informal.jpg");
        PrintPhoto(plate, photo, .63f, register ? .71f : .45f);
        var name = BoldLabel(cover, "", 20, new Color("efce9a"));
        name.AddThemeColorOverride("font_shadow_color", Ink);
        var caption = register ? BiographyText("ACCESSION REGISTER", "КНИГА ПОСТУПЛЕНИЙ")
            : BiographyText("FROM THE WORKSHOP TO THE CASE", "ИЗ МАСТЕРСКОЙ В ВИТРИНУ");
        var title = EditorialLabel(cover, caption, 39, Sheet);
        title.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont));
        title.AddThemeColorOverride("font_shadow_color", Ink);
        var hint = register
            ? BiographyText("Banners and souvenirs are filed here with their origin and date of arrival.",
                "Здесь хранятся сведения о происхождении и дате поступления баннеров и памятных вещей.")
            : BiographyText("The first exhibit can be a banner or a souvenir from a group event.",
                "Первым экспонатом может стать баннер или памятная вещь с вечера группы.");
        var copy = OverviewLabel(cover, hint, 20, Sheet);
        copy.AddThemeColorOverride("font_shadow_color", Ink);
        void Update()
        {
            name.Text = _museumGalleryOwner.Text;
            plate.Visible = _museumIntake.Visible;
            ArrangeIntake();
        }
        _putBack.Push(ArrangeIntake);
        _refreshFront = Update;
        Update();
    }

    private void BuildMuseum(VBoxContainer parent)
    {
        var small = GetViewportRect().Size.Y < 970;
        int chapterHeight = small ? 98 : 150;
        var overlook = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        overlook.AddThemeConstantOverride("separation", 8);
        parent.AddChild(overlook);
        // Both crops exclude the reference layout, printed fixture slip and accession counts.
        // The register beside it is independently populated from the group's own accessions.
        var gallery = PhotographicSpread(overlook, "prod_map_council_museum", new Rect2(984, 580, 473, 103),
            "museum-gallery", 2.18f, small ? 244 : 350, new Rect2(1230, 620, 171, 130));
        var wall = Columns(gallery, 12);
        var title = ColumnBody(wall, 1.65f);
        _museumFeature = ColumnBody(wall);
        _museumFeature.Name = "museum-feature";
        var sign = EditorialLabel(title, BiographyText("SUPPORTERS’ MUSEUM", "МУЗЕЙ ДВИЖЕНИЯ"), 54, Sheet);
        if (_displayFont != null) sign.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont));
        sign.AddThemeColorOverride("font_shadow_color", Ink);
        _museumGalleryOwner = BoldLabel(title, string.Empty, 23, Sheet);
        _museumGalleryOwner.AddThemeColorOverride("font_shadow_color", Ink);

        var chapters = new HBoxContainer { Name = "museum-chapters", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        chapters.AddThemeConstantOverride("separation", 8);
        parent.AddChild(chapters);
        PhotoLink(chapters, "museum-open-register",
            (Texture2D)TerraceKitArt.Crop("prod_map_council_museum", new Rect2(1000,591,456,140))
                ?? GD.Load<Texture2D>("res://art/room-informal.jpg"),
            BiographyText("Collection", "Фонды"), BiographyText("Banners and souvenirs", "Баннеры и памятные вещи"),
            () => ReadPaper(_collectionBook, "register"), chapterHeight);
        PhotoLink(chapters, "museum-open-visits",
            TerraceKitArt.Photo("world_station_platform") ?? GD.Load<Texture2D>("res://art/room-rented.jpg"),
            BiographyText("Match album", "Альбом матчей"), BiographyText("Tickets and photographs", "Билеты и фотографии"),
            () => ReadPaper(_collectionBook, "visits"), chapterHeight);
        PhotoLink(chapters, "museum-empty-editions",
            PhaseSixArt.Environment("print-workshop") ?? GD.Load<Texture2D>("res://art/supporter-register.jpg"),
            BiographyText("Bound issues", "Подшивка"), BiographyText("Read or print a fanzine", "Читать или напечатать выпуск"), () =>
            {
                if (_editionTab.IsVisibleInTree()) ReadPaper(_collectionBook, "editions");
                else OpenClubPress();
            }, chapterHeight);
        _galleryRail = new HBoxContainer { Name = "museum-shelf", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        gallery.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        gallery.AddChild(_galleryRail);

        var display = DocumentSurface(parent, "panel_raised", new Color("252624"), 1, 16, 13);
        ((Control)display.GetParent()).Name = "museum-inspection";
        _museumKicker = OverviewLabel(display, string.Empty, 16, new Color("d5bd98"));
        _museumTitle = EditorialLabel(display, string.Empty, 34, Sheet);
        if (_displayFont != null) _museumTitle.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont));
        _museumTitle.FocusMode = FocusModeEnum.All;
        _museumTitle.Name = "museum-title";
        _museumNotice = OverviewLabel(display, string.Empty, 20, Sheet);
        _museumNotice.Name = "museum-notice";
        _museumIntake = new VBoxContainer { Name = "museum-intake" };
        display.AddChild(_museumIntake);

        // The object on the table beside its record card: accession date, origin, custody, each under its own caption.
        var record = new HBoxContainer { Name = "museum-record", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        record.AddThemeConstantOverride("separation", 12);
        display.AddChild(record);
        _museumRecord = record;
        _museumPlate = DocumentSurface(record, "material_wood", new Color("534638"), 1.55f, 14, 14);
        var card = DocumentSurface(record, "museum_label", Sheet, 1f, 19, 13);
        _museumAccessioned = MuseumField(card, MuseumUi("field-accessioned"), 21);
        _museumAccessioned.Name = "museum-accessioned";
        Rule(card, RuleInk, 1);
        _museumProvenance = MuseumField(card, MuseumUi("field-origin"), 21);
        _museumProvenance.Name = "museum-provenance";
        Rule(card, RuleInk, 1);
        _museumCustody = MuseumField(card, MuseumUi("field-custody"), 19);
        _museumCustody.Name = "museum-custody";
        _museumCase = new VBoxContainer { Name = "museum-case" };
        card.AddChild(_museumCase);
        _museumRecentPaper = RoomLink(card, string.Empty, () =>
        {
            if (_museumRecentRecord is { } record && _museumSelection is { } item)
                OpenArchiveRecord(record, museumObject: item);
        });
        _museumRecentPaper.Name = "museum-recent-paper";
        // The narrow exhibition view shares this row with the cloth. Long
        // accession links should wrap inside the card and leave the cloth legible.
        _museumRecentPaper.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _museumRecentPaper.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _museumRecentPaper.Alignment = HorizontalAlignment.Left;

        BuildMuseumExhibition(display);
        _exhibitionCaption.FocusMode = FocusModeEnum.All;
        StyleMuseumExhibitionStrip();

        Rule(display, Ink, 1);
        _museumBodyRule = display.GetChild<Control>(display.GetChildCount() - 1);
        _museumBody = DocumentSurface(display, "archive_folder", Sheet, 1, 18, 12);
        _museumBody.Name = "museum-catalogue";
        _museumCatalogueFile = _museumBody.GetParent<Control>();

        var register = DocumentSurface(overlook, "panel_dark", new Color("20211f"), 1f, 15, small ? 8 : 13);
        if (small) register.AddThemeConstantOverride("separation", 3);
        _museumRegister = (Control)register.GetParent();
        _museumRegister.Name = "museum-register";
        _museumRegister.FocusMode = FocusModeEnum.All;
        register.CustomMinimumSize = new Vector2(280, 0);
        PressBand(register, MuseumUi("register").ToUpper(UiCulture));
        _museumCount = OverviewLabel(register, string.Empty, 21, Sheet);
        _museumCount.Name = "museum-accession-count";
        _museumCount.AddThemeFontOverride("font", _figureFont);
        Label InventoryLine(string caption)
        {
            Rule(register, new Color("645e50"), 1);
            var row = new HBoxContainer();
            register.AddChild(row);
            var label = OverviewLabel(row, caption, small ? 18 : 21, Sheet);
            label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            label.VerticalAlignment = VerticalAlignment.Center;
            var count = BoldLabel(row, "", small ? 24 : 31, new Color("e4bf87"));
            count.AutowrapMode = TextServer.AutowrapMode.Off;
            count.AddThemeFontOverride("font", _figureFont);
            count.HorizontalAlignment = HorizontalAlignment.Right;
            return count;
        }
        _bannerTotal = InventoryLine(BiographyText("Banners", "Баннеры"));
        _souvenirTotal = InventoryLine(BiographyText("Souvenirs", "Памятные вещи"));
        _editionTotal = InventoryLine(BiographyText("Fanzine issues", "Выпуски фанзина"));
        _visitTotal = InventoryLine(BiographyText("Matches attended", "Посещённые матчи"));
        CollectionBrowser(register,false);
        var filterRow = new HBoxContainer();
        register.AddChild(filterRow);
        _museumFilterRow = filterRow;
        OverviewLabel(filterRow, MuseumUi("shelf"), 18, Sheet);
        _museumFilter = new OptionButton { Name = "museum-filter", FitToLongestItem = true };
        filterRow.AddChild(_museumFilter);
        Fill(_museumFilter, new[]
        {
            (MuseumUi("shelf-all"), MuseumShelf.All.ToString()),
            (MuseumUi("shelf-banners"), MuseumShelf.Banners.ToString()),
            (MuseumUi("shelf-souvenirs"), MuseumShelf.Souvenirs.ToString())
        }, _museumShelf.ToString());
        _museumFilter.ItemSelected += _ =>
        {
            _museumShelf = Enum.TryParse<MuseumShelf>(DraftField(_museumFilter), out var shelf) ? shelf : MuseumShelf.All;
            RefreshMuseum();
        };
        BuildWishDrawer(register);
        _groupChapter = new VBoxContainer { Name = "group-chapter" };
        register.AddChild(_groupChapter);
        BuildCollectionSearch(register);
        _museumYear = new OptionButton { Name = "museum-accession-year" };
        register.AddChild(_museumYear);
        _museumYear.ItemSelected += _ => { _accessionYear = _museumYear.GetSelectedId(); RefreshMuseum(); };
        Rule(register, Ink, 2);
        _museumList = NewList(93);
        StyleRegisterIndex(_museumList);
        _museumList.Name = "museum-list";
        RegisterEndKeys(_museumList);
        _museumList.FocusMode = FocusModeEnum.All;
        _museumList.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _museumList.ItemSelected += index => SelectMuseumRow((int)index);
        register.AddChild(_museumList);
        BuildEditionArchive(parent);
        MuseumPages(parent, display.GetParent<Control>());
    }

    /// <summary>One captioned line of the record card: a small bold caption over the value it names.</summary>
    private Label MuseumField(VBoxContainer card, string caption, int size)
    {
        var field = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        field.AddThemeConstantOverride("separation", 2);
        card.AddChild(field);
        BoldLabel(field, caption, 17, MutedInk);
        return OverviewLabel(field, string.Empty, size, Ink);
    }

    /// <summary>
    /// The exhibition case file is built by its own partial; on the inspection table it reads as the action strip for the open
    /// object, so it is set tighter than a standalone section and marked with a margin bar rather than a full frame.
    /// </summary>
    private void StyleMuseumExhibitionStrip()
    {
        if (_exhibitionCaption.GetParent() is not VBoxContainer content || content.GetParent() is not PanelContainer strip) return;
        strip.Name = "museum-exhibition";
        var style = PaperStyle(Sheet, Burgundy, 18, 12);
        style.SetBorderWidthAll(0);
        style.BorderWidthLeft = 4;
        TerracePresentation.UseStyle(strip, "panel", style);
        content.AddThemeConstantOverride("separation", 8);
        if (content.GetChildCount() > 0 && content.GetChild(0) is Label heading) heading.AddThemeFontSizeOverride("font_size", 22);
    }

    private void RefreshMuseum()
    {
        if (_museumTitle is null || !_museumTitle.IsVisibleInTree()) return;
        var owner = _world.SelectedOrganizationId;
        if (owner != _museumOwner)
        {
            // A different group owns a different collection: nothing selected there carries over.
            _museumOwner = owner;
            _accessionYear = 0;
            _museumSelection = null;
            _museumShelf = MuseumShelf.All;
            ResetMuseumExhibitionDraft();
            ClearMuseumSearch();
            _wantedFixture = null;
            _wishDrawer.Visible = false;
        }

        if (_holdingRows.Visible)
        {
            _holdingSwitch.SetPressedNoSignal(false);
            _holdingRows.Hide();
            ClearChildren(_holdingRows);
        }
        RefreshWishDrawer();
        RefreshGroupProject();
        var all = owner is { } id ? MuseumEntries(id) : new List<MuseumEntry>();
        _museumGalleryOwner.Text = owner is { } holder ? OrganizationName(holder) : string.Empty;
        _museumList.Visible = all.Count > 0;
        var banners = all.Count(entry => entry.IsBanner);
        var souvenirs = all.Count - banners;
        _museumCount.Text = MuseumUi("count", all.Count);
        _bannerTotal.Text = banners.ToString("D2");
        _souvenirTotal.Text = souvenirs.ToString("D2");
        _editionTotal.Text = (owner is { } press ? _simulator.FanzineIssuesOf(press).Count : 0).ToString("D2");
        var visits = owner is { } group ? _simulator.OrganizationPassport(group) : null;
        _visitTotal.Text = (visits is null ? 0 : visits.HomeMatches + visits.AwayMatches).ToString("D2");

        // The shelf filter only earns its place once both kinds of object are in the collection.
        var mixed = banners > 0 && souvenirs > 0;
        if (!mixed) _museumShelf = MuseumShelf.All;
        _museumFilterRow.Visible = mixed;
        SetDraftField(_museumFilter, _museumShelf.ToString());

        var shown = all.Where(entry => _museumShelf switch
        {
            MuseumShelf.Banners => entry.IsBanner,
            MuseumShelf.Souvenirs => !entry.IsBanner,
            _ => true
        }).ToList();
        var years = shown.Select(entry => entry.AccessionedOn.Year).Distinct().OrderDescending().ToArray();
        _museumYear.Clear();
        _museumYear.Visible = years.Length > 1;
        _museumYear.AddItem(BiographyText("All accession years", "Все годы поступления"), 0);
        foreach (var year in years) _museumYear.AddItem(BiographyText($"Received in {year}", $"Поступили в {year}"), year);
        if (!_museumYear.Visible || !years.Contains(_accessionYear)) _accessionYear = 0;
        _museumYear.Select(_museumYear.GetItemIndex(_accessionYear));
        if (_accessionYear != 0) shown.RemoveAll(entry => entry.AccessionedOn.Year != _accessionYear);
        if (owner.HasValue) FilterMuseum(owner.Value,shown,all.Count);
        if (_museumSelection is { } kept && shown.All(entry => entry.Id != kept))
            _museumSelection = null;
        _museumSelection ??= shown.LastOrDefault()?.Id;

        ClearChildren(_museumFeature);
        if (owner is { } society)
        {
            var club = _world.Clubs[_world.Organizations[society].ClubId];
            // Only objects from this group's current, filtered register hang on its wall.
            if (shown.LastOrDefault(item => item.IsBanner) is { } exhibit)
            {
                MountAccession(_museumFeature, exhibit.Banner, "museum-wall-original", 146);
                var link = RoomLink(_museumFeature, exhibit.Name, () => InspectFromHall(shown.IndexOf(exhibit)));
                link.Name = "museum-hanging-banner";
                link.ClipText = true;
                link.TooltipText = exhibit.Name + "   /   " + MatchDate(exhibit.AccessionedOn);
            }
            else
            {
                var maker = Panel(_museumFeature, PaperStyle(new Color("131514d9"), new Color("6b5b43"), 11, 8), 1);
                var plate = Columns(maker, 9);
                ClubPrint(plate, club, 54);
                var town = BoldLabel(plate, ClubTableName(club.Id) + "\n" + AtlasCityLabel(club.City), 18, Sheet);
                town.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                town.VerticalAlignment = VerticalAlignment.Center;
                if (visits?.Entries.LastOrDefault() is { } last)
                {
                    var recent = RoomLink(maker, OverviewDate(last.Date) + "   /   " + AtlasCityLabel(last.City),
                        () => OpenVisit(last.FixtureId));
                    recent.Name = "museum-latest-visit";
                    recent.TooltipText = StampedGround(last) + "   /   " + WorkshopMatch(last.FixtureId, last.Match);
                }
            }
        }

        _museumList.Clear();
        var selectedRow = -1;
        foreach (var entry in shown)
        {
            var kind = MuseumUi(entry.IsBanner ? "kind-banner" : "kind-souvenir");
            var row = _museumList.AddItem($"{entry.AccessionedOn:dd.MM.yyyy}  ·  {entry.Name}");
            _museumList.SetItemMetadata(row, entry.Id.ToString());
            _museumList.SetItemTooltip(row, $"{MatchDate(entry.AccessionedOn)} · {kind} · {entry.Name}");
            if (entry.Id == _museumSelection) selectedRow = row;
        }
        FitRegisterRows(_museumList, _reading == _collectionBook ? _readingKey == "register" ? 382 : 158 : 93);
        if (selectedRow >= 0)
        {
            _museumList.Select(selectedRow);
            _museumList.EnsureCurrentIsVisible();
        }

        // The newest items in the filtered catalogue can be pulled directly from the shelf.
        ClearChildren(_galleryRail);
        _galleryRail.Visible = shown.Count > 0 || all.Count == 0;
        if (all.Count == 0)
        {
            var start = RoomLink(_galleryRail, BiographyText("First accession", "Как пополнить коллекцию"), OpenMuseumIntake);
            start.Name = "museum-empty-intake";
        }
        for (int i = shown.Count - 1; i >= Math.Max(0, shown.Count - 4); --i)
        {
            int row = i;
            var entry = shown[row];
            var tag = AddButton(_galleryRail, entry.Name, () => InspectFromHall(row));
            tag.Name = $"museum-pull-{row}";
            tag.Text = entry.AccessionedOn.ToString("yyyy", UiCulture) + "  /  " + entry.Name;
            tag.Icon = TerraceKitArt.Photo(entry.IsBanner ? "icon_banner" : "icon_museum");
            tag.AddThemeConstantOverride("icon_max_width", 26);
            tag.AddThemeColorOverride("icon_normal_color", Ink);
            tag.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            tag.CustomMinimumSize = new Vector2(0, 52);
            tag.ClipText = true;
            tag.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            tag.TooltipText = MatchDate(entry.AccessionedOn) + "   /   " + entry.Name;
            var edge = entry.Banner is { } banner ? CultureCellColour(StandDesignGeometry.Code(banner.Colour)) : Burgundy;
            TerracePresentation.UseStyle(tag, "normal", TerraceDesign.WayfindingStyle(Sheet, edge, 12, 0, 18, 8));
            tag.AddThemeColorOverride("font_color", Ink);
        }

        ShowMuseumObject(shown.SingleOrDefault(entry => entry.Id == _museumSelection), all.Count == 0);
        RefreshMuseumExhibition(all);
        RefreshEditionArchive();
    }

    private void OpenMuseumCollectible(CollectibleId id)
    {
        var owner = _world.SelectedOrganizationId;
        var item = owner is { } group
            ? _simulator.CollectiblesOf(group).SingleOrDefault(candidate => candidate.Id == id && candidate.OwnerId == group)
            : null;
        if (item is null)
        {
            _statusLabel.Text = MuseumUi("refused");
            return;
        }

        // Settle ownership first so RefreshMuseum does not treat this as a change of group and drop the selection.
        _museumOwner = owner;
        _accessionYear = 0;
        ClearMuseumSearch();
        _museumSelection = item.Id.Value;
        if (_museumShelf == MuseumShelf.Banners) _museumShelf = MuseumShelf.All;
        ShowWorkspace(Workspace.Museum);
        _statusLabel.Text = MuseumUi("opened", _museumTitle.Text);
    }

    // Focus on the headline alone can leave the entire object below the fold.
    // The existing case page borrows this exact record and restores the shelf on Back.
    private void InspectFromHall(int row)
    {
        if (row < 0 || row >= _museumList.ItemCount) return;
        _museumList.Select(row);
        _museumList.EnsureCurrentIsVisible();
        SelectMuseumRow(row);
        ReadPaper(_collectionBook, "display");
    }

    private void SelectMuseumRow(int row)
    {
        if (row < 0 || row >= _museumList.ItemCount || !Guid.TryParse(_museumList.GetItemMetadata(row).AsString(), out var id)) return;
        _museumSelection = id;
        var collection = _museumOwner is { } owner ? MuseumEntries(owner) : new List<MuseumEntry>();
        ShowMuseumObject(collection.SingleOrDefault(item => item.Id == id), false);
        RefreshMuseumExhibition(collection);
    }

    /// <summary>The group's own objects, oldest accession first. Banners enter on the day they were made, souvenirs on the day they were acquired.</summary>
    private List<MuseumEntry> MuseumEntries(OrganizationId owner)
    {
        var events = _simulator.CommunityEventsOf(owner).ToDictionary(e => e.Id);
        var objects = _simulator.BannersOf(owner).Where(banner => banner.OwnerId == owner)
            .Select(banner => new MuseumEntry(banner.Id.Value, banner.CreatedOn, banner.Name, banner, null)).ToList();
        foreach (var item in _simulator.CollectiblesOf(owner).Where(item => item.OwnerId == owner))
        {
            events.TryGetValue(item.SourceEventId, out var source);
            var name = CollectibleTitle(item,source);
            objects.Add(new MuseumEntry(item.Id.Value, item.AcquiredOn, name, null, item) { Source = source });
        }
        if (_world.OldEnd is { } end && end.OwnsPlate(owner,end.Plate()))
            objects.Add(new MuseumEntry(end.Plate(),end.ClosedOn(),PlateName(end),null,null) { GroundPlate = end });
        foreach (var ticket in _simulator.MuseumTicketsOf(owner))
            objects.Add(new MuseumEntry(ticket.Id,ticket.Acquired,MuseumStubLabel(ticket),null,null) { Gift = ticket });
        // Filing order remains stable across language switches.
        return objects.OrderBy(entry => entry.AccessionedOn).ThenBy(entry => entry.IsBanner ? 0 : 1)
            .ThenBy(entry => entry.Gift?.Label() ?? entry.Souvenir?.Name ?? entry.Name, StringComparer.Ordinal).ThenBy(entry => entry.Id).ToList();
    }

    private void ShowMuseumObject(MuseumEntry entry, bool collectionEmpty)
    {
        ClearChildren(_museumBody);
        ClearChildren(_museumPlate);
        ClearChildren(_museumCase);
        _museumTitle.RemoveMeta("saved_name");
        _museumProvenance.RemoveMeta("saved_origin");
        _museumProvenance.RemoveMeta("source_event");
        var open = entry is not null;
        _museumKicker.Visible = open;
        _museumRecord.Visible = open;
        _museumBodyRule.Visible = open;
        _museumCatalogueFile.Visible = open;
        _museumNotice.Visible = !open && !collectionEmpty;
        _museumIntake.Visible = collectionEmpty;
        if (collectionEmpty) PresentFirstAccession(GetSelectedOrganization());
        else if (_intakePair is not null)
        {
            ClearChildren(_museumIntake);
            _intakePair = null;
        }
        _exhibitionCaption.GetParent().GetParent<Control>().Visible = !collectionEmpty
            || _simulator.MuseumExhibitionsOf(GetSelectedOrganization().Id).Count > 0
            || _simulator.MuseumExhibitionContactsOf(GetSelectedOrganization().Id).Count > 0;
        _museumExhibitionsTab.Visible = _exhibitionCaption.GetParent().GetParent<Control>().Visible;
        if (!open)
        {
            // An empty drawer says so, and says how things get into it, without staging anything.
            _museumKicker.Text = string.Empty;
            _museumTitle.Text = MuseumUi(collectionEmpty ? "empty-title" : "none-selected-title");
            _museumKicker.Visible = collectionEmpty && GetViewportRect().Size.Y >= 970;
            if (collectionEmpty) _museumKicker.Text = _russian ? "ВИТРИНА ГРУППЫ" : "GROUP DISPLAY CASE";
            _museumNotice.Text = MuseumUi(collectionEmpty ? "empty-provenance" : "none-selected");
            _museumAccessioned.Text = string.Empty;
            _museumProvenance.Text = string.Empty;
            _museumCustody.Text = string.Empty;
            _museumRecentPaper.Visible = false;
            _museumRecentPaper.Text = string.Empty;
            _museumRecord.RemoveMeta("object_id");
            _museumRecentPaper.RemoveMeta("history_id");
            _museumRecentRecord = null;
            return;
        }

        _museumRecord.SetMeta("object_id", entry.Id.ToString("N"));
        _museumNotice.Text = string.Empty;
        _museumAccessioned.Text = MatchDate(entry.AccessionedOn);
        _museumPlate.Visible = true;
        if (entry.Banner is { } banner)
        {
            ShowMuseumBanner(banner);
            var latest = banner.Trail.OrderBy(step => step.On).LastOrDefault();
            SetMuseumPaper(banner.OwnerId, latest?.HistoryId ?? banner.CreationHistoryId, latest?.On ?? banner.CreatedOn,
                latest is null ? MuseumTrailStep(BannerProvenanceKind.Created) : MuseumTrailStep(latest.Kind));
        }
        else if (entry.GroundPlate != null)
            ShowGroundPlate(entry.GroundPlate);
        else if (entry.Gift != null)
            ShowMuseumTicket(entry.Gift);
        else
        {
            ShowMuseumSouvenir(entry);
            SetMuseumPaper(entry.Souvenir.OwnerId, entry.Souvenir.HistoryId, entry.AccessionedOn,
                _russian ? "Поступление" : "Accession record");
        }
        ShowCaseLocation(entry);
        ShowCaseTrail(entry);
    }

    private void MountAccession(Container parent, BannerArtifact banner, string name, int height)
    {
        // The object itself on the table: the saved cloth colour, lettering colour and slogan, in the saved proportions.
        var fabric = CultureCellColour(StandDesignGeometry.Code(banner.Colour));
        var lettering = CultureCellColour(StandDesignGeometry.Code(banner.TextColour));
        var cloth = new MuseumCloth
        {
            Name = name, CustomMinimumSize = new Vector2(0, height),
            SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore, ClipContents = true
        };
        parent.AddChild(cloth);
        var inscription = new Label { MouseFilter = MouseFilterEnum.Ignore, Text = banner.Slogan ?? string.Empty, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        cloth.AddChild(inscription);
        inscription.AddThemeColorOverride("font_color", lettering);
        if (_displayFont is not null) inscription.AddThemeFontOverride("font", _displayFont);
        inscription.HorizontalAlignment = HorizontalAlignment.Center;
        inscription.VerticalAlignment = VerticalAlignment.Center;
        inscription.ClipText = true;
        cloth.Mount(banner, fabric, inscription);
    }

    private void MuseumClothEdition(Container caption, Container ledger, BannerArtifact banner)
    {
        static string Number(Guid value) => "#" + value.ToString("N")[..8].ToUpperInvariant();
        // Retired copies stay in manufacture order. A reprint has its own maker and wear.
        var family = banner.Cut is { } cut
            ? _world.Banners.Where(b => b.OwnerId == banner.OwnerId && b.Cut?.Design == cut.Design).ToArray()
            : new[] { banner };
        var edition = family.Where(b => b.Cut?.Revision == banner.Cut?.Revision).ToArray();
        var serial = Array.FindIndex(edition, b => b.Id == banner.Id) + 1;
        var active = edition.Count(b => b.Status == BannerStatus.Active);
        var original = family.FirstOrDefault(b => b.Cut is { Revision: 1, Parent: null });
        var number = Number(banner.Id.Value);
        if (banner.Cut is { } revision)
            number += $" · r{revision.Revision} · " + BiographyText(
                $"Copy {serial}/{edition.Length} · Active {active}",
                $"Экз. {serial}/{edition.Length} · В строю {active}");
        var card = OverviewLabel(caption, number, 17, Ink);
        card.Name = "museum-cloth-edition";
        card.SetMeta("item", banner.Id.Value.ToString("N"));
        card.SetMeta("owner", banner.OwnerId.Value.ToString("N"));
        card.SetMeta("maker", banner.CreatorId.Value.ToString("N"));
        card.SetMeta("design", banner.Cut?.Design.ToString("N") ?? "");
        card.SetMeta("author", original?.CreatorId.Value.ToString("N") ?? "");
        card.SetMeta("revision", banner.Cut?.Revision ?? 0);
        card.SetMeta("source", banner.Cut?.Parent?.Value.ToString("N") ?? "");
        card.SetMeta("quantity", edition.Length);
        card.SetMeta("serial", serial);
        card.SetMeta("active", active);
        card.SetMeta("condition", banner.Condition);
        card.SetMeta("material", (int)banner.Material);
        card.SetMeta("uses", banner.Appearances.Count);
        card.SetMeta("hand_flags", banner.Appearances.Count(a => a.HandFlag));
        card.SetMeta("rail", banner.Appearances.Count(a => !a.HandFlag && a.Assigned is not null));
        card.SetMeta("rights", "unverified");

        var credit = original is null
            ? BiographyText("Original design unrecorded", "Исходный эскиз не указан")
            : BiographyText("Original by ", "Автор оригинала · ") + CharacterName(original.CreatorId)
                + " · " + Number(original.Id.Value);
        if (banner.Cut?.Parent is { } parent && family.FirstOrDefault(b => b.Id == parent) is { } source)
        {
            if (edition[0].Cut is { Revision: > 1 } latest)
                credit += $"\nr{latest.Revision} · " + CharacterName(edition[0].CreatorId);
            credit += "\n" + BiographyText("Source ", "Основа · ") + Number(source.Id.Value)
                + $" · r{source.Cut.Revision} · " + source.Name;
        }
        OverviewLabel(ledger, credit, 18, Ink).Name = "museum-cloth-origin";
        OverviewLabel(ledger, BiographyText("External reproduction rights unverified",
            "Права на тиражирование вне игры не проверены"), 17, Burgundy).Name = "museum-cloth-rights";
    }

    private void MuseumClothLift(Container page, BannerArtifact banner, BannerAppearance lift, string line)
    {
        // Current custody alone cannot identify the group at the match.
        var receipt = _world.History.Find(e => e.Id == lift.HistoryId && e.Type == "BannerDisplayed");
        var keys = receipt?.RelatedEntityIds.Take(3).ToArray();
        var user = keys is { Length: 3 } && keys[0] == banner.Id.Value && keys[2] == lift.FixtureId.Value &&
            _world.Organizations.TryGetValue(new OrganizationId(keys[1]), out var group) ? group : null;
        var mount = lift.HandFlag ? BiographyText("Hand flag", "Ручной флаг")
            : lift.Assigned is null ? BiographyText("Banner", "Баннер") : BiographyText("Rail", "На ограде");
        var who = user?.Name ?? BiographyText("Group unrecorded", "Группа не указана");
        var label = OverviewLabel(page, $"{mount} · {who}\n{line}", 19, Ink);
        label.Name = "museum-lift-" + lift.HistoryId.Value.ToString("N");
        label.SetMeta("mount", lift.HandFlag ? "flag" : lift.Assigned is null ? "banner" : "rail");
        label.SetMeta("user", user?.Id.Value.ToString("N") ?? "");
        label.SetMeta("fixture", lift.FixtureId.Value.ToString("N"));
        label.SetMeta("history_id", lift.HistoryId.Value.ToString("N"));
    }

    private void ShowMuseumBanner(BannerArtifact banner)
    {
        var retiredOn = banner.Trail.LastOrDefault(item => item.Kind == BannerProvenanceKind.Retired)?.On;
        var status = banner.Status == BannerStatus.Retired
            ? retiredOn is { } date ? MuseumUi("status-retired", MatchDate(date)) : MuseumUi("status-retired-undated")
            : MuseumUi("status-active");
        _museumKicker.Text = $"{MuseumUi("kind-banner")} · {status}";
        _museumTitle.Text = banner.Name;
        _museumProvenance.Text = MuseumUi("origin-banner", CharacterName(banner.CreatorId));
        _museumCustody.Text = MuseumCustody(banner.OwnerId, banner.StorageLocation, banner.Provenance);

        MountAccession(_museumPlate, banner, "museum-banner-cloth", 285);
        var caption = DocumentSurface(_museumPlate, "museum_label", new Color("dacfb4"), 1, 13, 6);
        var seal = new HBoxContainer { Name = "museum-maker-imprint" };
        caption.AddChild(seal);
        ClubPrint(seal, _world.Clubs[_world.Organizations[banner.OwnerId].ClubId], 49);
        var label = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        seal.AddChild(label);
        label.AddThemeConstantOverride("separation", 1);
        BoldLabel(label, CharacterName(banner.CreatorId), 20, Ink);
        OverviewLabel(label, MatchDate(banner.CreatedOn), 17, Ink);
        var history = BiographyText($"Displays  {banner.Appearances.Count}    /    Restorations  {banner.Restorations.Count}",
            $"Показов  {banner.Appearances.Count}    /    Реставраций  {banner.Restorations.Count}");
        Rule(caption, RuleInk, 1);
        OverviewLabel(caption, history, 17, Ink);
        var condition = EditorialLabel(seal, banner.Condition.ToString(UiCulture) + " %", 28, Burgundy);
        condition.AutowrapMode = TextServer.AutowrapMode.Off;
        condition.VerticalAlignment = VerticalAlignment.Center;
        condition.TooltipText = MuseumConditionLabel(banner.Condition);
        var ledgerSpread = Columns(_museumBody, 36);
        var details = ColumnBody(ledgerSpread);
        var historyBook = ColumnBody(ledgerSpread);
        MuseumClothEdition(caption, historyBook, banner);
        RoomLink(details, FanzineCopy("Open the maker's record", "Открыть запись о создании"), () => OpenArchiveRecord(banner.CreationHistoryId, museumObject: banner.Id.Value))
            .Name = "museum-creation-record";

        EditorialLabel(details, MuseumUi("catalogue"), 22, Ink);
        OverviewLabel(details, MuseumUi("make", banner.WidthMetres, banner.HeightMetres, MuseumMaterial(banner.Material),
            MuseumColour(banner.Colour), MuseumColour(banner.TextColour), BannerCatalog.CarriersFor(banner.WidthMetres)), 19, Ink);
        OverviewLabel(details, MuseumUi("cost", banner.Cost), 19, Ink);
        OverviewLabel(details, MuseumUi("condition", banner.Condition, MuseumConditionLabel(banner.Condition)), 22, Ink);
        var latestRepair = banner.Restorations.LastOrDefault();
        if (latestRepair is not null)
        {
            var conservation = OverviewLabel(details, $"{MatchDate(latestRepair.On)} · "
                + WorkshopUi("banner-repair-record", latestRepair.PreviousCondition, latestRepair.RestoredCondition, Money(latestRepair.Cost)), 19, Ink);
            conservation.Name = "museum-latest-restoration";
            RoomLink(details, MuseumUi("restoration-file"), () => OpenArchiveRecord(latestRepair.HistoryId, museumObject: banner.Id.Value));
        }

        if (banner.Trail.Count > 0)
        {
            EditorialLabel(historyBook, MuseumUi("custody-record"), 22, Ink);
            MuseumHistoryPages(historyBook, "custody", banner.Trail.OrderBy(step => step.On).ToArray(), 6, (page, entries) =>
            {
                var ledger = new GridContainer { Name = "museum-custody-record", Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
                ledger.AddThemeConstantOverride("h_separation", 18);
                ledger.AddThemeConstantOverride("v_separation", 6);
                page.AddChild(ledger);
                foreach (var step in entries)
                {
                    var when = OverviewLabel(ledger, MatchDate(step.On), 18, MutedInk);
                    when.AutowrapMode = TextServer.AutowrapMode.Off;
                    Control what;
                    if (_simulator.HistoryTextFor(step.HistoryId, banner.OwnerId) is not null)
                    {
                        var link = RoomLink(ledger, MuseumTrailStep(step.Kind), () => OpenArchiveRecord(step.HistoryId, museumObject: banner.Id.Value));
                        link.Alignment = HorizontalAlignment.Left;
                        link.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                        link.SetMeta("history_id", step.HistoryId.Value.ToString("N"));
                        what = link;
                    }
                    else what = OverviewLabel(ledger, MuseumTrailStep(step.Kind), 19, Ink);
                    what.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                }
            });
        }
        EditorialLabel(details, MuseumUi("appearances"), 22, Ink);
        if (banner.Appearances.Count == 0)
        {
            OverviewLabel(details, MuseumUi("no-appearances"), 19, MutedInk);
            return;
        }
        MuseumHistoryPages(details, "appearances", banner.Appearances.OrderBy(item => item.Date).ToArray(), 3, (page, entries) =>
        {
            foreach (var appearance in entries)
            {
                var fixture = _world.Fixtures.FirstOrDefault(item => item.Id == appearance.FixtureId);
                var match = fixture is not null && _world.Clubs.ContainsKey(fixture.HomeClubId) && _world.Clubs.ContainsKey(fixture.AwayClubId)
                    ? FixtureLabel(fixture) : appearance.Ground;
                var stadium = fixture is not null && fixture.Date == appearance.Date
                    ? Terrace.Application.PilotNames.Ground(_world.GroundIdOf(fixture), appearance.Ground).In(_russian)
                    : appearance.Ground;
                var line = MuseumUi("appearance", MatchDate(appearance.Date), match, stadium, AtlasCityLabel(appearance.City),
                    MuseumUi(appearance.Venue == MatchdayVenue.Home ? "home" : "away"), appearance.Carriers, appearance.Wear, appearance.ConditionAfter);
                MuseumClothLift(page, banner, appearance, line);
                if (appearance.Assigned is { Count:>0 } assigned)
                    OverviewLabel(page,BiographyText("Carried by ","Несли · ")+
                        string.Join(", ",assigned.Select(c=>CharacterName(c))),18,Burgundy);
                RoomLink(page, FanzineCopy("Open the matchday record", "Открыть запись дня матча"), () => OpenArchiveRecord(appearance.HistoryId, museumObject: banner.Id.Value));
                if (appearance.NotableFor is not null)
                    OverviewLabel(page, MuseumUi("notable", BannerAppearanceNote(appearance, banner.OwnerId)), 18, Burgundy);
                Rule(page, RuleInk, 1);
            }
        });
    }

    // Keep only one leaf of each history mounted. Entries on a leaf remain
    // chronological, with the most recent records available on first entry.
    private void MuseumHistoryPages<T>(VBoxContainer column, string section, T[] records, int limit,
        Action<VBoxContainer, T[]> present)
    {
        if (records.Length <= limit) { present(column, records); return; }
        var pager = Columns(column, 8);
        var page = ColumnBody(column);
        int end = records.Length;
        Button earlier = null, later = null;
        Label range = null;
        earlier = AddButton(pager, BiographyText("Earlier", "Раньше"), () => { end -= limit; DrawLeaf(true); });
        earlier.Name = "museum-" + section + "-earlier";
        range = OverviewLabel(pager, "", 17, Ink);
        range.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        range.HorizontalAlignment = HorizontalAlignment.Center;
        range.VerticalAlignment = VerticalAlignment.Center;
        later = AddButton(pager, BiographyText("Later", "Позже"), () => { end += limit; DrawLeaf(true); });
        later.Name = "museum-" + section + "-later";
        void DrawLeaf(bool reveal)
        {
            int start = Math.Max(0, end - limit);
            bool forward = earlier.HasFocus() && start == 0;
            bool backward = later.HasFocus() && end == records.Length;
            earlier.Disabled = start == 0;
            later.Disabled = end == records.Length;
            range.Text = start + 1 == end ? $"{end} / {records.Length}" : $"{start + 1}–{end} / {records.Length}";
            ClearChildren(page);
            present(page, records[start..end]);
            if (forward) later.GrabFocus();
            if (backward) earlier.GrabFocus();
            if (reveal) RevealMuseumPage(pager, page);
        }
        DrawLeaf(false);
    }

    private async void RevealMuseumPage(Control pager, Control page)
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!IsInstanceValid(pager) || !pager.IsVisibleInTree() || !IsInstanceValid(page)) return;
        var viewport = _campaignScroll.GetGlobalRect();
        // Keep the page controls and the first visible records together.
        var excess = page.GetGlobalRect().End.Y + 8 - viewport.End.Y;
        var room = pager.GetGlobalRect().Position.Y - viewport.Position.Y - 8;
        if (excess > 0 && room > 0) _campaignScroll.ScrollVertical += (int)Math.Ceiling(Math.Min(room, excess));
    }

    private void SetMuseumPaper(OrganizationId owner, EventId record, DateOnly on, string name)
    {
        _museumRecentRecord = _simulator.HistoryTextFor(record, owner) is null ? null : record;
        _museumRecentPaper.Visible = _museumRecentRecord is not null;
        _museumRecentPaper.Text = $"{name} · {MatchDate(on)}\u00a0→";
        _museumRecentPaper.SetMeta("history_id", _museumRecentRecord?.Value.ToString("N") ?? string.Empty);
    }

    private void ShowMuseumSouvenir(MuseumEntry entry)
    {
        var item = entry.Souvenir;
        var source = entry.Source;
        var title = source is not null && source.Name == CommunityEventCatalog.Find(source.Kind).Name
            ? CommunityEventName(source.Kind) : source?.Name;
        _museumKicker.Text = MuseumUi("kind-souvenir");
        _museumTitle.Text = entry.Name;
        _museumTitle.SetMeta("saved_name", item.Name);
        _museumProvenance.Text = source is null ? MuseumUi("origin-souvenir-unknown") : MuseumUi("origin-souvenir", title);
        if (source is not null)
        {
            _museumProvenance.SetMeta("saved_origin", source.Name);
            _museumProvenance.SetMeta("source_event", source.Id.Value.ToString("N"));
        }
        _museumCustody.Text = MuseumCustody(item.OwnerId, null, item.Provenance);

        var copy = DocumentSurface(_museumPlate, "photo_mount", new Color("d8d1bc"), 1, 22, 18);
        var mark = new HBoxContainer();
        copy.AddChild(mark);
        ClubPrint(mark, _world.Clubs[_world.Organizations[item.OwnerId].ClubId], 59);
        var kind = BoldLabel(mark, MuseumUi("kind-souvenir").ToUpper(UiCulture), 16, Burgundy);
        kind.VerticalAlignment = VerticalAlignment.Center;
        kind.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        Rule(copy, Burgundy, 1);
        if (source is not null)
        {
            // This is a labelled illustration. Only a linked event supplies
            // the caption, place and date. The accession keeps its saved name.
            var image = EventPlate(source);
            var study = MemberPrint(copy, "museum-event-study", image.Texture,
                image.Caption, title, 133, 28, gateFallback: false);
            study.SetMeta("source_key", image.Source);
            study.SetMeta("source_event", source.Id.Value.ToString("N"));
            OverviewLabel(copy, $"{FiledPlace(source.Venue)} · {AtlasCityLabel(source.Locality)}", 17, Ink);
        }
        else
        {
            EditorialLabel(copy, item.Name, 31, Ink);
            EditorialLabel(copy, _museumAccessioned.Text, 23, Ink);
        }
        MuseumHeading(MuseumUi("description"));
        if (string.IsNullOrWhiteSpace(item.Description))
            OverviewLabel(_museumBody, MuseumUi("no-description"), 19, MutedInk);
        else
        {
            var note = CollectibleNote(item,source,title);
            EditorialLabel(_museumBody, note, 23, Ink);
            if(source!=null && GateCollection.At(_world,source) is { } sheet)
                OverviewLabel(_museumBody,CollectionLine(sheet),19,Ink).Name="museum-collection";
            if(source!=null && _world.Career?.OralHistory is { } interviews)
                foreach(var leaf in interviews.Where(p=>p.Group==source.OrganizationId && p.Partner!=null &&
                    source.EventDate>p.Day && source.EventDate.DayNumber-p.Day.DayNumber<=p.Lifetime()))
                {
                    if(source.Kind==CommunityEventKind.Culture)
                        PrintTestimony(_museumBody,leaf,"museum-oral-"+leaf.Day.Year,source.Id);
                    else if(leaf.Edition==OralEdition.BootSizes && leaf.BootCollection(_world)?.Id==source.Id)
                        EditorialLabel(_museumBody,BiographyText("Two pairs sorted for the cup · sizes only",
                            "К турниру собрали две пары бутс · в списке только размеры"),19,Ink).Name="museum-sizes";
                    else if(leaf.Edition==OralEdition.BootSizes && leaf.Loan(_world) is { } loan && loan.Cup.Id==source.Id)
                        EditorialLabel(_museumBody,BiographyText("Pairs lent to new players · ","Пар бутс у дебютантов · ")+
                            loan.Debutants.Length+" / "+OralLeaf.PairLimit+BiographyText(" · Collected on "," · Собраны ")+
                            LongDate(loan.Collection.EventDate),19,Ink).Name="museum-loan";
                    else if(leaf.PassingCup(_world)?.Id==source.Id)
                        EditorialLabel(_museumBody,BiographyText("Two calls for a pass · +2 · practice on ","Как попросить пас · +2 · тренировка ")+
                            LongDate(leaf.Drill(_world)!.On)+BiographyText(" · place "," · место ")+source.Outcome!.TournamentPlace+" / 4",19,Ink).Name="museum-passing";
                    else if(leaf.Edition==OralEdition.RotationCard && leaf.FirstUse(_world,leaf.Host)?.Id==source.Id)
                        EditorialLabel(_museumBody,BiographyText("Bench and timekeeper · team rotation +3 · place ",
                            "Скамейка и хронометрист · план замен +3 · место ")+source.Outcome!.TournamentPlace+" / 4",19,Ink).Name="museum-rotation";
                    else if(leaf.Edition==OralEdition.ParcelList && leaf.FirstUse(_world,leaf.Host)?.Id==source.Id)
                        EditorialLabel(_museumBody,BiographyText("Shopping list · four extra food parcels",
                            "Список покупок · ещё четыре продуктовых набора"),19,Ink).Name="museum-parcel-list";
                }
        }

        if (_simulator.HistoryTextFor(item.HistoryId, item.OwnerId) is not null)
        {
            var accession = RoomLink(_museumBody, _russian ? "Открыть запись о поступлении" : "Open accession record",
                () => OpenArchiveRecord(item.HistoryId, museumObject: item.Id.Value));
            accession.Name = "museum-souvenir-accession";
            accession.SetMeta("history_id", item.HistoryId.Value.ToString("N"));
        }
        MuseumHeading(MuseumUi("source-event"));
        if (source is null)
        {
            OverviewLabel(_museumBody, MuseumUi("source-missing"), 19, MutedInk);
            return;
        }
        OverviewLabel(_museumBody, MuseumUi("event-place", MatchDate(source.EventDate), FiledPlace(source.Venue), AtlasCityLabel(source.Locality)), 19, Ink);
        if (source.Outcome is not { } outcome)
        {
            OverviewLabel(_museumBody, MuseumUi("no-outcome"), 19, MutedInk);
            return;
        }
        OverviewLabel(_museumBody, MuseumUi(outcome.Result == CommunityEventResult.Completed ? "result-completed" : "result-understaffed",
            outcome.Participants.Count, source.RequiredParticipants), 19, Ink);
        if (outcome.HistoryId != item.HistoryId && _simulator.HistoryTextFor(outcome.HistoryId, item.OwnerId) is not null)
            RoomLink(_museumBody, _russian ? "Открыть протокол события" : "Open the event report",
                () => OpenArchiveRecord(outcome.HistoryId, museumObject: item.Id.Value)).Name = "museum-souvenir-event";
        if (outcome.TournamentPlace is { } place)
            OverviewLabel(_museumBody, MuseumUi("place", place), 19, Ink);
        if (outcome.TraditionHistoryId is not null)
            OverviewLabel(_museumBody, MuseumUi("tradition"), 19, Burgundy);
        if (outcome.Lineage is { } link)
        {
            OverviewLabel(_museumBody,StoryContinuity(link),19,Burgundy).Name="museum-story-lineage";
            var predecessor=_world.Collectibles.Single(c=>c.Id==link.Previous);
            RoomLink(_museumBody,BiographyText("Previous programme · ","Предыдущая программка · ")+MatchDate(predecessor.AcquiredOn),
                () => OpenMuseumCollectible(predecessor.Id)).Name="museum-previous-programme";
        }
    }

    private (Texture2D Texture, string Caption, string Source) EventPlate(CommunityEvent source)
    {
        var choice = HistoricalPrint.ForAccession(source);
        // A charity event has no travel receipt. Use a meeting illustration in
        // place of the old railway catalogue, without changing its saved record.
        if (choice.Subject is PrintSubject.Station or PrintSubject.Platform)
            choice = choice with { Subject = PrintSubject.Meeting };
        var image = ArchivePhotograph(choice);
        var label = image == null ? BiographyText("Record", "Запись") : BiographyText("Illustration", "Иллюстрация");
        return (image, label + "   /   " + MatchDate(source.EventDate), image == null ? "record" : PrintSource(choice.Subject, null));
    }

    private string MuseumCustody(OrganizationId owner, string storage, DataProvenance provenance)
    {
        var holder = OrganizationName(owner);
        var parts = new List<string> { MuseumUi("held-by", holder) };
        if (!string.IsNullOrWhiteSpace(storage))
            parts.Add(MuseumUi("kept-at", FiledPlace(storage)));
        parts.Add(MuseumUi("record-" + provenance));
        // One custody fact per line: the card column is narrow at 720p and each line is read on its own.
        return string.Join("\n", parts);
    }

    private void MuseumHeading(string text) => EditorialLabel(_museumBody, text, 22, Ink);

    private string MuseumTrailStep(BannerProvenanceKind kind) =>
        MuseumText.ContainsKey("trail-" + kind) ? MuseumUi("trail-" + kind) : kind.ToString();

    private string MuseumMaterial(BannerMaterial material) =>
        MuseumText.ContainsKey("material-" + material) ? MuseumUi("material-" + material) : BannerCatalog.MaterialLabel(material);

    private string MuseumColour(DesignColour colour) =>
        MuseumText.ContainsKey("colour-" + colour) ? MuseumUi("colour-" + colour) : colour.ToString();

    /// <summary>Uses the simulation's own condition bands and only translates the band's name.</summary>
    private string MuseumConditionLabel(int condition)
    {
        var label = BannerCatalog.ConditionLabel(condition);
        return MuseumText.ContainsKey("condition-" + label) ? MuseumUi("condition-" + label) : label;
    }

    private string MuseumUi(string key, params object[] args) => LocalText(MuseumText, key, args);

    private static readonly IReadOnlyDictionary<string, (string English, string Russian)> MuseumText =
        new Dictionary<string, (string English, string Russian)>(StringComparer.Ordinal)
        {
            ["heading"] = ("Museum", "Музей"),
            ["register"] = ("Accession register", "Книга поступлений"),
            ["count"] = ("Museum accessions · {0}", "Принято в музей · {0}"),
            ["shelf"] = ("Show", "Показать"),
            ["shelf-all"] = ("Everything", "Всё"),
            ["shelf-banners"] = ("Banners", "Баннеры"),
            ["shelf-souvenirs"] = ("Souvenirs", "Памятные вещи"),
            ["kind-banner"] = ("Banner", "Баннер"),
            ["kind-souvenir"] = ("Souvenir", "Памятная вещь"),
            ["empty-title"] = ("Add to the display case", "Пополнить витрину"),
            ["empty-provenance"] = ("Make a banner in the workshop or earn a souvenir at a community event.",
                "Сделайте баннер в мастерской или получите памятную вещь на событии болельщиков."),
            ["none-selected-title"] = ("No object open", "Предмет не выбран"),
            ["none-selected"] = ("Choose an entry in the register.", "Выберите запись в книге поступлений."),
            ["refused"] = ("That object is not in this group's collection.", "Этого предмета нет в коллекции группы."),
            ["opened"] = ("Opened {0} in the museum.", "В музее открыт предмет «{0}»."),

            ["status-active"] = ("in use", "в ходу"),
            ["status-retired"] = ("retired {0}", "выведен из обращения {0}"),
            ["status-retired-undated"] = ("retired", "выведен из обращения"),
            ["field-accessioned"] = ("Accessioned", "Дата поступления"),
            ["field-origin"] = ("Origin", "Происхождение"),
            ["field-custody"] = ("Custody", "Хранение"),
            ["origin-banner"] = ("Made by {0}", "Изготовитель: {0}"),
            ["held-by"] = ("Held by {0}", "Владелец: {0}"),
            ["kept-at"] = ("Kept at {0}", "Место хранения: {0}"),
            ["catalogue"] = ("Catalogue entry", "Карточка предмета"),
            ["custody-record"] = ("Chain of custody", "История хранения"),
            ["trail-Created"] = ("Made and entered in the register", "Изготовлен и внесён в книгу поступлений"),
            ["trail-Booked"] = ("Booked for a match", "Назначен на матч"),
            ["trail-Displayed"] = ("Raised at a match", "Поднят на матче"),
            ["trail-NotDisplayed"] = ("Booked but not raised", "Был назначен, но не поднят"),
            ["trail-Deferred"] = ("Moved to another fixture", "Перенесён на другой матч"),
            ["trail-Restored"] = ("Restored", "Отреставрирован"),
            ["trail-Retired"] = ("Retired and preserved", "Выведен из обращения и сохранён"),
            ["make"] = ("{0} × {1} m, {2} · fabric {3}, letters {4} · {5} carrier(s) needed to raise it",
                "{0} × {1} м, {2} · цвет ткани: {3}, цвет букв: {4} · чтобы поднять, нужно человек: {5}"),
            ["cost"] = ("Paid {0:0.00} units when it was made", "Оплачен при изготовлении: {0:0.00} ед."),
            ["restoration-file"] = ("Open restoration receipt", "Открыть акт реставрации"),
            ["condition"] = ("Condition {0}/100, {1}", "Состояние: {0} из 100, {1}"),
            ["appearances"] = ("Dated appearances", "Выходы на матчах"),
            ["no-appearances"] = ("Not yet raised at a match.", "Ещё ни разу не поднимался на матче."),
            ["appearance"] = ("{0} · {1}\n{2}, {3} · {4} · carried by {5} · wear {6}, condition after {7}",
                "{0} · {1}\n{2}, {3} · {4} · несли: {5} · износ {6}, состояние после: {7}"),
            ["notable"] = ("Notable: {0}", "Отмечено: {0}"),
            ["home"] = ("home", "дома"),
            ["away"] = ("away", "в гостях"),

            ["origin-souvenir"] = ("Source: {0}", "Источник: {0}"),
            ["origin-souvenir-unknown"] = ("Source event not found in the record", "Событие-источник в записях не найдено"),
            ["description"] = ("Saved description", "Описание из записи"),
            ["no-description"] = ("No description was saved with this object.", "Описание к этому предмету не сохранено."),
            ["source-event"] = ("Source event", "Событие-источник"),
            ["source-missing"] = ("The event this object came from is not in the group's record.", "События, с которого привезён предмет, нет в записях группы."),
            ["event-place"] = ("{0} · {1}, {2}", "{0} · {1}, {2}"),
            ["no-outcome"] = ("The event's outcome is not recorded.", "Итог события не записан."),
            ["result-completed"] = ("Completed · {0} took part, {1} needed", "Состоялось · участников: {0}, нужно было: {1}"),
            ["result-understaffed"] = ("Understaffed · {0} took part, {1} needed", "Не хватило участников · пришли: {0}, нужно было: {1}"),
            ["place"] = ("Tournament place {0} of 4", "Место в турнире: {0} из 4"),
            ["tradition"] = ("The event became a tradition.", "Событие стало традицией."),

            ["record-Simulated"] = ("Simulated record", "Смоделированная запись"),
            ["record-Fictional"] = ("Fictional record", "Вымышленная запись"),
            ["record-Unverified"] = ("Unverified record", "Непроверенная запись"),
            ["record-Verified"] = ("Verified record", "Подтверждённая запись"),

            ["material-PaintedCloth"] = ("painted cloth", "расписанная ткань"),
            ["material-SewnFabric"] = ("sewn fabric", "сшитая ткань"),
            ["material-Vinyl"] = ("vinyl", "винил"),
            ["colour-Red"] = ("red", "красный"),
            ["colour-White"] = ("white", "белый"),
            ["colour-Black"] = ("black", "чёрный"),
            ["colour-Blue"] = ("blue", "синий"),
            ["colour-Yellow"] = ("yellow", "жёлтый"),
            ["colour-Green"] = ("green", "зелёный"),
            ["colour-Orange"] = ("orange", "оранжевый"),
            ["colour-Purple"] = ("purple", "фиолетовый"),
            ["condition-good"] = ("good", "хорошее"),
            ["condition-worn"] = ("worn", "потёртое"),
            ["condition-fragile"] = ("fragile", "ветхое"),
            ["condition-beyond use"] = ("beyond use", "непригодное к использованию")
        };
}
