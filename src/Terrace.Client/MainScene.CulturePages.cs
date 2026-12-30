using Godot;
using System.Linq;

public partial class MainScene
{
    private ReadingDesk _workshopBook;

    private void FitProgramme()
    {
        FitRegisterRows(_communityArchive, 276);
        FitRegisterRows(_collectibleArchive, 260);
    }

    private void WorkshopPages(VBoxContainer room, Control programme, Control ranks)
    {
        var heading = _workshopHeading;
        var desk = _workshopBook = NewDesk(room, "workshop", Ui("nav-workshop"));
        // Borrow the same living controls for each register without appending either to
        // the design surface. Returning to the bench keeps the brush and undo history.
        var files = new VBoxContainer { Name = "workshop-files", Visible = false };
        desk.Home.AddChild(files);
        programme.Reparent(files, false);
        _collectionSection.GetParent<Control>().Reparent(files, false);
        PaperLink(desk, "bench", "Open workbench", "Развернуть верстак", page =>
        {
            PlacePaper(page, heading);
            PlacePaper(page, _workshopTabs);
            var expand = _expandDraft;
            expand(true);
            _putBack.Push(() => expand(false));
            PlacePaper(page, _cultureError);
            var original = _fanzineText.CustomMinimumSize;
            _fanzineText.CustomMinimumSize = new Vector2(original.X, 425);
            _putBack.Push(() => _fanzineText.CustomMinimumSize = original);
            ExtendList(_passportEntries, 314);
            ExtendList(_chantArchive, _recordedChant == null ? 50 : 205);
            var notes = ColumnBody(page);
            var rehearsal = WorldPhotograph(notes, "bench-rehearsal", "stadium_mountain_ground", 1, 202,
                BiographyText("Matchday", "День матча"), OrganizationName(GetSelectedOrganization().Id));
            SeasonLink(rehearsal, Ui("nav-matchday"), "rehearsal-plan", () => OpenMatchday(null));
            void Tab(long idx) => notes.Visible = idx == 4;
            _workshopTabs.TabChanged += Tab;
            _putBack.Push(() => _workshopTabs.TabChanged -= Tab);
            Tab(_workshopTabs.CurrentTab);
            ShowBannerQuote();
            _putBack.Push(ShowBannerQuote);
        });
        PaperLink(desk, "programme", "Events and collection", "Афиша и коллекция", page =>
        {
            PlacePaper(page, programme);
            PlacePaper(page, _cultureError);
            var sheet = Columns(page);
            PlacePaper(sheet, _programmeLedger, 1.75f);
            PlacePaper(sheet, _collectionSection);
            foreach (var section in new[] { _programmeLedger, _collectionSection })
            {
                var old = section.SizeFlagsVertical;
                section.SizeFlagsVertical = SizeFlags.ShrinkBegin;
                _putBack.Push(() => section.SizeFlagsVertical = old);
            }
            var dates = _communityArchive.CustomMinimumSize;
            var objects = _collectibleArchive.CustomMinimumSize;
            _putBack.Push(() =>
            {
                _communityArchive.CustomMinimumSize = dates;
                _collectibleArchive.CustomMinimumSize = objects;
            });
            FitProgramme();
        });
        PaperLink(desk, "ranking", "Tier board", "Доска рейтинга", page =>
        {
            Frontispiece(page, "stadium_mountain_ground", Ui("nav-workshop"), OrganizationName(GetSelectedOrganization().Id), 182);
            var row = Columns(page);
            PlacePaper(row, ranks, 1.15f);
            var ballot = DocumentSurface(row, "receipt", Sheet);
            EditorialLabel(ballot, BiographyText("Results", "Результаты"), 26, Burgundy);
            Rule(ballot, Ink, 2);
            PlacePaper(ballot, _rankingList);
            ExtendList(_rankingList, 162);
            PlacePaper(ballot, _rankingEvidence);
            PlacePaper(ballot, _applyTier.GetParent<Control>());
            PlacePaper(page, _cultureError);
        });
        _workshopReturn.Reparent(desk.Index, false);
        WorkshopToolSelector(desk, _workshopTabs);
    }

