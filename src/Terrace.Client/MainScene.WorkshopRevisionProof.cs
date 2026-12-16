using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

/// <summary>
/// Two saved revisions of the edited stand design, side by side: an earlier one the player picks and
/// the latest. Both grids are the simulator's own pattern for the saved layers, lettered through the shared stand geometry, and
/// the terms are the simulator's estimate of each revision. Everything here only reads: no revision, draft or booking changes.
/// </summary>
public partial class MainScene
{
    private const int RevisionProofCell = 24;

    private sealed record RevisionProofSheet(Label Title, Label Sector, GridContainer Grid);
    private sealed record RevisionProofView(StandDesignRevision Revision, StandSector Sector, StandDesignEstimate Terms, StandLetter?[,] Letters);

    private VBoxContainer _revisionProof, _revisionComparisonHost;
    private Button _reviewEarlierPrint, _reviewLatestPrint, _revisionJump;
    private OptionButton _revisionProofPicker;
    private RevisionProofSheet _revisionProofEarlier, _revisionProofLatest;
    private HBoxContainer _revisionProofChangedRow;
    private Label _revisionProofChanged;
    private GridContainer _revisionProofTerms;

    // The design the choice below belongs to, and the earlier revision the player chose; none means the one before the latest.
    private StandDesignId? _revisionProofDesign;
    private int? _revisionProofPicked;
    // What the picker lists and what the sheets show, so a redraw of the editor does not rebuild an unchanged comparison.
    private string _revisionProofListed, _revisionProofShown;

    private bool RevisionProofBuilt(Node job) =>
        _revisionProof is not null && GodotObject.IsInstanceValid(_revisionProof) && _revisionProof.GetParent() == job;

    private void BuildRevisionProof(Container job)
    {
        _revisionProofListed = _revisionProofShown = null;
        var panel = _revisionProof = new VBoxContainer { Name = "workshop-revision-proof" };
        panel.AddThemeConstantOverride("separation", 6);
        job.AddChild(panel);

        var heading = Columns(panel, 12);
        var title = EditorialLabel(heading, BiographyText("COMPARE REVISIONS", "СРАВНЕНИЕ ВЕРСИЙ"), 24, TerraceDesign.Text);
        title.AddThemeFontOverride("font", _displayFont);
        title.AutowrapMode = TextServer.AutowrapMode.Off;
        title.VerticalAlignment = VerticalAlignment.Center;
        _revisionProofPicker = CultureSelect(heading, BiographyText("Earlier", "Ранняя"));
        _revisionProofPicker.GetParent().GetChild<Label>(0).AddThemeColorOverride("font_color", BoardNote);
        _revisionProofPicker.Name = "workshop-revision-proof-earlier";
        _revisionProofPicker.AccessibilityName = BiographyText("Earlier revision to compare", "Ранняя версия для сравнения");
        _revisionProofPicker.ItemSelected += _ =>
        {
            _revisionProofPicked = int.TryParse(DraftField(_revisionProofPicker), out var number) ? number : null;
            RefreshRevisionProof();
        };

        var proofs = Columns(panel, 6);
        var earlier = DocumentSurface(proofs, "panel_dark", TerraceDesign.Panel, 1, 12, 9);
        var latest = DocumentSurface(proofs, "panel_dark", TerraceDesign.Panel, 1, 12, 9);
        var changes = DocumentSurface(proofs, "panel_raised", TerraceDesign.Panel, 1, 12, 9);
        _revisionProofEarlier = BuildRevisionSheet(earlier, "workshop-revision-proof-earlier-grid");
        _revisionProofLatest = BuildRevisionSheet(latest, "workshop-revision-proof-latest-grid");
        _reviewEarlierPrint = RoomLink(earlier, BiographyText("Use this revision", "К матчу с этой версией"), ReviewEarlierStand);
        _reviewEarlierPrint.Name = "workshop-review-earlier-design";
        _reviewLatestPrint = RoomLink(latest, BiographyText("Use latest revision", "К матчу с последней версией"), ReviewSavedStand);
        _reviewLatestPrint.Name = "workshop-review-latest-design";

        _revisionProofChangedRow = new HBoxContainer();
        _revisionProofChangedRow.AddThemeConstantOverride("separation", 8);
        changes.AddChild(_revisionProofChangedRow);
        var swatch = new ColorRect
        {
            Color = CultureCellColour(StandDesignGeometry.EmptyCell), CustomMinimumSize = new Vector2(18, 18),
            SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore
        };
        _revisionProofChangedRow.AddChild(swatch);
        MarkRevisionCell(swatch);
        _revisionProofChanged = OverviewLabel(_revisionProofChangedRow, string.Empty, 19, TerraceDesign.Focus);
        _revisionProofChanged.Name = "workshop-revision-proof-changed";
        _revisionProofChanged.SizeFlagsHorizontal = SizeFlags.ExpandFill;

        _revisionProofTerms = new GridContainer { Name = "workshop-revision-proof-terms", Columns = 3 };
        _revisionProofTerms.AddThemeConstantOverride("h_separation", 22);
        _revisionProofTerms.AddThemeConstantOverride("v_separation", 5);
        Rule(changes, TerraceDesign.Rule, 1);
        changes.AddChild(_revisionProofTerms);
    }

