using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

/// <summary>
/// The museum's edition archive: the group's own printed fanzine editions, read from the saved issues and their publication
/// records. The accession register only takes material objects (banners and souvenirs), so editions are never accessioned or
/// counted there; this desk is a separate, separately labelled point of access mounted in the museum workspace.
/// </summary>
public partial class MainScene
{
    private const string EditionSignerAll = "all";
    private const string EditionSignerCollective = "collective";

    // Selection lives on the scene, not on the nodes, so it survives RefreshAll and the language rebuild.
    private FanzineIssueId? _editionSelected;
    private string _editionSigner = EditionSignerAll;
    private OrganizationId? _editionOwner;
    private List<FanzineIssue> _editionPrinted = new();

    private Control _editionArchive;
    private Button _editionTab;
    private Label _editionHeading;
    private OptionButton _editionSignerPick;
    private ItemList _editionList;
    private VBoxContainer _editionSheet;
    private Label _editionPublisher;
    private Label _editionRecord;
    private Button _editionRecordLink;

    private string EditionUi(string key, params object[] args) => LocalText(EditionText, key, args);

    private void ResetEditionArchive()
    {
        _editionSelected = null;
        _editionSigner = EditionSignerAll;
        _editionOwner = null;
    }

    private void BuildEditionArchive(VBoxContainer museum)
    {
        var desk = DocumentSurface(museum, "panel_dark", new Color("20211f"), 1f, 16, 14);
        _editionArchive = (Control)desk.GetParent();
        _editionArchive.Name = "museum-edition-archive";
        _editionHeading = EditorialLabel(desk, EditionUi("heading"), 31, Sheet);
        _editionHeading.Name = "museum-edition-heading";
        _editionHeading.FocusMode = FocusModeEnum.All;

        var spread = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        spread.AddThemeConstantOverride("separation", 14);
        desk.AddChild(spread);

        // The printed edition itself is the focus: the same paper, masthead and setting as the copy on the fanzine shelf.
        _editionSheet = Panel(spread, PaperStyle(new Color("e6decb"), Ink, 24, 18), 2.4f);
        ((Control)_editionSheet.GetParent()).Name = "museum-edition-sheet";

        var index = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(260, 0) };
        index.AddThemeConstantOverride("separation", 8);
        spread.AddChild(index);
        var signerRow = new HBoxContainer();
        index.AddChild(signerRow);
        OverviewLabel(signerRow, EditionUi("signed-by"), 18, Sheet);
        _editionSignerPick = new OptionButton { Name = "museum-edition-signer", FitToLongestItem = true };
        signerRow.AddChild(_editionSignerPick);
        _editionSignerPick.ItemSelected += _ =>
        {
            _editionSigner = DraftField(_editionSignerPick);
            RefreshEditionArchive();
            _editionSignerPick.GrabFocus();
        };
        Rule(index, Ink, 2);
        _editionList = NewList(170);
        StyleRegisterIndex(_editionList);
        _editionList.Name = "museum-edition-list";
        _editionList.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _editionList.ItemSelected += row => SelectEditionRow((int)row);
        index.AddChild(_editionList);

