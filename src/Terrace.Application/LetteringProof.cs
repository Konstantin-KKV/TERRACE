using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Application;

/// <summary>Advisory proof of the same visible stencil that goes to the stand.</summary>
public readonly record struct LetteringProof(int Printed, int Covered, int Gaps, int OnEdge,
    int LowContrast, int MissingGlyphs, int ScreenPixels)
{
    public bool Small => Printed != 0 && ScreenPixels <= 16;

    public static LetteringProof Inspect(StandSector sector, IReadOnlyList<DesignElement> cuts,
        Func<DesignColour,double> contrast, Func<char,bool> supported, int pixels) =>
        Inspect(sector, cuts, contrast, (_, glyph) => supported(glyph), pixels);

    public static LetteringProof Inspect(StandSector sector, IReadOnlyList<DesignElement> cuts,
        Func<DesignColour,double> contrast, Func<StandTypeface,char,bool> supported, int pixels)
    {
        if (!cuts.Any(c => c.Kind == DesignElementKind.Text && !c.Hidden)) return default;
        var layers = cuts.Where(c => !c.Hidden && StandDesignGeometry.ElementProblem(c,sector.Rows,sector.Columns) == null
            && StandDesignCatalog.MaterialsFor(c.Kind).Contains(c.Material)).ToArray();
        var top = StandDesignGeometry.Compose(sector.Rows,sector.Columns,layers);
        int printed = 0, covered = 0, missing = 0, edge = 0, pale = 0, gaps = 0;
        for (var index = 0; index < layers.Length; index++)
        {
            var cut = layers[index];
            if (cut.Kind != DesignElementKind.Text) continue;
            var opaque = cut with { TransparencyPercent = 0 };
            var faint = contrast(cut.Colour) < 4.5;
            for (var row = cut.Row; row < cut.Row + cut.Height; row++)
            for (var column = cut.Column; column < cut.Column + cut.Width; column++)
            {
                if (StandDesignGeometry.Letter(opaque,row,column) is not char letter) continue;
                if (StandDesignGeometry.Letter(cut,row,column) == null) { gaps++; continue; }
                if (top[row,column] != index) { covered++; continue; }
                printed++;
                if (row == 0 || column == 0 || row == sector.Rows - 1 || column == sector.Columns - 1) edge++;
                if (faint) pale++;
                if (char.IsSurrogate(letter) || char.IsControl(letter) || !supported(cut.Typeface,letter)) missing++;
            }
        }
        return new LetteringProof(printed,covered,gaps,edge,pale,missing,pixels);
    }
}
