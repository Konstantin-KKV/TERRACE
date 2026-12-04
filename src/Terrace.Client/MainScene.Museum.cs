using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

/// <summary>
/// The group's accession register and display, sourced from its saved banners and souvenirs.
/// </summary>
public partial class MainScene
{
    private enum MuseumShelf { All, Banners, Souvenirs }

    /// <summary>One object as it stands in the register. Exactly one of <see cref="Banner"/> and <see cref="Souvenir"/> is set.</summary>
    private sealed record MuseumEntry(Guid Id, DateOnly AccessionedOn, string Name, BannerArtifact Banner, SupporterCollectible Souvenir)
    {
        public bool IsBanner => Banner is not null;
    }

    // Selection state lives on the scene, not on the nodes, so it survives RefreshAll, save/reload and the language rebuild.
    private Guid? _museumSelection;
    private OrganizationId? _museumOwner;
    private MuseumShelf _museumShelf = MuseumShelf.All;

    private ItemList _museumList = null!;
    private Control _museumRegister = null!;
    private OptionButton _museumFilter = null!;
    private Control _museumFilterRow = null!;
    private Label _museumCount = null!;
    private Label _museumKicker = null!;
    private Label _museumTitle = null!;
    private Label _museumProvenance = null!;
    private Label _museumCustody = null!;
    private VBoxContainer _museumBody = null!;

    private void BuildMuseum(VBoxContainer parent)
    {
        EditorialLabel(parent, MuseumUi("heading"), 37, Ink);
        BuildMuseumExhibition(parent);

        var spread = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        spread.AddThemeConstantOverride("separation", 22);
        parent.AddChild(spread);

        // Left: the accession register, a ruled book read top to bottom in the order things arrived.
        var register = Panel(spread, PaperStyle(Sheet, RuleInk, 20, 18), 1f);
        _museumRegister = (Control)register.GetParent();
        register.CustomMinimumSize = new Vector2(320, 0);
        EditorialLabel(register, MuseumUi("register"), 26, Ink);
        _museumCount = OverviewLabel(register, string.Empty, 18, MutedInk);
        var filterRow = new HBoxContainer();
        register.AddChild(filterRow);
        _museumFilterRow = filterRow;
        OverviewLabel(filterRow, MuseumUi("shelf"), 18, MutedInk);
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
        Rule(register, Ink, 2);
        _museumList = NewList(380);
        _museumList.Name = "museum-list";
        _museumList.SizeFlagsVertical = SizeFlags.ExpandFill;
        _museumList.FocusMode = FocusModeEnum.All;
        _museumList.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _museumList.ItemSelected += index => SelectMuseumRow((int)index);
        register.AddChild(_museumList);

        // Right: the open object, set like a catalogue entry: what it is, its name, where it came from, then its own record.
        var display = Panel(spread, PaperStyle(new Color("e4e2d6"), Ink, 30, 25), 1.45f);
        _museumKicker = OverviewLabel(display, string.Empty, 18, Burgundy);
        _museumTitle = EditorialLabel(display, string.Empty, 39, Ink);
        _museumTitle.Name = "museum-title";
        _museumProvenance = OverviewLabel(display, string.Empty, 20, Ink);
        _museumProvenance.Name = "museum-provenance";
        _museumCustody = OverviewLabel(display, string.Empty, 18, MutedInk);
        Rule(display, Ink, 1);
        _museumBody = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _museumBody.AddThemeConstantOverride("separation", 8);
        display.AddChild(_museumBody);
    }

