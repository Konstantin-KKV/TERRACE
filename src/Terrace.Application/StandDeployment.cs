using Terrace.Core;

namespace Terrace.Application;

/// <summary>
/// A reproducible illustration of an extent, not a reconstruction of individual seat assignments.
/// Cloth is opened by printed area, ignoring blank margins. Discrete pieces are lifted whole,
/// with slightly staggered row fronts. The order never depends on the viewer or current roster.
/// </summary>
public sealed class StandDeployment
{
    private readonly record struct Cell(int Start, int Weight, bool Discrete);
    private readonly Cell[,] _cells;
    private readonly int _fabricArea;
    private readonly byte[,]? _weight;
    private readonly int _rows, _columns;
    private readonly int _pieces;

    public StandDeployment(IReadOnlyList<string> pattern, Func<int, int, DesignMaterial?>? material,
        Func<int, int, DesignElementKind?>? element)
    {
        int rows = pattern.Count, columns = rows > 0 ? pattern[0].Length : 0;
        if ((long)columns * rows > StandDesignGeometry.MaximumSectorCells || pattern.Any(row => row.Length != columns))
            throw new ArgumentException("Expected a bounded, rectangular display.", nameof(pattern));
        _cells = new Cell[rows, columns];
        (_rows,_columns) = (rows,columns);
        var pieces = new List<(int Order, int Row, int Col)>();
        for (int c = 0; c < columns; c++)
        {
            int area = 0;
            for (int r = 0; r < rows; r++)
            {
                if (pattern[r][c] == '.') continue;
                if (material?.Invoke(r, c) is DesignMaterial.Cloth or DesignMaterial.HeavyFabric &&
                    element?.Invoke(r, c) != DesignElementKind.Flags)
                {
                    if (material(r,c) == DesignMaterial.HeavyFabric)
                    {
                        _weight ??= new byte[rows+1,columns+1];
                        for (int j = r; j <= r+1; j++)
                            for (int i = c; i <= c+1; i++)
                                _weight[j,i]++;
                    }
                    _cells[r, c] = new Cell(_fabricArea, 1, false);
                    area++;
                }
                else
                {
                    // A left-to-right wave with neighbouring blocks of up to three places out of phase.
                    int offset = (r * 7 + c / 3 * 3) % 5;
                    pieces.Add((c + offset, r, c));
                }
            }
            if (area == 0) continue;
            for (int r = 0; r < rows; r++)
                if (_cells[r, c].Weight > 0) _cells[r, c] = new Cell(_fabricArea, area, false);
            _fabricArea += area;
        }
        if (_weight != null)
            for (int r = 0; r <= rows; r++)
                for (int c = 0; c <= columns; c++)
                {
                    if (_weight[r,c] == 0) continue;
                    int seams = 0;
                    for (int j = Math.Max(0,r-1); j < Math.Min(rows,r+1); j++)
                        for (int i = Math.Max(0,c-1); i < Math.Min(columns,c+1); i++)
                            if (_cells[j,i].Weight > 0) seams++;
                    _weight[r,c] = (byte)(_weight[r,c]*12/seams);
                }
        _lines = CollectLines();
        pieces.Sort();
        foreach (var (_, row, col) in pieces) _cells[row, col] = new Cell(_pieces++, 1, true);
    }

    // A sewn run may be below a separate flag or a card. Neither can
    // suspend the print. Split the support line at every open seat or step.
    public readonly record struct ClothLine(int Row, int First, int Last);
    private readonly ClothLine[] _lines;
    public ReadOnlySpan<ClothLine> ClothLines => _lines;

    public bool Sewn(int row, int column) =>
        (uint)row < (uint)_rows && (uint)column < (uint)_columns &&
        _cells[row,column] is { Weight: > 0, Discrete: false };

    public bool UpperHem(int row, int column) => Sewn(row,column) && !Sewn(row-1,column);

    private ClothLine[] CollectLines()
    {
        if (_fabricArea == 0) return [];
        var lines = new List<ClothLine>();
        for (int r = 0; r < _rows; r++)
        {
            int first = -1;
            for (int c = 0; c <= _columns; c++)
            {
                if (UpperHem(r,c))
                {
                    if (first < 0) first = c;
                }
                else if (first >= 0)
                {
                    lines.Add(new(r,first,c-1));
                    first = -1;
                }
            }
        }
        return lines.ToArray();
    }

