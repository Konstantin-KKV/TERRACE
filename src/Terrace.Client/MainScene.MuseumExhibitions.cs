using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private readonly List<Guid> _exhibitionDraft = new();
    private EventId? _shownExhibitionId;
    private VBoxContainer _exhibitionLabels;
    private Label _exhibitionState;
    private Label _exhibitionCaption = null!;
    private Label _exhibitionObjects = null!;
    private Label _exhibitionContact = null!;
    private Button _exhibitionPick = null!;
    private Button _exhibitionOpen = null!;
    private Button _exhibitionClose = null!;
    private OptionButton _exhibitionRegister = null!;

    private void BuildMuseumExhibition(VBoxContainer parent)
    {
        var caseFile = DocumentSurface(parent, "museum_label", Sheet);
        _exhibitionState = InnerMast(caseFile, "exhibition-door", "material_wood", ExhibitionUi("heading"), "", 94);
        _exhibitionCaption = OverviewLabel(caseFile, string.Empty, 20, Ink);
        _exhibitionCaption.Name = "museum-exhibition-record";
        _exhibitionLabels = new VBoxContainer { Name = "exhibition-accessions" };
        caseFile.AddChild(_exhibitionLabels);
        _exhibitionObjects = OverviewLabel(caseFile, string.Empty, 18, MutedInk);
        _exhibitionObjects.Name = "museum-exhibition-objects";
        _exhibitionContact = OverviewLabel(caseFile, string.Empty, 18, MutedInk);
        _exhibitionContact.Name = "museum-exhibition-contact";

        var actions = new HFlowContainer();
        caseFile.AddChild(actions);
        _exhibitionPick = AddButton(actions, ExhibitionUi("add"), EditMuseumExhibitionDraft);
        _exhibitionPick.Name = "museum-exhibition-pick";
        _exhibitionOpen = AddButton(actions, ExhibitionUi("open"), OpenMuseumExhibition);
        _exhibitionOpen.Name = "museum-exhibition-open";
        PrimaryStyle(_exhibitionOpen);
        _exhibitionClose = AddButton(actions, ExhibitionUi("close"), CloseMuseumExhibition);
        _exhibitionClose.Name = "museum-exhibition-close";

        _exhibitionRegister = new OptionButton { Name = "museum-exhibition-register", FitToLongestItem = false,
            AccessibilityName = ExhibitionUi("register"), ClipText = true, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _exhibitionRegister.ItemSelected += _ =>
        {
            _shownExhibitionId = Guid.TryParse(DraftField(_exhibitionRegister), out var id) ? new EventId(id) : null;
            RefreshMuseum();
        };
        caseFile.AddChild(_exhibitionRegister);
    }

    private void ResetMuseumExhibitionDraft()
    {
        _exhibitionDraft.Clear();
        _shownExhibitionId = null;
    }

    private void RefreshMuseumExhibition(IReadOnlyList<MuseumEntry> collection)
    {
        var owner = GetSelectedOrganization().Id;
        var contact = _simulator.MuseumExhibitionContactsOf(owner).LastOrDefault();
        _exhibitionContact.Visible = contact is not null;
        if (contact is not null)
        {
            var other = _world.Organizations[contact.OwnerId == owner ? contact.PartnerId : contact.OwnerId];
            var status = contact.Status switch
            {
                MuseumContactStatus.AwaitingReply => _russian ? "письмо отправлено" : "letter sent",
                MuseumContactStatus.NoReply => _russian ? "ответа нет" : "no reply",
                MuseumContactStatus.Invited => _russian ? "приглашение получено" : "invitation received",
                MuseumContactStatus.Declined => _russian ? "от приглашения отказались" : "invitation declined",
                MuseumContactStatus.Agreed => _russian ? "вечер согласован" : "evening agreed",
                MuseumContactStatus.Held => _russian ? "вечер состоялся" : "evening held",
                _ => _russian ? "вечер не состоялся" : "evening missed"
            };
            _exhibitionContact.Text = $"{MatchDate(contact.On)} · {other.Name} · {status}";
        }
        var exhibitions = _simulator.MuseumExhibitionsOf(owner);
        var active = exhibitions.FirstOrDefault(entry => entry.ClosedOn is null);
        var shown = exhibitions.FirstOrDefault(entry => entry.Id == _shownExhibitionId);
        var entries = collection.ToDictionary(item => item.Id);
        var caseItem = _simulator.CurrentHeadquartersCase(owner)?.Item;
        _exhibitionDraft.RemoveAll(id => !entries.ContainsKey(id) || caseItem == id);
        if (active is not null) _exhibitionDraft.Clear();

        string RegisterDate(DateOnly first, DateOnly last)
        {
            if (first == last) return MatchDate(first);
            var format = _russian ? "dd.MM.yyyy" : "dd MMM yyyy";
            return ExhibitionUi("register-date", first.ToString(format, UiCulture), last.ToString(format, UiCulture));
        }

        Fill(_exhibitionRegister, new[] { (ExhibitionUi("current"), string.Empty) }
            .Concat(exhibitions.Where(entry => entry.ClosedOn is not null)
                .OrderByDescending(entry => entry.OpenedOn)
                .Select(entry => (RegisterDate(entry.OpenedOn, entry.ClosedOn!.Value),
                    entry.Id.Value.ToString()))), shown?.Id.Value.ToString() ?? string.Empty);
        _exhibitionRegister.Visible = _exhibitionRegister.ItemCount > 1;
        shown ??= active;
        var drafting = shown is null;
        var remove = _museumSelection is { } selected && _exhibitionDraft.Contains(selected);
        _exhibitionPick.Visible = drafting && collection.Count > 0;
        _exhibitionPick.Text = ExhibitionUi(remove ? "remove" : "add");
        _exhibitionPick.Disabled = _museumSelection is null || caseItem == _museumSelection
            || (!remove && _exhibitionDraft.Count == CampaignSimulator.MaximumExhibitionArtifacts);
        _exhibitionOpen.Visible = drafting && collection.Count > 0;
        _exhibitionOpen.Disabled = _exhibitionDraft.Count == 0;
        _exhibitionClose.Visible = shown is { ClosedOn: null };
        _exhibitionCaption.Text = shown is null ? ExhibitionUi(collection.Count == 0 ? "empty" : "draft", _exhibitionDraft.Count,
                CampaignSimulator.MaximumExhibitionArtifacts)
            : shown.ClosedOn is { } closed
                ? shown.OpenedOn == closed ? ExhibitionUi("one-day", MatchDate(closed))
                    : ExhibitionUi("closed-date", MatchDate(shown.OpenedOn), MatchDate(closed))
                : ExhibitionUi("open-date", MatchDate(shown.OpenedOn));
        _exhibitionObjects.Text = string.Join("\n", (shown?.ArtifactIds ?? _exhibitionDraft)
            .Select(id => entries.TryGetValue(id, out var item)
                ? ExhibitionUi("object", item.Name, MatchDate(item.AccessionedOn))
                : ExhibitionUi("not-held")));
        var objects = shown?.ArtifactIds ?? _exhibitionDraft;
        _exhibitionState.Text = drafting ? BiographyText("Hanging plan", "План развески")
            : shown.ClosedOn is null ? BiographyText("On display", "В зале") : BiographyText("Past exhibition", "Прошедшая выставка");
        ClearChildren(_exhibitionLabels);
        var order = 0;
        foreach (var id in objects)
        {
            var label = DocumentSurface(_exhibitionLabels, "museum_label", Sheet, marginX: 12, marginY: 7);
            var line = Columns(label);
            var number = BoldLabel(line, (++order).ToString("00"), 20, Burgundy);
            number.AutowrapMode = TextServer.AutowrapMode.Off;
            if (!entries.TryGetValue(id, out var item))
            {
                OverviewLabel(line, ExhibitionUi("not-held"), 18, MutedInk).SizeFlagsHorizontal = SizeFlags.ExpandFill;
                continue;
            }
            var link = RoomLink(line, item.Name, () =>
            {
                ClearMuseumSearch();
                _museumShelf = MuseumShelf.All;
                _accessionYear = 0;
                _museumSelection = id;
                RefreshMuseum();
                FocusIntakeTarget(_museumTitle);
            });
            link.Name = $"exhibition-open-{id:N}";
            link.SetMeta("object_id", id.ToString("N"));
            link.Icon = TerraceKitArt.Photo(item.IsBanner ? "icon_banner" : "icon_museum");
            link.AddThemeConstantOverride("icon_max_width", 26);
            link.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            link.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            link.Alignment = HorizontalAlignment.Left;
            var stamp = BoldLabel(line, MatchDate(item.AccessionedOn), 17, Ink);
            stamp.AutowrapMode = TextServer.AutowrapMode.Off;
            stamp.AddThemeFontOverride("font", _figureFont);
            stamp.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        }
        _exhibitionObjects.Visible = false;
        _exhibitionLabels.AccessibilityDescription = _exhibitionObjects.Text;
    }

    private void EditMuseumExhibitionDraft()
    {
        if (_museumSelection is not { } id) return;
        if (!_exhibitionDraft.Remove(id) && _exhibitionDraft.Count < CampaignSimulator.MaximumExhibitionArtifacts)
            _exhibitionDraft.Add(id);
        RefreshMuseum();
    }

    private void OpenMuseumExhibition()
    {
        RunCultureAction(() =>
        {
            _simulator.OpenMuseumExhibition(GetSelectedOrganization().Id, _exhibitionDraft);
            ResetMuseumExhibitionDraft();
            return ExhibitionUi("just-opened");
        });
    }

    private void CloseMuseumExhibition()
    {
        var owner = GetSelectedOrganization().Id;
        var active = _simulator.MuseumExhibitionsOf(owner).FirstOrDefault(entry => entry.ClosedOn is null);
        if (active is null) return;
        RunCultureAction(() =>
        {
            _simulator.CloseMuseumExhibition(owner, active.Id);
            _shownExhibitionId = active.Id;
            return ExhibitionUi("just-closed");
        });
    }

    private string ExhibitionUi(string key, params object[] args) => LocalText(ExhibitionText, key, args);

    private static readonly IReadOnlyDictionary<string, (string English, string Russian)> ExhibitionText =
        new Dictionary<string, (string English, string Russian)>(StringComparer.Ordinal)
        {
            ["heading"] = ("Exhibition", "Выставка"),
            ["add"] = ("Add selected object", "Добавить выбранный предмет"),
            ["remove"] = ("Remove selected object", "Убрать выбранный предмет"),
            ["open"] = ("Open exhibition", "Открыть выставку"),
            ["close"] = ("Close exhibition", "Закрыть выставку"),
            ["current"] = ("Current exhibition", "Текущая выставка"),
            ["register"] = ("Exhibition register", "Реестр выставок"),
            ["one-day"] = ("Displayed on {0}", "Прошла {0}"),
            ["register-date"] = ("{0} – {1}", "{0} – {1}"),
            ["empty"] = ("Add to your collection to put on an exhibition.", "Пополните коллекцию, чтобы устроить выставку."),
            ["draft"] = ("Objects selected · {0} of {1}", "Выбрано предметов · {0} из {1}"),
            ["open-date"] = ("Open since {0}", "Открыта с {0}"),
            ["closed-date"] = ("Displayed from {0} to {1}", "Прошла с {0} по {1}"),
            ["object"] = ("{0} · accessioned {1}", "{0} · поступление {1}"),
            ["not-held"] = ("Object no longer held", "Предмет больше не хранится в коллекции"),
            ["just-opened"] = ("Exhibition opened.", "Выставка открыта."),
            ["just-closed"] = ("Exhibition closed and filed.", "Выставка закрыта и внесена в архив.")
        };
}
