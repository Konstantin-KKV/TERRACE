namespace Terrace.Core;

// ----------------------------------------------------------------------------------------------------------------------
// Stand designs
// ----------------------------------------------------------------------------------------------------------------------

/// <summary>Artwork in millimetres. Bleed surrounds the printable area on all four edges.
/// The design grid maps to the print, never to a surveyed stadium distance.</summary>
public sealed record StandPrintFormat(int WidthMm, int HeightMm, int BleedMm)
{
    public static readonly StandPrintFormat Workshop = new(34000, 12000, 300);
    [System.Text.Json.Serialization.JsonIgnore]
    public decimal CanvasWidthM => (WidthMm + 2m * BleedMm) / 1000m;
    [System.Text.Json.Serialization.JsonIgnore]
    public decimal CanvasHeightM => (HeightMm + 2m * BleedMm) / 1000m;
    public (decimal WidthM, decimal HeightM) SizeOf(DesignElement layer, int columns, int rows)
    {
        if (columns <= 0 || rows <= 0 || layer.Width <= 0 || layer.Height <= 0 ||
            layer.Column < 0 || layer.Row < 0 || layer.Column > columns - layer.Width || layer.Row > rows - layer.Height)
            throw new ArgumentOutOfRangeException(nameof(layer));
        return (WidthMm * (decimal)layer.Width / columns / 1000m, HeightMm * (decimal)layer.Height / rows / 1000m);
    }
}

public enum DesignElementKind { Text, Flags, Cards, FabricBanner, Shape }

/// <summary>Stable print identifiers. Campaign keeps the pre-selector lettering of existing designs.</summary>
public enum StandTypeface { Campaign = 0, RobotoCondensed = 1, IBMPlexSans = 2, PTSerif = 3, PTSans = 4 }

public enum DesignMaterial { Paper, Card, Foil, Cloth, HeavyFabric }

public enum DesignColour { Red, White, Black, Blue, Yellow, Green, Orange, Purple }

public enum DesignShape { Rectangle, Diamond, Ellipse, Triangle }

/// <summary>
/// One layer of a stand design: a box of sector cells (<see cref="Row"/> and <see cref="Column"/> are zero-based, from the top-left
/// of the sector) filled according to its <see cref="Kind"/>. See <see cref="StandDesignGeometry.CellColour"/> for which cells of
/// the box each kind actually fills; unfilled cells let the layers beneath show through.
/// </summary>
public sealed record DesignElement(DesignElementKind Kind, int Row, int Column, int Height, int Width, DesignColour Colour, DesignMaterial Material)
{
    /// <summary>Project-local identity retained by revisions. Absent on legacy artwork.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public Guid? LayerId { get; init; }
    /// <summary>Optional editorial name, independent of the lettering printed on the stand.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? LayerName { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Hidden { get; init; }
    /// <summary>Reflect the placed cell layout horizontally, after the quarter turns.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Mirrored { get; init; }
    /// <summary>Origin of an editable built-in cut. This is never a file path or a texture dependency.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? StencilId { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public LocalMosaic? LocalMosaic { get; init; }

    /// <summary>Clockwise 90-degree turns. Width and height describe the placed bounding box.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int QuarterTurns { get; init; }
    /// <summary>Percentage of cells left open to lower layers. Zero reproduces the original solid stencil.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int TransparencyPercent { get; init; }

