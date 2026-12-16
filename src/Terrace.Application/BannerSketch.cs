using System.Text.Json;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Application;

public enum BannerStep { Format, Shape, Ink, Text, Adjust, Order, Undo, Redo, Stand, Quote, Review, Finished, Free }

/// <summary>Local artwork only. The client supplies a read-only quote. There is deliberately no campaign or payment handle.</summary>
public sealed class BannerSketch
{
    public const decimal SampleBudget = 300;
    private const int Depth = 32;
    private sealed record Sheet(DesignElement[] Cuts, int Selection);
    private sealed record Record(int Version, BannerStep Step, string Sector, bool Moved, bool Resized,
        Sheet Current, Sheet[] Past, Sheet[] Future);

    private readonly List<Sheet> _past = [], _future = [];
    private readonly HashSet<Guid> _locked = [];
    private Sheet _sheet = new([], -1);
    public BannerStep Step { get; private set; }
    public bool Guided => Step != BannerStep.Free;
    public bool Moved { get; private set; }
    public bool Resized { get; private set; }
    public StandSector Sector { get; private set; } = StandDesignCatalog.PilotSectors[0];
    public IReadOnlyList<DesignElement> Layers => _sheet.Cuts;
    public int Selection => _sheet.Selection;
    public DesignElement? Selected => Selection < 0 ? null : Layers[Selection];
    public bool CanUndo => _past.Count > 0 && (!Guided || Step == BannerStep.Undo);
    public bool CanRedo => _future.Count > 0 && (!Guided || Step == BannerStep.Redo);
    public bool CanChange => Selected is { } cut && !Locked(cut) && !cut.Hidden;
    private bool Locked(DesignElement cut) => cut.LayerId is Guid id && _locked.Contains(id);
    public bool CanAdd => Layers.Count < StandDesignCatalog.MaximumLayers;
    private static Sheet Copy(IEnumerable<DesignElement> layers, int selected) => new(layers.ToArray(), selected);

    public static BannerSketch Edit(StandSector sector, IReadOnlyList<DesignElement> layers, int selected, IEnumerable<Guid> locked)
    {
        var art = new BannerSketch { Step = BannerStep.Free, Sector = sector, _sheet = Copy(layers, selected) };
        art._locked.UnionWith(locked);
        return art;
    }

    private bool Commit(Sheet next)
    {
        if (!Valid(next, Sector) || _sheet.Cuts.SequenceEqual(next.Cuts)) return false;
        if (_past.Count >= Depth) _past.RemoveAt(0);
        _past.Add(_sheet);
        _sheet = next;
        _future.Clear();
        return true;
    }

    private static bool Valid(Sheet? sheet, StandSector sector)
    {
        if (sheet?.Cuts is not { Length: <= StandDesignCatalog.MaximumLayers } cuts ||
            sheet.Selection < -1 || sheet.Selection >= cuts.Length) return false;
        return cuts.All(cut => cut?.LayerId is Guid id && id != Guid.Empty &&
            StandDesignGeometry.ElementProblem(cut, sector.Rows, sector.Columns) == null &&
            StandDesignCatalog.MaterialsFor(cut.Kind).Contains(cut.Material))
            && cuts.Select(c => c.LayerId).Distinct().Count() == cuts.Length;
    }

    public bool Choose(string sector)
    {
        if (Step != BannerStep.Format || StandDesignCatalog.FindSector(sector) is not { } target) return false;
        Sector = target;
        Step = BannerStep.Shape;
        return true;
    }

    public bool Select(int i)
    {
        if (i < -1 || i >= Layers.Count || i == Selection || Guided && Step != BannerStep.Adjust) return false;
        _sheet = _sheet with { Selection = i };
        return true;
    }

    public bool Shape(int row, int column, int height, int width, DesignShape kind)
    {
        if (!CanAdd || Guided && Step != BannerStep.Shape) return false;
        var cut = new DesignElement(DesignElementKind.Shape, row, column, height, width, DesignColour.White, DesignMaterial.Cloth)
            { Shape = kind, LayerId = Guid.NewGuid() };
        if (StandDesignGeometry.ElementProblem(cut, Sector.Rows, Sector.Columns) != null ||
            StandDesignGeometry.FilledCells(cut, Sector.Rows, Sector.Columns) == 0 ||
            !Commit(new([..Layers, cut], Layers.Count))) return false;
        if (Guided) Step = BannerStep.Ink;
        return true;
    }

    public bool Ink(DesignColour colour)
    {
        if (!CanChange || Guided && Step != BannerStep.Ink) return false;
        var next = _sheet.Cuts.ToArray();
        next[Selection] = Selected! with { Colour = colour };
        if (!Commit(new(next, Selection))) return false;
        if (Guided) Step = BannerStep.Text;
        return true;
    }