    private RevisionProofSheet BuildRevisionSheet(Container panel, string name)
    {
        var title = SpreadLabel(panel, string.Empty, 19, TerraceDesign.Text, bold: true);
        var sector = OverviewLabel(panel, string.Empty, 18, BoardNote);
        var board = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ShrinkBegin, MouseFilter = MouseFilterEnum.Ignore };
        TerracePresentation.UseStyle(board, "panel", PaperStyle(TerracePlanView.Spread, TerracePlanView.Spread, 8, 8));
        panel.AddChild(board);
        var grid = new GridContainer { Name = name };
        grid.AddThemeConstantOverride("h_separation", 2);
        grid.AddThemeConstantOverride("v_separation", 2);
        board.AddChild(grid);
        return new RevisionProofSheet(title, sector, grid);
    }

    /// <summary>Shows the comparison under the estimate once the edited design has an earlier revision to compare with.</summary>
    private void RefreshRevisionProof()
    {
        if (_revisionComparisonHost is not { } job || !GodotObject.IsInstanceValid(job)) return;
        var design = _editedDesign is { } id ? _simulator.GetStandDesign(id) : null;
        if (design is null || design.Revisions.Count < 2)
        {
            if (RevisionProofBuilt(job)) _revisionProof.Hide();
            _revisionJump.Hide();
            return;
        }
        if (!RevisionProofBuilt(job)) BuildRevisionProof(job);
        _revisionProof.Show();
        _revisionJump.Show();
        if (_revisionProofDesign != design.Id)
        {
            _revisionProofDesign = design.Id;
            _revisionProofPicked = null;
        }

        var earlier = design.Revisions.Take(design.Revisions.Count - 1).ToList();
        var chosen = earlier.FirstOrDefault(revision => revision.Number == _revisionProofPicked) ?? earlier[^1];
        var listed = $"{design.Id.Value:D}:{design.Revisions.Count}";
        if (listed != _revisionProofListed)
        {
            _revisionProofListed = listed;
            Fill(_revisionProofPicker, Enumerable.Reverse(earlier).Select(revision => (RevisionProofTitle(revision, latest: false), revision.Number.ToString())),
                chosen.Number.ToString());
        }
        else if (DraftField(_revisionProofPicker) != chosen.Number.ToString())
            SetDraftField(_revisionProofPicker, chosen.Number.ToString());

        var fixture = WorkshopEstimateFixture(GetSelectedOrganization());
        var available = fixture is not null && _simulator.ChoreographyFor(GetSelectedOrganization().Id, fixture.Id) is null;
        _reviewEarlierPrint.Visible = _reviewLatestPrint.Visible = available;
        SetAvailability(_reviewLatestPrint, SavedStandMatchesDraft(design) ? null : BiographyText("Save the current changes first.", "Сначала сохраните изменения."));
        var before = ReadRevisionProof(design, chosen);
        var after = ReadRevisionProof(design, design.Latest);
        var comparable = before.Revision.Rows == after.Revision.Rows && before.Revision.Columns == after.Revision.Columns;
        bool Differs(int row, int column) => comparable
            && (before.Terms.Pattern[row][column] != after.Terms.Pattern[row][column] || before.Letters[row, column] != after.Letters[row, column]);
        var changed = 0;
        for (var row = 0; comparable && row < after.Revision.Rows; row++)
            for (var column = 0; column < after.Revision.Columns; column++)
                if (Differs(row, column)) changed++;
        var places = after.Revision.Rows * after.Revision.Columns;
        var changedText = comparable ? BiographyText($"Changed places: {changed} of {places}", $"Изменено мест: {changed} из {places}") : string.Empty;

        var terms = new (string Label, string Earlier, string Latest)[]
        {
            (BiographyText("Budget", "Бюджет"), Money(before.Terms.Budget), Money(after.Terms.Budget)),
            (BiographyText("Holders / places", "Держатели / места"), $"{before.Terms.MinimumParticipants} / {before.Terms.Capacity}",
                $"{after.Terms.MinimumParticipants} / {after.Terms.Capacity}"),
            (BiographyText("Preparation days", "Дней на подготовку"), before.Terms.PreparationDays.ToString(), after.Terms.PreparationDays.ToString()),
            (BiographyText("Quality", "Качество"), $"{before.Terms.EstimatedQuality}/100", $"{after.Terms.EstimatedQuality}/100"),
            (WorkshopUi("layers"), before.Revision.Layers.Count.ToString(), after.Revision.Layers.Count.ToString())
        };

        var shown = string.Join("\n", new[] { RevisionProofTitle(chosen, latest: false), RevisionProofTitle(design.Latest, latest: true),
                RevisionProofSector(before), RevisionProofSector(after), changedText, RevisionProofLetters(before), RevisionProofLetters(after) }
            .Concat(before.Terms.Pattern).Concat(after.Terms.Pattern)
            .Concat(terms.Select(term => $"{term.Label}|{term.Earlier}|{term.Latest}")));
        if (shown == _revisionProofShown) return;
        _revisionProofShown = shown;

        ShowRevisionSheet(_revisionProofEarlier, before, "A  /  " + RevisionProofTitle(chosen, latest: false), changedText, Differs);
        ShowRevisionSheet(_revisionProofLatest, after, "B  /  " + RevisionProofTitle(design.Latest, latest: true), changedText, Differs);
        _revisionProofChangedRow.Visible = comparable;
        _revisionProofChanged.Text = changedText;

        ClearChildren(_revisionProofTerms);
        RevisionTermCell(string.Empty, BoardNote, false);
        RevisionTermCell(RevisionProofNumber(chosen), BoardNote, false);
        RevisionTermCell(RevisionProofNumber(design.Latest), BoardNote, false);
        foreach (var term in terms)
        {
            var differs = term.Earlier != term.Latest;
            RevisionTermCell(term.Label, BoardNote, false);
            RevisionTermCell(term.Earlier, TerraceDesign.Text, false);
            RevisionTermCell(term.Latest, differs ? TerraceDesign.Focus : TerraceDesign.Text, differs);
        }
    }

    /// <summary>
    /// One saved revision as the simulator composes it: its own sector geometry, the estimate (pattern and terms) the simulator
    /// gives that revision, and the letter on each cell from the same layers the estimate draws.
    /// </summary>
    private RevisionProofView ReadRevisionProof(StandDesign design, StandDesignRevision revision)
    {
        var sector = new StandSector(revision.SectorId, revision.SectorLabel, revision.Rows, revision.Columns, revision.Capacity);
        var sound = revision.Layers.Where(layer => LayerSound(layer, sector)).ToArray();
        var top = StandDesignGeometry.Compose(revision.Rows, revision.Columns, sound);
        var letters = new StandLetter?[revision.Rows, revision.Columns];
        for (var row = 0; row < revision.Rows; row++)
            for (var column = 0; column < revision.Columns; column++)
                letters[row, column] = top[row, column] < 0 ? null : StandLetter.At(sound[top[row, column]], row, column);
        return new RevisionProofView(revision, sector, _simulator.EstimateStandDesign(design.Id, revision.Number), letters);
    }

    private void ShowRevisionSheet(RevisionProofSheet sheet, RevisionProofView view, string title, string changedText,
        Func<int, int, bool> differs)
    {
        sheet.Title.Text = title;
        sheet.Sector.Text = RevisionProofSector(view);
        sheet.Grid.AccessibilityName = title;
        sheet.Grid.AccessibilityDescription = changedText.Length == 0 ? sheet.Sector.Text : $"{sheet.Sector.Text}. {changedText}";
        var pattern = view.Terms.Pattern;
        DrawCultureGrid(sheet.Grid, pattern, (row, column) => row < view.Revision.Rows && column < view.Revision.Columns ? view.Letters[row, column] : null,
            RevisionProofCell);
        for (var row = 0; row < view.Revision.Rows && row < pattern.Count; row++)
            for (var column = 0; column < view.Revision.Columns && column < pattern[row].Length; column++)
                if (differs(row, column))
                    MarkRevisionCell(sheet.Grid.GetChild<ColorRect>(row * sheet.Grid.Columns + column));
    }

    /// <summary>A folded comparison mark in one corner leaves the printed colour and lettering readable.</summary>
    private static void MarkRevisionCell(ColorRect cell)
    {
        var marker = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        cell.AddChild(marker);
        marker.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        marker.OffsetLeft = -10;
        marker.OffsetRight = 0;
        marker.OffsetBottom = 10;
        marker.Draw += () =>
        {
            marker.DrawColoredPolygon([new(0, 0), new(10, 0), new(10, 10)], Ink);
            marker.DrawColoredPolygon([new(3, 1), new(9, 1), new(9, 7)], new Color("e8bc66"));
        };
    }

    private void RevisionTermCell(string text, Color colour, bool bold)
    {
        // A wrapping label has no width of its own inside a grid, so table cells stay on one line.
        SpreadLabel(_revisionProofTerms, text, 19, colour, bold: bold).AutowrapMode = TextServer.AutowrapMode.Off;
    }

    private string RevisionProofTitle(StandDesignRevision revision, bool latest) => latest
        ? BiographyText($"Revision {revision.Number} · {MatchDate(revision.SavedOn)} · latest", $"Версия {revision.Number} · {MatchDate(revision.SavedOn)} · последняя")
        : BiographyText($"Revision {revision.Number} · {MatchDate(revision.SavedOn)}", $"Версия {revision.Number} · {MatchDate(revision.SavedOn)}");

    private string RevisionProofNumber(StandDesignRevision revision) => BiographyText($"No. {revision.Number}", $"№ {revision.Number}");

    private string RevisionProofSector(RevisionProofView view) =>
        WorkshopUi("sector-size", WorkshopSector(view.Sector), view.Sector.Columns, view.Sector.Rows);

    private static string RevisionProofLetters(RevisionProofView view) =>
        string.Concat(view.Letters.Cast<StandLetter?>().Select(letter => letter?.Value ?? StandDesignGeometry.EmptyCell));
}