    /// <summary>Flags: the alternate flag colour (absent leaves gaps). Cards: the colour of every second row (absent is one colour).</summary>
    public DesignColour? SecondaryColour { get; init; }
    /// <summary>Required for <see cref="DesignElementKind.Text"/> (one letter per cell); optional lettering on a fabric banner.</summary>
    public string? Text { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public StandTypeface Typeface { get; init; }
    /// <summary>Required for <see cref="DesignElementKind.Shape"/>.</summary>
    public DesignShape? Shape { get; init; }
}

/// <summary>
/// One saved state of a design. The sector's geometry and capacity are copied in, so a revision stays readable and valid whatever
/// later happens to the sector catalog. <see cref="Layers"/> are ordered bottom to top. A revision is never changed after saving.
/// </summary>
public sealed record StandDesignRevision(
    int Number,
    DateOnly SavedOn,
    string SectorId,
    string SectorLabel,
    int Rows,
    int Columns,
    int Capacity,
    IReadOnlyList<DesignElement> Layers,
    EventId HistoryId)
{
    public StandPrintFormat? PrintFormat { get; init; }
}

/// <summary>
/// A named, reusable 2D stand design. It is an asset only: it holds no price, payment, participant, or fixture. Those belong to
/// each <see cref="Choreography"/> that uses a revision, which copies the terms it was confirmed under.
/// </summary>
public sealed record StandDesign(StandDesignId Id, OrganizationId OwnerId, string Name, CharacterId? DesignerId, DateOnly CreatedOn)
{
    public IReadOnlyList<StandDesignRevision> Revisions { get; init; } = Array.Empty<StandDesignRevision>();
    /// <summary>Designs made in play are <see cref="DataProvenance.Simulated"/>: original to the campaign, owned by a fictional organization.</summary>
    public DataProvenance Provenance { get; init; } = DataProvenance.Simulated;
    public StandDesignRevision Latest => Revisions[^1];
}

/// <summary>
/// The design a choreography was confirmed with, and the terms that came from it on that day. Kept on the commitment so that
/// neither a later revision nor a change of estimation rules alters what was agreed and paid.
/// </summary>
public sealed record ChoreographyDesignTerms(StandDesignId DesignId, int Revision, string SectorId, int Capacity, int PreparationDays, int EstimatedQuality)
{
    public const string LayoutPrefix = "design:";
}

/// <summary>Pure geometry of stand designs: which cells an element fills, how layers compose, and structural validity.</summary>
public static class StandDesignGeometry
{
    // Match orders and the loader must use the same production time before any
    // extra programme day. Hidden layers need no work on the stand.
    public static int LayerDays(DesignElementKind kind) => kind switch
    {
        DesignElementKind.Flags or DesignElementKind.Cards => 1,
        DesignElementKind.Shape or DesignElementKind.Text => 2,
        DesignElementKind.FabricBanner => 3,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    public static int ProductionDays(IEnumerable<DesignElement> layers)
    {
        int count=0, days=0;
        foreach (var layer in layers)
        {
            if (layer.Hidden) continue;
            count++;
            days=Math.Max(days,LayerDays(layer.Kind));
        }
        return days+Math.Max(0,count-1)/2;
    }

    public const int MaximumTextLength = 48;
    public const int MaximumSectorCells = 4096;
    public const char EmptyCell = '.';

    /// <summary>The pattern character of a colour. 'R' and 'W' match the two preset layouts' existing patterns.</summary>
    public static char Code(DesignColour colour) => colour switch
    {
        DesignColour.Red => 'R',
        DesignColour.White => 'W',
        DesignColour.Black => 'K',
        DesignColour.Blue => 'B',
        DesignColour.Yellow => 'Y',
        DesignColour.Green => 'G',
        DesignColour.Orange => 'O',
        DesignColour.Purple => 'P',
        _ => EmptyCell
    };

    /// <summary>The colour the element puts on a sector cell, or null where it leaves the cell open. Integer arithmetic only.</summary>
    public static DesignColour? CellColour(DesignElement element, int row, int column)
    {
        if (element.Hidden) return null;
        var (dr, dc) = (row - element.Row, column - element.Column);
        if (dr < 0 || dc < 0 || dr >= element.Height || dc >= element.Width) return null;
        var (sourceRow, sourceColumn, width, height) = SourceCell(element, dr, dc);
        if (element.LocalMosaic is { } mask && !mask.Covers(sourceRow,sourceColumn,width,height)) return null;
        // Ordered coverage keeps the saved one-colour-per-supporter pattern reproducible.
        if (element.TransparencyPercent > 0 && OpacityThreshold[(sourceRow & 3) * 4 + (sourceColumn & 3)] * 100
                >= (100 - element.TransparencyPercent) * 16) return null;
        switch (element.Kind)
        {
            case DesignElementKind.Flags:
                return (sourceRow + sourceColumn) % 2 == 0 ? element.Colour : element.SecondaryColour;
            case DesignElementKind.Cards:
                if (element.StencilId != null && SymbolRegistry.Resolve(element.StencilId) is { } mark)
                    return mark.InkAt(sourceRow,sourceColumn,width,height) ? element.Colour : element.SecondaryColour;
                return sourceRow % 2 == 0 ? element.Colour : element.SecondaryColour ?? element.Colour;
            case DesignElementKind.FabricBanner:
                return element.Colour;
            case DesignElementKind.Text:
                var index = sourceRow * width + sourceColumn;
                return element.Text is { } text && index < text.Length && !char.IsWhiteSpace(text[index]) ? element.Colour : null;
            case DesignElementKind.Shape:
                // Distances of the cell centre from the box centre, doubled so they stay whole numbers.
                var dx = Math.Abs(2 * sourceColumn + 1 - width);
                var dy = Math.Abs(2 * sourceRow + 1 - height);
                var (w, h) = (width, height);
                var inside = element.Shape switch
                {
                    DesignShape.Rectangle => true,
                    DesignShape.Diamond => dx * h + dy * w <= w * h,
                    DesignShape.Ellipse => (long)dx * dx * h * h + (long)dy * dy * w * w <= (long)w * w * h * h,
                    DesignShape.Triangle => dx * h <= (sourceRow + 1) * w,
                    _ => false
                };
                return inside ? element.Colour : null;
            default:
                return null;
        }
    }

    private static readonly int[] OpacityThreshold = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

    private static (int Row, int Column, int Width, int Height) SourceCell(DesignElement layer, int row, int column)
    {
        if (layer.Mirrored) column = layer.Width - 1 - column;
        return layer.QuarterTurns switch
        {
            1 => (layer.Width - 1 - column, row, layer.Height, layer.Width),
            2 => (layer.Height - 1 - row, layer.Width - 1 - column, layer.Width, layer.Height),
            3 => (column, layer.Height - 1 - row, layer.Height, layer.Width),
            _ => (row, column, layer.Width, layer.Height)
        };
    }

    /// <summary>The letter a text element shows on a cell, or null.</summary>
    public static char? Letter(DesignElement element, int row, int column)
    {
        if (element.Kind != DesignElementKind.Text || CellColour(element, row, column) is null) return null;
        var source = SourceCell(element, row - element.Row, column - element.Column);
        return element.Text![source.Row * source.Width + source.Column];
    }

    /// <summary>The cut for one layer, before other layers cover it. Use the same geometry for a quote and its receipt.</summary>
    public static int FilledCells(DesignElement layer, int rows, int columns)
    {
        if (layer.Hidden) return 0;
        var count = 0;
        for (var row = 0; row < rows; row++)
            for (var column = 0; column < columns; column++)
                if (CellColour(layer, row, column) is not null) count++;
        return count;
    }

    /// <summary>For every sector cell, the index of the top-most layer that fills it, or -1 when the cell is empty.</summary>
    public static int[,] Compose(int rows, int columns, IReadOnlyList<DesignElement> layers)
    {
        var top = new int[rows, columns];
        for (var row = 0; row < rows; row++)
            for (var column = 0; column < columns; column++)
            {
                top[row, column] = -1;
                for (var index = layers.Count - 1; index >= 0; index--)
                    if (CellColour(layers[index], row, column) is not null)
                    {
                        top[row, column] = index;
                        break;
                    }
            }

        return top;
    }

    /// <summary>The composed design as rows of colour codes, in the same form as a preset layout's pattern.</summary>
    public static IReadOnlyList<string> Pattern(int rows, int columns, IReadOnlyList<DesignElement> layers)
    {
        var top = Compose(rows, columns, layers);
        var pattern = new string[rows];
        var line = new char[columns];
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
                line[column] = top[row, column] < 0 ? EmptyCell : Code(CellColour(layers[top[row, column]], row, column)!.Value);
            pattern[row] = new string(line);
        }

        return pattern;
    }

