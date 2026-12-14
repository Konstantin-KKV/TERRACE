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
    private readonly int _pieces;

    public StandDeployment(IReadOnlyList<string> pattern, Func<int, int, DesignMaterial?>? material,
        Func<int, int, DesignElementKind?>? element)
    {
        int rows = pattern.Count, columns = rows > 0 ? pattern[0].Length : 0;
        if ((long)columns * rows > StandDesignGeometry.MaximumSectorCells || pattern.Any(row => row.Length != columns))
            throw new ArgumentException("Expected a bounded, rectangular display.", nameof(pattern));
        _cells = new Cell[rows, columns];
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
        pieces.Sort();
        foreach (var (_, row, col) in pieces) _cells[row, col] = new Cell(_pieces++, 1, true);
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