        // The edition's file: who published it and the group's own dated record of the print run. No object card, no accession.
        var file = DocumentSurface(index, "museum_label", Sheet, 1f, 16, 12);
        ((Control)file.GetParent()).Name = "museum-edition-file";
        _editionPublisher = MuseumField(file, EditionUi("field-publisher"), 19);
        Rule(file, RuleInk, 1);
        _editionRecord = MuseumField(file, EditionUi("field-record"), 19);
        _editionRecord.Name = "museum-edition-record-date";
        _editionRecordLink = RoomLink(file, EditionUi("open-record"), () =>
        {
            if (SelectedEdition() is { } issue) OpenArchiveRecord(issue.HistoryId);
        });
        _editionRecordLink.Name = "museum-edition-record";
        RoomLink(file, EditionUi("open-shelf"), () =>
        {
            if (SelectedEdition() is { } issue) OpenPrintedFanzine(issue.Id);
        }).Name = "museum-edition-shelf";
    }

    private void RefreshEditionArchive()
    {
        var group = GetSelectedOrganization();
        if (_editionOwner != group.Id)
        {
            // Another group's editions are not this group's: nothing selected there carries over.
            _editionOwner = group.Id;
            _editionSelected = null;
            _editionSigner = EditionSignerAll;
        }

        _editionPrinted = _simulator.FanzineIssuesOf(group.Id).Where(issue => issue.OrganizationId == group.Id).ToList();
        var hasEditions = _editionPrinted.Count > 0;
        _editionArchive.Visible = hasEditions;
        if (_editionTab is not null) _editionTab.Visible = hasEditions;
        _editionList.Clear();
        if (!hasEditions)
        {
            _editionSelected = null;
            ClearChildren(_editionSheet);
            return;
        }

        // Only people who actually signed one of these editions are offered; the collective only if it signed one.
        var signers = _editionPrinted.Where(issue => issue.EditorId is not null)
            .GroupBy(issue => issue.EditorId.Value)
            .Select(signed => (Id: signed.Key, Name: CharacterName(signed.Key), Count: signed.Count()))
            .OrderBy(signer => signer.Name, StringComparer.Ordinal).ThenBy(signer => signer.Id.Value)
            .ToList();
        var collective = _editionPrinted.Count(issue => issue.EditorId is null);
        var options = new List<(string Label, string Value)> { (EditionUi("signer-all", _editionPrinted.Count), EditionSignerAll) };
        if (collective > 0) options.Add((EditionUi("signer-collective", collective), EditionSignerCollective));
        options.AddRange(signers.Select(signer => (EditionUi("signer-person", signer.Name, signer.Count), signer.Id.Value.ToString())));
        if (options.All(option => option.Value != _editionSigner)) _editionSigner = EditionSignerAll;
        Fill(_editionSignerPick, options, _editionSigner);

        var shown = _editionPrinted.Where(issue => _editionSigner switch
        {
            EditionSignerAll => true,
            EditionSignerCollective => issue.EditorId is null,
            _ => issue.EditorId?.Value.ToString() == _editionSigner
        }).ToList();
        if (_editionSelected is { } kept && shown.All(issue => issue.Id != kept)) _editionSelected = null;
        _editionSelected ??= shown.Last().Id;

        // Newest first, as on the fanzine shelf; the number is the edition's place in the group's own publication order.
        foreach (var issue in Enumerable.Reverse(shown))
        {
            var row = _editionList.AddItem(EditionUi("row", EditionNumber(issue), FormatDate(issue.PublishedOn), issue.Title));
            _editionList.SetItemMetadata(row, issue.Id.Value.ToString());
            _editionList.SetItemTooltip(row, $"{MatchDate(issue.PublishedOn)} · {issue.Title} · {EditionSignature(issue)}");
            if (issue.Id == _editionSelected)
            {
                _editionList.Select(row);
                _editionList.EnsureCurrentIsVisible();
            }
        }
        ShowEdition(SelectedEdition());
    }

    private void SelectEditionRow(int row)
    {
        if (row < 0 || row >= _editionList.ItemCount || !Guid.TryParse(_editionList.GetItemMetadata(row).AsString(), out var id)) return;
        _editionSelected = new FanzineIssueId(id);
        ShowEdition(SelectedEdition());
    }

    private FanzineIssue SelectedEdition() => _editionPrinted.Find(issue => issue.Id == _editionSelected);

    private int EditionNumber(FanzineIssue issue) => _editionPrinted.FindIndex(item => item.Id == issue.Id) + 1;

    private string EditionSignature(FanzineIssue issue) => issue.EditorId is { } editor
        ? EditionUi("signed", CharacterName(editor)) : EditionUi("signed-collective");

    private void ShowEdition(FanzineIssue issue)
    {
        ClearChildren(_editionSheet);
        if (issue is null) return;
        var group = GetSelectedOrganization();

        // The edition exactly as printed: saved title, saved text, saved signature and print run. Nothing is added to it.
        BoldLabel(_editionSheet, group.Name.ToUpper(UiCulture) + "     № " + EditionNumber(issue) + "     " + MatchDate(issue.PublishedOn),
            17, Burgundy);
        Rule(_editionSheet, Ink, 4);
        EditorialLabel(_editionSheet, issue.Title, 40, Ink).Name = "museum-edition-title";
        AddSupporterPhoto(_editionSheet, "ref13", new Rect2(482, 205, 864, 328), 0, 190, expand: true);
        var columns = new HBoxContainer { Name = "museum-edition-text", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 22);
        _editionSheet.AddChild(columns);
        var (first, second) = FanzineColumns(issue.Text);
        OverviewLabel(columns, first, 20, Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        if (second is not null) OverviewLabel(columns, second, 20, Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        Rule(_editionSheet, RuleInk, 1);
        BoldLabel(_editionSheet, EditionSignature(issue), 19, Ink).Name = "museum-edition-signature";
        OverviewLabel(_editionSheet, FanzinePrintRun(issue), 17, MutedInk);

        // The record link is only offered when the group's archive actually holds this edition's publication record.
        _editionPublisher.Text = group.Name;
        var record = _simulator.VisibleHistory(group.Id).FirstOrDefault(entry => entry.Id == issue.HistoryId);
        _editionRecord.Text = record is null ? EditionUi("record-missing") : EditionUi("record", MatchDate(record.Date));
        _editionRecordLink.Visible = record is not null;
    }

    /// <summary>Opens the museum's edition archive on one of the selected group's printed editions, filtered to its signer.</summary>
    private async void OpenEditionArchive(FanzineIssueId id)
    {
        var group = GetSelectedOrganization();
        var issue = _simulator.FanzineIssuesOf(group.Id).FirstOrDefault(item => item.Id == id && item.OrganizationId == group.Id);
        if (issue is null)
        {
            _statusLabel.Text = EditionUi("refused");
            return;
        }

        // Settle ownership first so the refresh does not treat this as a change of group and drop the selection.
        _editionOwner = group.Id;
        _editionSelected = id;
        _editionSigner = issue.EditorId is { } editor ? editor.Value.ToString() : EditionSignerCollective;
        ShowWorkspace(Workspace.Museum);
        if (_editionTab?.ButtonGroup is { } sections)
            foreach (var tab in sections.GetButtons()) tab.SetPressedNoSignal(tab == _editionTab);
        _statusLabel.Text = EditionUi("opened", issue.Title);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (IsInsideTree() && _editionSelected == id && IsInstanceValid(_editionList) && _editionList.IsVisibleInTree())
            FocusIntakeTarget(_editionList);
    }

    private static readonly IReadOnlyDictionary<string, (string English, string Russian)> EditionText =
        new Dictionary<string, (string English, string Russian)>(StringComparer.Ordinal)
        {
            ["tab"] = ("Edition archive", "Архив изданий"),
            ["heading"] = ("Edition archive", "Архив изданий"),
            ["signed-by"] = ("Signed by", "Подпись"),
            ["signer-all"] = ("Every edition · {0}", "Все номера · {0}"),
            ["signer-collective"] = ("Editorial collective · {0}", "Редколлегия · {0}"),
            ["signer-person"] = ("{0} · {1}", "{0} · {1}"),
            ["row"] = ("№ {0}  ·  {1}  ·  {2}", "№ {0}  ·  {1}  ·  {2}"),
            ["signed"] = ("Signed by {0}", "Подпись: {0}"),
            ["signed-collective"] = ("Signed by the editorial collective", "Подпись: редколлегия"),
            ["field-publisher"] = ("Publisher", "Издатель"),
            ["field-record"] = ("Publication record", "Запись о выпуске"),
            ["record"] = ("Entered {0} in the group's own record", "Внесена {0} во внутренние записи группы"),
            ["record-missing"] = ("This edition's publication record is not in the group's archive.",
                "Записи о выпуске этого номера нет в архиве группы."),
            ["open-record"] = ("Open the publication record", "Открыть запись о выпуске"),
            ["open-shelf"] = ("Read it on the fanzine shelf", "Читать в подшивке фанзинов"),
            ["refused"] = ("That edition was not printed by this group.", "Этот номер группа не печатала."),
            ["opened"] = ("Opened {0} in the edition archive.", "В архиве изданий открыт номер «{0}».")
        };
}