    /// <summary>Returns null when the element is well formed and lies inside a sector of the given size, otherwise the reason.</summary>
    // Giving legacy layers IDs on first edit must not by itself create a paid or saved revision.
    public static bool SameArtwork(IReadOnlyList<DesignElement> saved, IReadOnlyList<DesignElement> draft)
    {
        if (saved.Count != draft.Count) return false;
        for (var index = 0; index < saved.Count; index++)
            if ((saved[index] with { LayerId = null }) != (draft[index] with { LayerId = null })) return false;
        return true;
    }

    public const int MaximumLayerName = 32;

    public static bool ValidLayerName(string? name) => name == null ||
        name.Length is > 0 and <= MaximumLayerName && name.Trim() == name &&
        name.All(c => !char.IsControl(c) && char.GetUnicodeCategory(c) is not
            (System.Globalization.UnicodeCategory.Format or System.Globalization.UnicodeCategory.LineSeparator
            or System.Globalization.UnicodeCategory.ParagraphSeparator or System.Globalization.UnicodeCategory.Surrogate));

    public static string? LayerIdentityProblem(IReadOnlyList<DesignElement> layers)
    {
        if (layers.Any(layer => layer is null)) return "A design cannot contain a missing layer.";
        if (layers.Count > LocalMosaic.MaximumLayers && layers.Any(layer => layer.LocalMosaic is not null))
            return "A traced design exceeds the available layers.";
        if (layers.All(layer => layer.LayerId is null && !layer.Hidden && layer.StencilId is null &&
                layer.LayerName is null && layer.LocalMosaic is null)) return null;
        var ids = new HashSet<Guid>();
        foreach (var layer in layers)
            if (layer.LayerId is not { } id || id == Guid.Empty || !ids.Add(id))
                return "Every layer of an identified design needs a distinct non-empty ID.";
        return layers.All(layer => layer.Hidden) ? "A design needs a visible layer." : null;
    }