    private void RefreshMuseum()
    {
        if (_museumTitle is null || !_museumTitle.IsVisibleInTree()) return;
        var owner = _world.SelectedOrganizationId;
        if (owner != _museumOwner)
        {
            // A different group owns a different collection: nothing selected there carries over.
            _museumOwner = owner;
            _museumSelection = null;
            _museumShelf = MuseumShelf.All;
            ResetMuseumExhibitionDraft();
        }

        var all = owner is { } id ? MuseumEntries(id) : new List<MuseumEntry>();
        _museumRegister.Visible = all.Count > 0;
        var banners = all.Count(entry => entry.IsBanner);
        var souvenirs = all.Count - banners;
        _museumCount.Text = MuseumUi("count", all.Count);
        _museumCount.Visible = all.Count > 0;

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
        if (_museumSelection is { } kept && shown.All(entry => entry.Id != kept))
            _museumSelection = null;
        _museumSelection ??= shown.LastOrDefault()?.Id;

        _museumList.Clear();
        var selectedRow = -1;
        foreach (var entry in shown)
        {
            var kind = MuseumUi(entry.IsBanner ? "kind-banner" : "kind-souvenir");
            var row = _museumList.AddItem(MuseumUi("row", FormatDate(entry.AccessionedOn), kind, entry.Name));
            _museumList.SetItemMetadata(row, entry.Id.ToString());
            _museumList.SetItemTooltip(row, $"{MatchDate(entry.AccessionedOn)} · {kind} · {entry.Name}");
            if (entry.Id == _museumSelection) selectedRow = row;
        }
        if (selectedRow >= 0)
        {
            _museumList.Select(selectedRow);
            _museumList.EnsureCurrentIsVisible();
        }

        ShowMuseumObject(shown.SingleOrDefault(entry => entry.Id == _museumSelection), all.Count == 0);
        RefreshMuseumExhibition(all);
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
        _museumSelection = item.Id.Value;
        if (_museumShelf == MuseumShelf.Banners) _museumShelf = MuseumShelf.All;
        ShowWorkspace(Workspace.Museum);
        _statusLabel.Text = MuseumUi("opened", item.Name);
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
    private List<MuseumEntry> MuseumEntries(OrganizationId owner) =>
        _simulator.BannersOf(owner).Where(banner => banner.OwnerId == owner)
            .Select(banner => new MuseumEntry(banner.Id.Value, banner.CreatedOn, banner.Name, banner, null))
            .Concat(_simulator.CollectiblesOf(owner).Where(item => item.OwnerId == owner)
                .Select(item => new MuseumEntry(item.Id.Value, item.AcquiredOn, item.Name, null, item)))
            .OrderBy(entry => entry.AccessionedOn)
            .ThenBy(entry => entry.IsBanner ? 0 : 1)
            .ThenBy(entry => entry.Name, StringComparer.Ordinal)
            .ThenBy(entry => entry.Id)
            .ToList();

    private void ShowMuseumObject(MuseumEntry entry, bool collectionEmpty)
    {
        ClearChildren(_museumBody);
        _museumCustody.Visible = entry is not null;
        if (entry is null)
        {
            // An empty drawer says so, and says how things get into it, without staging anything.
            _museumKicker.Text = string.Empty;
            _museumTitle.Text = MuseumUi(collectionEmpty ? "empty-title" : "none-selected-title");
            _museumProvenance.Text = MuseumUi(collectionEmpty ? "empty-provenance" : "none-selected");
            _museumCustody.Text = string.Empty;
            return;
        }

        if (entry.Banner is { } banner) ShowMuseumBanner(banner);
        else ShowMuseumSouvenir(entry.Souvenir);
    }

    private void ShowMuseumBanner(BannerArtifact banner)
    {
        var retiredOn = banner.Trail.LastOrDefault(item => item.Kind == BannerProvenanceKind.Retired)?.On;
        var status = banner.Status == BannerStatus.Retired
            ? retiredOn is { } date ? MuseumUi("status-retired", MatchDate(date)) : MuseumUi("status-retired-undated")
            : MuseumUi("status-active");
        _museumKicker.Text = $"{MuseumUi("kind-banner")} · {status}";
        _museumTitle.Text = banner.Name;
        _museumProvenance.Text = MuseumUi("banner-provenance", MatchDate(banner.CreatedOn), CharacterName(banner.CreatorId));
        _museumCustody.Text = MuseumCustody(banner.OwnerId, banner.StorageLocation, banner.Provenance);

        var fabric = CultureCellColour(StandDesignGeometry.Code(banner.Colour));
        var lettering = CultureCellColour(StandDesignGeometry.Code(banner.TextColour));
        var cloth = new PanelContainer
        {
            CustomMinimumSize = new Vector2(220, Math.Clamp(240f * banner.HeightMetres / Math.Max(1, banner.WidthMetres), 72f, 160f)),
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin
        };
        TerracePresentation.UseStyle(cloth, "panel", PaperStyle(fabric, Ink, 22, 12));
        _museumBody.AddChild(cloth);
        var inscription = EditorialLabel(cloth, banner.Slogan ?? string.Empty, 28, lettering);
        inscription.HorizontalAlignment = HorizontalAlignment.Center;
        inscription.VerticalAlignment = VerticalAlignment.Center;
        OverviewLabel(_museumBody, MuseumUi("make", banner.WidthMetres, banner.HeightMetres, MuseumMaterial(banner.Material),
            MuseumColour(banner.Colour), MuseumColour(banner.TextColour), BannerCatalog.CarriersFor(banner.WidthMetres)), 19, Ink);
        OverviewLabel(_museumBody, MuseumUi("cost", banner.Cost), 19, Ink);
        OverviewLabel(_museumBody, MuseumUi("condition", banner.Condition, MuseumConditionLabel(banner.Condition)), 22, Ink);
        var latestRepair = banner.Restorations.LastOrDefault();
        if (latestRepair is not null)
        {
            var conservation = OverviewLabel(_museumBody, $"{MatchDate(latestRepair.On)} · "
                + WorkshopUi("banner-repair-record", latestRepair.PreviousCondition, latestRepair.RestoredCondition, Money(latestRepair.Cost)), 19, Ink);
            conservation.Name = "museum-latest-restoration";
            RoomLink(_museumBody, MuseumUi("restoration-file"), () => OpenArchiveRecord(latestRepair.HistoryId));
        }

        MuseumHeading(MuseumUi("appearances"));
        if (banner.Appearances.Count == 0)
        {
            OverviewLabel(_museumBody, MuseumUi("no-appearances"), 19, MutedInk);
            return;
        }
        foreach (var appearance in banner.Appearances.OrderBy(item => item.Date))
        {
            var fixture = _world.Fixtures.FirstOrDefault(item => item.Id == appearance.FixtureId);
            var match = fixture is not null && _world.Clubs.ContainsKey(fixture.HomeClubId) && _world.Clubs.ContainsKey(fixture.AwayClubId)
                ? FixtureLabel(fixture) : appearance.Ground;
            var line = MuseumUi("appearance", MatchDate(appearance.Date), match, appearance.Ground, appearance.City,
                MuseumUi(appearance.Venue == MatchdayVenue.Home ? "home" : "away"), appearance.Carriers, appearance.Wear, appearance.ConditionAfter);
            OverviewLabel(_museumBody, line, 19, Ink);
            // The simulation writes what made an appearance notable; it has no translation, so it keeps its own wording.
            if (appearance.NotableFor is { } notable)
                OverviewLabel(_museumBody, MuseumUi("notable", notable), 18, Burgundy);
            Rule(_museumBody, RuleInk, 1);
        }
    }

    private void ShowMuseumSouvenir(SupporterCollectible item)
    {
        var source = _simulator.CommunityEventsOf(item.OwnerId).SingleOrDefault(record => record.Id == item.SourceEventId);
        _museumKicker.Text = MuseumUi("kind-souvenir");
        _museumTitle.Text = item.Name;
        _museumProvenance.Text = source is null
            ? MuseumUi("souvenir-provenance-unknown", MatchDate(item.AcquiredOn))
            : MuseumUi("souvenir-provenance", MatchDate(item.AcquiredOn), source.Name);
        _museumCustody.Text = MuseumCustody(item.OwnerId, null, item.Provenance);

        MuseumHeading(MuseumUi("description"));
        if (string.IsNullOrWhiteSpace(item.Description))
            OverviewLabel(_museumBody, MuseumUi("no-description"), 19, MutedInk);
        else
            EditorialLabel(_museumBody, item.Description, 23, Ink);

        MuseumHeading(MuseumUi("source-event"));
        if (source is null)
        {
            OverviewLabel(_museumBody, MuseumUi("source-missing"), 19, MutedInk);
            return;
        }
        OverviewLabel(_museumBody, MuseumUi("event-place", MatchDate(source.EventDate), source.Venue, source.Locality), 19, Ink);
        if (source.Outcome is not { } outcome)
        {
            OverviewLabel(_museumBody, MuseumUi("no-outcome"), 19, MutedInk);
            return;
        }
        OverviewLabel(_museumBody, MuseumUi(outcome.Result == CommunityEventResult.Completed ? "result-completed" : "result-understaffed",
            outcome.Participants.Count, source.RequiredParticipants), 19, Ink);
        if (outcome.TournamentPlace is { } place)
            OverviewLabel(_museumBody, MuseumUi("place", place), 19, Ink);
        if (outcome.TraditionHistoryId is not null)
            OverviewLabel(_museumBody, MuseumUi("tradition"), 19, Burgundy);
    }

    private string MuseumCustody(OrganizationId owner, string storage, DataProvenance provenance)
    {
        var holder = _world.Organizations.TryGetValue(owner, out var organization) ? organization.Name : owner.Value.ToString();
        var parts = new List<string> { MuseumUi("held-by", holder) };
        // Storage is simulation text (a seat or "with the members of …"); it keeps its wording.
        if (!string.IsNullOrWhiteSpace(storage)) parts.Add(MuseumUi("kept-at", storage));
        parts.Add(MuseumUi("record-" + provenance));
        return string.Join(" · ", parts);
    }

    private void MuseumHeading(string text) => EditorialLabel(_museumBody, text, 22, Ink);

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
            ["count"] = ("Entries in the collection · {0}", "Записей в коллекции · {0}"),
            ["shelf"] = ("Show", "Показать"),
            ["shelf-all"] = ("Everything", "Всё"),
            ["shelf-banners"] = ("Banners", "Баннеры"),
            ["shelf-souvenirs"] = ("Souvenirs", "Памятные вещи"),
            ["row"] = ("{0}  ·  {1}  ·  {2}", "{0}  ·  {1}  ·  {2}"),
            ["kind-banner"] = ("Banner", "Баннер"),
            ["kind-souvenir"] = ("Souvenir", "Памятная вещь"),
            ["empty-title"] = ("The collection is empty", "Коллекция пуста"),
            ["empty-provenance"] = ("Make a banner in the workshop or earn a souvenir at a community event.",
                "Сделайте баннер в мастерской или получите памятную вещь на событии болельщиков."),
            ["none-selected-title"] = ("No object open", "Предмет не выбран"),
            ["none-selected"] = ("Choose an entry in the register.", "Выберите запись в книге поступлений."),
            ["refused"] = ("That object is not in this group's collection.", "Этого предмета нет в коллекции группы."),
            ["opened"] = ("Opened {0} in the museum.", "В музее открыт предмет «{0}»."),

            ["status-active"] = ("in use", "в ходу"),
            ["status-retired"] = ("retired {0}", "выведен из обращения {0}"),
            ["status-retired-undated"] = ("retired", "выведен из обращения"),
            ["banner-provenance"] = ("Accessioned {0} · Made by {1}", "Дата поступления: {0} · Изготовитель: {1}"),
            ["held-by"] = ("Held by {0}", "Владелец: {0}"),
            ["kept-at"] = ("kept at {0}", "место хранения: {0}"),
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

            ["souvenir-provenance"] = ("Accessioned {0} · Source: {1}", "Дата поступления: {0} · Источник: {1}"),
            ["souvenir-provenance-unknown"] = ("Accessioned {0} · Source event not found in the record", "Дата поступления: {0} · Событие-источник в записях не найдено"),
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

            ["record-Simulated"] = ("simulated record", "смоделированная запись"),
            ["record-Fictional"] = ("fictional record", "вымышленная запись"),
            ["record-Unverified"] = ("unverified record", "непроверенная запись"),
            ["record-Verified"] = ("verified record", "подтверждённая запись"),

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