    public bool AddText(string text)
    {
        text = text.Trim();
        if (!CanAdd || Guided && Step != BannerStep.Text || text.Length == 0 || text.Any(char.IsControl)
            || text.Length > Sector.Columns - (Guided ? 5 : 0)) return false;
        var cut = new DesignElement(DesignElementKind.Text, Sector.Rows / 2 - 1, Guided ? 4 : 0, 1, text.Length,
            DesignColour.Black, DesignMaterial.Cloth) { Text = text, LayerId = Guid.NewGuid() };
        if (!Commit(new([..Layers, cut], Layers.Count))) return false;
        if (Guided) Step = BannerStep.Adjust;
        return true;
    }

    public bool Adjust(int row, int column, int height, int width)
    {
        if (!CanChange || Guided && (Step != BannerStep.Adjust || Selected!.Kind != DesignElementKind.Text)) return false;
        var old = Selected!;
        var next = _sheet.Cuts.ToArray();
        next[Selection] = old with { Row = row, Column = column, Height = height, Width = width };
        if (!Commit(new(next, Selection))) return false;
        if (!Guided) return true;
        Moved |= row != old.Row || column != old.Column;
        Resized |= width != old.Width || height != old.Height;
        if (Moved && Resized) Step = BannerStep.Order;
        return true;
    }

    public bool Reorder(int delta)
    {
        int to = Selection + delta;
        if (!CanChange || delta is not (-1 or 1) || to < 0 || to >= Layers.Count || Locked(Layers[to])
            || Guided && Step != BannerStep.Order) return false;
        var next = _sheet.Cuts.ToArray();
        (next[Selection], next[to]) = (next[to], next[Selection]);
        if (!Commit(new(next, to))) return false;
        if (Guided) Step = BannerStep.Undo;
        return true;
    }

    public bool History(bool undo)
    {
        if (undo ? !CanUndo : !CanRedo) return false;
        var source = undo ? _past : _future;
        (undo ? _future : _past).Add(_sheet);
        _sheet = source[^1];
        source.RemoveAt(source.Count - 1);
        if (Guided) Step = undo ? BannerStep.Redo : BannerStep.Stand;
        return true;
    }

    public bool Inspect(BannerStep page, StandDesignEstimate estimate)
    {
        if (!estimate.IsValid || Guided && Step != page) return false;
        if (!Guided) return true;
        if (page == BannerStep.Stand) Step = BannerStep.Quote;
        else if (page == BannerStep.Quote) Step = BannerStep.Review;
        else if (page == BannerStep.Review && estimate.Budget <= SampleBudget) Step = BannerStep.Finished;
        else return false;
        return true;
    }

    public byte[] Encode()
    {
        if (!Guided) throw new InvalidOperationException("Keep the editing session in the workshop.");
        return JsonSerializer.SerializeToUtf8Bytes(new Record(1, Step, Sector.Id, Moved, Resized, _sheet, [.._past], [.._future]));
    }

    public static BannerSketch? Resume(byte[] bytes)
    {
        if (bytes.Length is 0 or > 262144) return null;
        Record? record;
        try { record = JsonSerializer.Deserialize<Record>(bytes); }
        catch (JsonException) { return null; }
        if (record is not {Version: 1, Step: >= BannerStep.Format and <= BannerStep.Finished, Past: not null, Future: not null} ||
            StandDesignCatalog.FindSector(record.Sector) is not { } sector ||
            record.Past.Length + record.Future.Length > Depth ||
            !Valid(record.Current, sector) || !record.Past.Concat(record.Future).All(s => Valid(s, sector))) return null;
        var cuts = record.Current.Cuts;
        if (cuts.Length != (record.Step < BannerStep.Ink ? 0 : record.Step < BannerStep.Adjust ? 1 : 2)
            || cuts.Any(c => c.Hidden) || cuts.Length > 0 && cuts.Count(c => c.Kind == DesignElementKind.Shape) != 1
            || cuts.Length > 1 && cuts.Count(c => c.Kind == DesignElementKind.Text) != 1
            || record.Step is BannerStep.Ink or BannerStep.Order && record.Current.Selection < 0
            || record.Step == BannerStep.Undo && record.Past.Length == 0
            || record.Step == BannerStep.Redo && record.Future.Length == 0) return null;
        var sketch = new BannerSketch { Step = record.Step, Sector = sector, Moved = record.Moved,
            Resized = record.Resized, _sheet = record.Current };
        sketch._past.AddRange(record.Past);
        sketch._future.AddRange(record.Future);
        return sketch;
    }
}
