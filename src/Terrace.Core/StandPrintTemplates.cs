namespace Terrace.Core;

/// <summary>Original cut sheets. The source survives independent edits, but the saved
/// layers themselves remain the authority for printing, cost and display.</summary>
public static class StandPrintTemplates
{
    public const string Station = "station-v1";
    public const string Floodlights = "floodlights-v1";

    public static bool IsTemplate(string? id) => id is Station or Floodlights ||
        (id?.StartsWith("cut-",StringComparison.Ordinal) == true && RegionalCutSheets.Installed.Contains(id));
    public static bool Fits(int rows, int columns) => rows >= 4 && columns >= 12 &&
        (long)rows * columns <= StandDesignGeometry.MaximumSectorCells;
    public static string Title(string id, bool russian) => id switch
    {
        Station => russian ? "Станция" : "Station",
        Floodlights => russian ? "Прожекторы" : "Floodlights",
        _ when IsTemplate(id) => RegionalCutSheets.Installed.Title(id,russian),
        _ => throw new ArgumentException("Unknown print template.", nameof(id))
    };

    // Cut identities are local to the editor. Inserting a template never spends
    // campaign identifiers and never creates a reservation or a paid order.
    public static DesignElement[] Create(string id, int rows, int columns, DesignColour ink, bool russian)
    {
        if (!IsTemplate(id)) throw new ArgumentException("Unknown print template.", nameof(id));
        if (!Fits(rows, columns)) throw new ArgumentException("This area cannot hold a workshop cut sheet.");
        if (!Enum.IsDefined(ink)) throw new ArgumentOutOfRangeException(nameof(ink));
        var paper = ink is DesignColour.White or DesignColour.Yellow or DesignColour.Orange
            ? DesignColour.Black : DesignColour.White;

        if (id is not (Station or Floodlights))
            return RegionalCutSheets.Installed.Build(id,rows,columns,ink,paper,russian);

        DesignElement Cut(string en, string ru, DesignElementKind kind, int y, int x, int h, int w,
            DesignColour colour, DesignMaterial stock) =>
            new(kind, y, x, h, w, colour, stock)
            {
                LayerId = Guid.NewGuid(), StencilId = id, LayerName = russian ? ru : en,
                Shape = kind == DesignElementKind.Shape ? DesignShape.Rectangle : null
            };

        DesignElement[] Sign(int y, int x, int height, int width, string words) =>
        [
            Cut("Sign cloth", "Полотно", DesignElementKind.FabricBanner, y, x, height, width, ink, DesignMaterial.Cloth),
            Cut("Lettering", "Надпись", DesignElementKind.Text, y + height / 2, x + (width - words.Length) / 2,
                1, words.Length, paper, DesignMaterial.Cloth) with { Text = words }
        ];

        if (id == Station)
        {
            // Leave a clear column between the cab and the platform sign.
            int cab = columns >= 16 ? 5 : 3;
            int width = columns - cab - 2;
            var lamp = ink == DesignColour.Yellow ? DesignColour.Orange : DesignColour.Yellow;
            return
            [
                Cut("Cab", "Кабина", DesignElementKind.Shape, 0, 0, rows - 1, cab, ink, DesignMaterial.Card),
                Cut("Windscreen", "Лобовое стекло", DesignElementKind.Shape, 1, 1, rows - 3, cab - 2, paper, DesignMaterial.Paper),
                Cut("Left headlight", "Левая фара", DesignElementKind.Shape, rows - 2, 0, 1, 1, lamp, DesignMaterial.Foil),
                Cut("Right headlight", "Правая фара", DesignElementKind.Shape, rows - 2, cab - 1, 1, 1, lamp, DesignMaterial.Foil),
                Cut("Wheels", "Колёса", DesignElementKind.Flags, rows - 1, 0, 1, cab, DesignColour.Black, DesignMaterial.Paper),
                Cut("Platform edge", "Край платформы", DesignElementKind.Cards, rows - 2, cab + 1, 1, width, ink, DesignMaterial.Card)
                    with { SecondaryColour = paper, QuarterTurns = 1 },
                .. Sign(1, cab + 1, rows - 3, width, russian ? "ВЫЕЗД" : "AWAY")
            ];
        }

        int bank = rows >= 6 ? 2 : 1;
        int span = columns >= 16 ? 3 : 2;
        return
        [
            Cut("West mast", "Западная мачта", DesignElementKind.Shape, bank, 1, rows - bank, 1, ink, DesignMaterial.Card),
            Cut("East mast", "Восточная мачта", DesignElementKind.Shape, bank, columns - 2, rows - bank, 1, ink, DesignMaterial.Card),
            Cut("West lamps", "Западный свет", DesignElementKind.Flags, 0, 0, bank, span, DesignColour.Yellow, DesignMaterial.Foil)
                with { SecondaryColour = DesignColour.White },
            Cut("East lamps", "Восточный свет", DesignElementKind.Flags, 0, columns - span, bank, span, DesignColour.Yellow, DesignMaterial.Foil)
                with { SecondaryColour = DesignColour.White, Mirrored = true },
            Cut("End flags", "Флаги трибуны", DesignElementKind.Flags, rows - 1, 4, 1, columns - 8, ink, DesignMaterial.Cloth)
                with { SecondaryColour = paper },
            .. Sign(rows - 1 - bank, 3, bank, columns - 6, russian ? "ДОМА" : "HOME")
        ];
    }
}