    public static string? ElementProblem(DesignElement element, int rows, int columns)
    {
        if (!Enum.IsDefined(element.Typeface) || element.Typeface != StandTypeface.Campaign && element.Kind != DesignElementKind.Text)
            return "invalid lettering style.";
        if (!ValidLayerName(element.LayerName))
            return "invalid layer name.";
        if (element.LocalMosaic is { } mosaic)
        {
            if (element.StencilId != LocalMosaic.Stencil || element.Kind != DesignElementKind.Cards ||
                element.LayerId == null || !mosaic.Valid()) return "invalid private PNG trace.";
        }
        else if (element.StencilId != null && SymbolRegistry.Resolve(element.StencilId) is { } mark)
        {
            if (!mark.Uses.HasFlag(SymbolUse.Workshop) || element.Kind != DesignElementKind.Cards ||
                element.LayerId == null || element.SecondaryColour == null || element.Colour == element.SecondaryColour)
                return "a local motif requires two different card colours.";
        }
        else if (!StandPrintTemplates.IsTemplate(element.StencilId) &&
            element.StencilId is not (null or "stripes-v1" or "flags-v1" or "diamond-v1" or "disc-v1" or "pennant-v1" or "bar-v1"))
            return "unknown artwork source.";
        if (!Enum.IsDefined(element.Kind) || !Enum.IsDefined(element.Colour) || !Enum.IsDefined(element.Material)
            || (element.SecondaryColour is { } secondary && !Enum.IsDefined(secondary)) || (element.Shape is { } shape && !Enum.IsDefined(shape)))
            return "it uses an unknown kind, colour, material, or shape.";
        if (element.QuarterTurns is < 0 or > 3 || element.TransparencyPercent is < 0 or > 100)
            return "its layer transformation is outside the supported range.";
        if (element.Height < 1 || element.Width < 1)
            return "it must be at least one cell high and one cell wide.";
        if (element.Row < 0 || element.Column < 0 || element.Row > rows - element.Height || element.Column > columns - element.Width)
            return $"it does not fit inside the sector ({rows} rows by {columns} columns).";
        if (element.Text is { Length: > MaximumTextLength })
            return $"its text is longer than {MaximumTextLength} characters.";
        if (element.Text is {} line)
            for (int i=0;i<line.Length;i++)
                if (char.IsSurrogate(line[i]))
                {
                    if (!char.IsSurrogatePair(line,i)) return "its text contains a broken character.";
                    i++;
                }
        switch (element.Kind)
        {
            case DesignElementKind.Text:
                if (string.IsNullOrWhiteSpace(element.Text)) return "a text element needs text.";
                if (element.Text.Length > element.Width * element.Height)
                    return $"its text has {element.Text.Length} characters but the box holds {element.Width * element.Height} (one letter per cell).";
                break;
            case DesignElementKind.Shape when element.Shape is null:
                return "a shape element needs a shape.";
        }

        return null;
    }
}

// ----------------------------------------------------------------------------------------------------------------------
// Passports
// ----------------------------------------------------------------------------------------------------------------------

/// <summary>
/// One attended match in a supporter's passport. It references a resolved group plan or an independent trip,
/// at most once per supporter and fixture (see <see cref="WorldState.AddPassportStamp"/>). The
/// ground and city are copied on the day so the stamp keeps saying where the match was. An organization's passport is the set of
/// stamps earned with it. <see cref="HistoryId"/> is the plan's matchday outcome record.
/// </summary>
public sealed record PassportStamp(
    CharacterId CharacterId,
    OrganizationId? OrganizationId,
    FixtureId FixtureId,
    MatchdayPlanId? PlanId,
    DateOnly Date,
    MatchdayVenue Venue,
    ClubId HostClubId,
    string Ground,
    string City,
    EventId HistoryId)
{
    public string? Country { get; init; }
    public PersonalTripId? PersonalTripId { get; init; }
}

// ----------------------------------------------------------------------------------------------------------------------
// Banner artifacts
// ----------------------------------------------------------------------------------------------------------------------

public enum BannerMaterial { PaintedCloth, SewnFabric, Vinyl }

/// <summary>One paid piece references a drawing and the exact edition it was cut from.</summary>
public sealed record BannerCut(Guid Design, int Revision, Guid Seal, BannerId? Parent)
{
    public const string Missing = "Choose a documented banner belonging to this group.";
    public const string Stale = "Use the latest edition for changes. This edition can still be reprinted unchanged.";