    // Only the recorded extent gets rigging. Keep the two end sockets
    // stationary as the moving edge approaches them during a replay.
    public float LineEnd(ClothLine line, float extent)
    {
        for (int c = line.Last; c >= line.First; c--)
        {
            float open = Fraction(line.Row,c,extent);
            if (open > .0001f) return c + open;
        }
        return line.First;
    }

    public float Fraction(int row, int column, float extent)
    {
        var cell = _cells[row, column];
        if (cell.Weight == 0 || extent <= 0) return 0;
        if (extent >= 1) return 1;
        if (cell.Discrete)
            return cell.Start < (int)MathF.Round(_pieces * extent, MidpointRounding.AwayFromZero) ? 1 : 0;
        return Math.Clamp((_fabricArea * extent - cell.Start) / cell.Weight, 0, 1);
    }

    // Joined panels share a single deformation at every seam, including a
    // heavier lettering layer sewn into light cloth. Blank cells exert no load.
    public float FabricLoad(float x, float y)
    {
        if (_weight == null) return 0;
        float px = Math.Clamp(x,0,1)*_columns, py = Math.Clamp(y,0,1)*_rows;
        int i = Math.Min((int)px,_columns-1), j = Math.Min((int)py,_rows-1);
        float dx = px-i, dy = py-j;
        float top = _weight[j,i]*(1-dx)+_weight[j,i+1]*dx;
        float bottom = _weight[j+1,i]*(1-dx)+_weight[j+1,i+1]*dx;
        return (top*(1-dy)+bottom*dy)/12f;
    }

    // Normalized coordinates on one lifted piece. The same transform is used
    // for a card corner, the printed surface, the pole and the holder's grip.
    public static (float X, float Y) Piece(DesignMaterial? material, bool flag,
        float u, float v, float phase, float wind)
    {
        if (flag)
        {
            float lean = MathF.Sin(phase + wind) * .065f;
            float wave = MathF.Sin(phase + wind * 2 - 5 * u + .46f * v);
            float reach = .82f + .065f * MathF.Sin(phase + wind - 2 * u);
            float y = .055f + v * .685f + u * (.165f * wave + .084f * u);
            return (.084f + (1.22f - y) * lean + u * reach, y);
        }
        float flex = material switch
        {
            DesignMaterial.Card => .010f,
            DesignMaterial.Foil => .092f,
            _ => .043f
        };
        float flutter = MathF.Sin(phase + wind);
        float tilt = MathF.Sin(phase) * .076f + flutter * .027f;
        float bow = 4 * u * (1-u) * flex * MathF.Sin(phase + 2 * wind + v);
        return (.055f + u * .89f + (v-.5f) * tilt * .36f,
            .054f + v * .852f + tilt * (u-.5f) + .05f * flutter + bow);
    }

    // A card turns around its lower crease. The lower edge stays in the same palms
    // through the whole lift. A free sheet or foil takes longer to catch up with it.
    public static (float X, float Y) LiftPanel(DesignMaterial? material, float u, float v,
        float phase, float wind, float raised)
    {
        var still = Piece(material, false, u, v, phase, 0);
        if (v == 1) return still;
        var moving = wind == 0 ? still : Piece(material, false, u, v, phase, wind);
        float free = 1 - v;
        float turn = Math.Clamp(raised, 0, 1.05f);
        float delay = material == DesignMaterial.Card ? 0 : material == DesignMaterial.Foil ? .24f : .14f;
        float hinge = turn - delay * free * MathF.Sin(MathF.PI * turn);
        float air = free * Math.Min(turn, 1);
        float sweep = MathF.Sin(MathF.PI * hinge);
        float x = still.X + (moving.X - still.X) * air + free * .062f * MathF.Cos(phase) * sweep;
        float y = still.Y + (moving.Y - still.Y) * air + free * .73f * (1 - hinge);
        return (x, y);
    }

    // Include the gaps between separate pieces. The camera must not confuse
    // the proportion of paper already lifted with the width of the image.
    public (float Left, float Right) HorizontalBounds(float extent)
    {
        int width = _cells.GetLength(1);
        float left = 1, right = 0;
        for (int c = 0; c < width; c++)
            for (int r = 0; r < _cells.GetLength(0); r++)
            {
                var part = Fraction(r, c, extent);
                if (part <= 0) continue;
                left = MathF.Min(left, (float)c / width);
                right = MathF.Max(right, (c + part) / width);
            }
        return left < right ? (left, right) : (0, 1);
    }
}
