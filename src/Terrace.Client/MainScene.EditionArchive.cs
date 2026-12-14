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
    private Control _editionSignerRow;
    private OptionButton _editionSignerPick;
    private ItemList _editionList;
    private EditionPlate _editionPlate;
    private Control _editionFile;
    private Label _editionPublisher;
    private Label _editionRun;
    private Control _editionLedgerField;
    private Label _editionLedger;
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
        var desk = DocumentSurface(museum, "panel_dark", new Color("20211f"), 1f, 18, 16);
        _editionArchive = (Control)desk.GetParent();
        _editionArchive.Name = "museum-edition-archive";
        var mast = Columns(desk);
        _editionHeading = EditorialLabel(mast, EditionUi("heading"), 35, Sheet);
        _editionHeading.AddThemeFontOverride("font", _editorialFont);
        _editionHeading.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var imprint = BoldLabel(mast, BiographyText("PRINT ARCHIVE", "АРХИВ ПЕЧАТИ"), 18, new Color("d5bd98"));
        imprint.AutowrapMode = TextServer.AutowrapMode.Off;
        imprint.AddThemeFontOverride("font", _figureFont);
        imprint.VerticalAlignment = VerticalAlignment.Center;
        Rule(desk, new Color("a99c7e"), 2);
        _editionHeading.Name = "museum-edition-heading";
        _editionHeading.FocusMode = FocusModeEnum.All;
        OverviewLabel(desk, EditionUi("note"), 17, new Color("d5bd98"));

        var spread = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        spread.AddThemeConstantOverride("separation", 16);
        desk.AddChild(spread);

        // The printed edition itself is the focus: the same newsprint, masthead and setting as the copy on the fanzine shelf.
        _editionPlate = BuildEditionPlate(spread, "museum-edition", 2.4f);

        var index = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(280, 0) };
        index.AddThemeConstantOverride("separation", 8);
        spread.AddChild(index);
        // The signer filter only earns its place once more than one hand has signed an edition.
        var signerRow = new HBoxContainer();
        _editionSignerRow = signerRow;
        index.AddChild(signerRow);
        OverviewLabel(signerRow, EditionUi("signed-by"), 18, Sheet);
        _editionSignerPick = new OptionButton { Name = "museum-edition-signer", FitToLongestItem = false, ClipText = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill };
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

        // The edition's file: publisher, print run, the cashbook line and the group's own dated record, each found by the
        // identifiers the issue saved. No object card, no accession.
        var file = DocumentSurface(index, "museum_label", Sheet, 1f, 16, 12);
        _editionFile = (Control)file.GetParent();
        _editionFile.Name = "museum-edition-file";
        _editionPublisher = MuseumField(file, EditionUi("field-publisher"), 19);
        Rule(file, RuleInk, 1);
        _editionRun = MuseumField(file, EditionUi("field-run"), 18);
        _editionRun.Name = "museum-edition-run";
        _editionLedger = MuseumField(file, EditionUi("field-ledger"), 18);
        _editionLedger.Name = "museum-edition-ledger";
        _editionLedgerField = (Control)_editionLedger.GetParent();
        Rule(file, RuleInk, 1);
        _editionRecord = MuseumField(file, EditionUi("field-record"), 18);
        _editionRecord.Name = "museum-edition-record-date";
        _editionRecordLink = RoomLink(file, EditionUi("open-record"), () =>
        {
            if (SelectedEdition() is { } issue) OpenArchiveRecord(issue.HistoryId);
        });
        _editionRecordLink.Name = "museum-edition-record";
        _editionRecordLink.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _editionRecordLink.Alignment = HorizontalAlignment.Left;
        _editionRecordLink.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var shelf = RoomLink(file, EditionUi("open-shelf"), () =>
        {
            if (SelectedEdition() is { } issue) OpenPrintedFanzine(issue.Id);
        });
        shelf.Name = "museum-edition-shelf";
        shelf.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        shelf.Alignment = HorizontalAlignment.Left;
        shelf.AutowrapMode = TextServer.AutowrapMode.WordSmart;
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
            ShowEdition(null);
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
        // With a single signer, "every edition" and "that signer" are the same list: the filter would only be noise.
        _editionSignerRow.Visible = options.Count > 2;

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
        if (IssueAt(_editionList, row) is not { } id) return;
        _editionSelected = id;
        ShowEdition(SelectedEdition());
    }

    private FanzineIssue SelectedEdition() => _editionPrinted.Find(issue => issue.Id == _editionSelected);

    private int EditionNumber(FanzineIssue issue) => _editionPrinted.FindIndex(item => item.Id == issue.Id) + 1;

    private string EditionSignature(FanzineIssue issue) => issue.EditorId is { } editor
        ? EditionUi("signed", CharacterName(editor)) : EditionUi("signed-collective");

    /// <summary>Date, print run and price of one edition, as its file card and the shelf's card both state them.</summary>
    private string EditionRun(FanzineIssue issue) =>
        EditionUi("run", MatchDate(issue.PublishedOn), issue.Copies, Money(issue.Cost));

    private void ShowEdition(FanzineIssue issue)
    {
        _editionFile.Visible = issue is not null;
        if (issue is null)
        {
            ClearEditionPlate(_editionPlate);
            _editionPublisher.Text = _editionRun.Text = _editionLedger.Text = _editionRecord.Text = string.Empty;
            return;
        }
        var group = GetSelectedOrganization();

        // The edition exactly as printed: saved title, saved text, saved signature and print run. Nothing is added to it.
        FillEditionPlate(_editionPlate, issue, EditionNumber(issue), group.Name);

        _editionPublisher.Text = group.Name;
        _editionRun.Text = EditionRun(issue);
        // The cashbook line is the transaction this issue saved when it was paid for; it is shown only if the ledger holds it.
        var payment = EditionPayment(issue);
        _editionLedgerField.Visible = payment is not null;
        _editionLedger.Text = payment is null ? string.Empty
            : EditionUi("ledger", MatchDate(payment.Date), Money(Math.Abs(payment.Amount)));
        // The record link is only offered when the group's archive actually holds this edition's publication record.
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
            ["note"] = ("The group's fanzines as they were printed, kept as paper apart from the object register.",
                "Фанзины группы в том виде, в каком их отпечатали; бумага хранится отдельно от описи предметов."),
            ["signed-by"] = ("Signed by", "Подпись"),
            ["signer-all"] = ("Every edition · {0}", "Все номера · {0}"),
            ["signer-collective"] = ("Editorial collective · {0}", "Редколлегия · {0}"),
            ["signer-person"] = ("{0} · {1}", "{0} · {1}"),
            ["row"] = ("No. {0}  ·  {1}  ·  {2}", "№ {0}  ·  {1}  ·  {2}"),
            ["signed"] = ("Signed by {0}", "Подпись: {0}"),
            ["signed-collective"] = ("Signed by the editorial collective", "Подпись: редколлегия"),
            ["ear-number"] = ("No. {0}", "№ {0}"),
            ["ear-run"] = ("{0} copies", "{0} экз."),
            ["folio"] = ("{0} · signed edition", "{0} · подписанный номер"),
            ["stamp"] = ("Printed {0}", "Отпечатан {0}"),
            ["imprint"] = ("Published by {0} in a run of {1} copies, paid {2} from the group's cash.",
                "Издатель: {0}. Тираж {1} экз., оплачено {2} из кассы группы."),
            ["field-publisher"] = ("Publisher", "Издатель"),
            ["field-run"] = ("Print run", "Тираж"),
            ["run"] = ("{0} · {1} copies · paid {2}", "{0} · {1} экз. · оплачено {2}"),
            ["field-ledger"] = ("Cashbook entry", "Запись в кассе"),
            ["ledger"] = ("{0} · {1} paid for printing", "{0} · за печать уплачено {1}"),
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