    public Guid[] Receipt(BannerId item, OrganizationId owner, CharacterId maker, Guid debit)
    {
        Guid[] keys = [item.Value, owner.Value, maker.Value, debit, Design, Seal];
        return Parent is { } source ? [..keys, source.Value] : keys;
    }

    private static Guid Key(string text) => new(System.Security.Cryptography.SHA256.HashData(
        System.Text.Encoding.UTF8.GetBytes(text)).AsSpan(0, 16));

    // No RNG draw. The same rule is applied to the preceding inventory when reading a save.
    public static BannerCut? Resolve(IReadOnlyList<BannerArtifact> earlier, OrganizationId owner,
        BannerId item, BannerId? parent, string slogan, BannerMaterial material, DesignColour ground,
        DesignColour ink, int width, int height, out string? blocked)
    {
        blocked = null;
        Guid design;
        int revision = 1;
        if (parent is { } source)
        {
            var cloth = earlier.FirstOrDefault(b => b.Id == source && b.OwnerId == owner);
            if (cloth?.Cut is not { } cut)
            {
                blocked = Missing;
                return null;
            }
            if (cloth.Slogan == slogan && cloth.Material == material && cloth.Colour == ground &&
                cloth.TextColour == ink && cloth.WidthMetres == width && cloth.HeightMetres == height)
                return cut with { Parent = source };
            if (earlier.Any(b => b.Cut is { } other && other.Design == cut.Design && other.Revision > cut.Revision))
            {
                blocked = Stale;
                return null;
            }
            design = cut.Design;
            revision = cut.Revision + 1;
        }
        else design = Key($"cloth-v1/{owner.Value:N}/{item.Value:N}");
        var seal = Key(FormattableString.Invariant($"proof-v1/{design:N}/{revision}/{(int)material}/{(int)ground}/{(int)ink}/{width}/{height}/{slogan}"));
        return new(design, revision, seal, parent);
    }
}

public enum BannerStatus { Active, Retired }

public enum BannerProvenanceKind { Created, Booked, Displayed, NotDisplayed, Retired, Restored, Deferred }

/// <summary>One line of a banner's own record: what happened to the object, when, and the historical record that says so.</summary>
public sealed record BannerProvenanceEntry(DateOnly On, BannerProvenanceKind Kind, string Note, EventId HistoryId);
public sealed partial record BannerRestoration(DateOnly On, int PreviousCondition, int RestoredCondition, decimal Cost, Guid TransactionId, EventId HistoryId)
{
    public const string LedgerCategory = "Banner restoration";
    public const string HistoryType = "BannerRestored";
}

/// <summary>A banner promised to an upcoming fixture. Turned into an appearance, or a recorded non-appearance, on matchday.</summary>
public sealed record BannerBooking(FixtureId FixtureId, DateOnly BookedOn, EventId HistoryId, bool HandFlag = false)
{
    public const int FlagMinimum = 40;
    public const string Unsuitable = "A hand flag needs 2 × 1 m painted or sewn cloth in at least 40/100 condition.";
    // The fourth key links a handheld booking directly to the paid cloth receipt.
    public static Guid[] Keys(BannerArtifact cloth, FixtureId game, bool handFlag) => handFlag
        ? [cloth.Id.Value, cloth.OwnerId.Value, game.Value, cloth.CreationHistoryId.Value]
        : [cloth.Id.Value, cloth.OwnerId.Value, game.Value];
}

/// <summary>
/// One match at which the banner was actually raised. <see cref="NotableFor"/> is set when the appearance was a first or stood
/// out; it is null for an ordinary one.
/// </summary>
public sealed record BannerAppearance(
    FixtureId FixtureId,
    DateOnly Date,
    MatchdayVenue Venue,
    string Ground,
    string City,
    int Carriers,
    int Wear,
    int ConditionAfter,
    string? NotableFor,
    EventId HistoryId)
{
    public bool HandFlag { get; init; }
    // Null on legacy entries, where the gate count was recorded instead of names.
    public IReadOnlyList<CharacterId>? Assigned { get; init; }
}

/// <summary>One place on the rail per attendee. A roll lacking its full crew consumes no hands.</summary>
public sealed record BannerLift(BannerArtifact Cloth, EventId Booking, int Free, IReadOnlyList<CharacterId> Assigned)
{
    public bool HandFlag { get; init; }
    public bool TooWorn { get; init; }
    public const int MetresPerCarrier=3;
    public static int Required(int width) => 1+(width-1)/MetresPerCarrier;
    public int Needed => Required(Cloth.WidthMetres);
    public bool Raised => Assigned.Count==Needed;
    public static BannerLift Take(BannerArtifact cloth,EventId booking,IReadOnlyList<CharacterId> roster,HashSet<CharacterId> taken,
        bool handFlag=false, int? previousCondition=null)
    {
        var free=roster.Where(id=>!taken.Contains(id)).Distinct().ToArray();
        int n=Required(cloth.WidthMetres);
        bool unsuitable=handFlag && (!cloth.FlagSize || (previousCondition ?? cloth.Condition) < BannerBooking.FlagMinimum);
        var team=!unsuitable && free.Length>=n ? free.Take(n).ToArray() : Array.Empty<CharacterId>();
        taken.UnionWith(team);
        return new(cloth,booking,free.Length,team) { HandFlag=handFlag, TooWorn=unsuitable };
    }
}

/// <summary>
/// A persistent banner. The name, maker, design, size, material, price, and creation record never change; condition, status,
/// bookings, appearances, and the provenance trail only grow or move forward. <see cref="Condition"/> runs from 100 (new) to 0.
/// </summary>
public sealed record BannerArtifact(
    BannerId Id,
    string Name,
    OrganizationId OwnerId,
    CharacterId CreatorId,
    DateOnly CreatedOn,
    string Slogan,
    BannerMaterial Material,
    DesignColour Colour,
    DesignColour TextColour,
    int WidthMetres,
    int HeightMetres,
    decimal Cost,
    Guid TransactionId,
    EventId CreationHistoryId)
{
    public int Condition { get; init; } = 100;
    // Later wear or repair must not change a past flag's eligibility.
    public int ConditionBefore(EventId id)
    {
        int condition=100;
        foreach (var entry in Trail)
        {
            if (entry.HistoryId==id) return condition;
            if (entry.Kind==BannerProvenanceKind.Displayed &&
                Appearances.FirstOrDefault(a=>a.HistoryId==entry.HistoryId) is { } use)
                condition=use.ConditionAfter;
            if (entry.Kind==BannerProvenanceKind.Restored &&
                Restorations.FirstOrDefault(a=>a.HistoryId==entry.HistoryId) is { } repair)
                condition=repair.RestoredCondition;
        }
        throw new InvalidDataException("Cloth history is missing a receipt.");
    }

    public BannerCut? Cut { get; init; }
    public static bool FitsHandFlag(int width, int height, BannerMaterial material) =>
        width == 2 && height == 1 && material is BannerMaterial.PaintedCloth or BannerMaterial.SewnFabric;
    public bool FlagSize => FitsHandFlag(WidthMetres, HeightMetres, Material);
    public BannerStatus Status { get; init; } = BannerStatus.Active;
    public string StorageLocation { get; init; } = string.Empty;
    public IReadOnlyList<BannerBooking> Bookings { get; init; } = Array.Empty<BannerBooking>();
    public IReadOnlyList<BannerAppearance> Appearances { get; init; } = Array.Empty<BannerAppearance>();
    public IReadOnlyList<BannerRestoration> Restorations { get; init; } = Array.Empty<BannerRestoration>();
    public IReadOnlyList<BannerProvenanceEntry> Trail { get; init; } = Array.Empty<BannerProvenanceEntry>();
    public DataProvenance Provenance { get; init; } = DataProvenance.Simulated;
    public int NotableAppearances => Appearances.Count(appearance => appearance.NotableFor is not null);
}