    // Keep the five original pages and their live controls. One selector on the
    // existing rail follows both user selection and deep links from other rooms.
    private void WorkshopToolSelector(ReadingDesk desk, TabContainer tabs)
    {
        if (tabs.GetTabCount() == 0) return;
        var tools = new OptionButton
        {
            Name = "workshop-tool", AccessibilityName = BiographyText("Workshop tools", "Инструменты мастерской"),
            FitToLongestItem = true, MouseDefaultCursorShape = CursorShape.PointingHand
        };
        tools.AddThemeFontOverride("font", _displayFont ?? _labelFont);
        tools.AddThemeFontSizeOverride("font_size", 20);
        for (var i = 0; i < tabs.GetTabCount(); ++i)
            tools.AddItem(tabs.GetTabTitle(i), i);
        desk.Index.AddChild(tools);
        desk.Index.MoveChild(tools, 1);
        tools.TooltipText = string.Join("  /  ", Enumerable.Range(0, tabs.GetTabCount()).Select(tabs.GetTabTitle));
        tools.Select(tabs.CurrentTab);
        tabs.TabsVisible = false;
        tools.ItemSelected += index =>
        {
            tabs.CurrentTab = tools.GetItemId((int)index);
            _campaignScroll.ScrollVertical = 0;
        };
        tabs.TabChanged += index => tools.Select((int)index);
        // The separate events and ranking pages temporarily borrow the whole
        // department. The selector belongs on the summary and open bench only.
        tabs.VisibilityChanged += () => tools.Visible = tabs.IsVisibleInTree();
        tools.Visible = tabs.IsVisibleInTree();
    }

    private void MuseumPages(VBoxContainer room, Control display)
    {
        var desk = _collectionBook = NewDesk(room, "collection", Ui("nav-museum"));
        // Keep keyboard focus on the caption, but mark it in the margin like a catalogue entry.
        TerracePresentation.UseStyle(_museumTitle, "focus", new StyleBoxFlat
        {
            DrawCenter = false, BorderColor = TerraceDesign.Focus, BorderWidthLeft = 5, ExpandMarginLeft = 10
        });
        var exhibition = _exhibitionCaption.GetParent().GetParent<Control>();
        var inspect = PaperLink(desk, "display", "Display case", "Витрина", page =>
        {
            MuseumFileCover(page, false);
            PlacePaper(page, display);
            FocusIntakeTarget(_museumTitle);
        });
        inspect.Name = "museum-tab-display";
        var register = PaperLink(desk, "register", "Register", "Опись", page =>
        {
            MuseumFileCover(page, true);
            var row = Columns(page, 10);
            PlacePaper(row, _museumRegister, .76f);
            PlacePaper(row, display, 2.05f);
            ExtendList(_museumList, 382);
            FitRegisterRows(_museumList, 382);
            FocusIntakeTarget(_museumList.Visible ? _museumList : _museumRegister);
        });
        register.Name = "museum-tab-register";
        _museumExhibitionsTab = PaperLink(desk, "exhibitions", "Exhibitions", "Выставки", page =>
        {
            var row = Columns(page);
            var left = ColumnBody(row, .86f);
            PlacePaper(left, exhibition);
            PlacePaper(left, _museumRegister);
            ExtendList(_museumList, 158);
            FitRegisterRows(_museumList, 158);
            PlacePaper(row, display, 1.55f);
            FocusIntakeTarget(_exhibitionPick.Visible ? _exhibitionPick : _exhibitionCaption);
        });
        _museumExhibitionsTab.Name = "museum-tab-exhibitions";
        _editionTab = PaperLink(desk, "editions", EditionUi("tab"), EditionUi("tab"), page =>
        {
            PlacePaper(page, _editionArchive);
            FitRegisterRows(_editionList, 320);
            FocusIntakeTarget(_editionList);
        });
        _editionTab.Name = "museum-tab-editions";
        PaperLink(desk, "visits", "Tickets and photos", "Билеты и фото", page =>
        {
            void UpdateAlbum()
            {
                ClearChildren(page);
                BuildVisitAlbum(page);
            }
            _refreshFront = UpdateAlbum;
            UpdateAlbum();
        });
    }
}
