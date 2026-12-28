namespace Terrace.Core;

/// <summary>Fictional seating blocks. Row and column are local to the end and
/// zero based. Home rows start at the pitch and continue behind the rail.</summary>
public sealed record SeatingBlock(int FirstRow, int Rows, int Columns)
{
    public int Seats => checked(Rows * Columns);
    public bool Contains(int row, int column) =>
        row >= FirstRow && row < FirstRow + Rows && column >= 0 && column < Columns;
    public bool Fits(StandSurface work) => work.Rows <= Rows && work.Columns <= Columns && work.Capacity <= Seats;
}

/// <summary>Version one uses the saved ground identity, never a translated
/// caption, played attendance or the number of people drawn in the camera.
/// A physical end includes other spectators beyond the exchange inventory.</summary>
public sealed record StadiumPlan
{
    public const int Revision = 1;
    public string Plate { get; }
    public bool Bowl { get; }
    public int Decks { get; }
    public int Bays { get; }
    public SeatingBlock Lower { get; }
    public SeatingBlock Centre { get; }
    public SeatingBlock Visiting { get; }
    public SeatingBlock Side { get; }
    public int HomeSeats => Lower.Seats + Centre.Seats;
    public int Capacity => HomeSeats + Visiting.Seats + 2 * Side.Seats;

    private StadiumPlan(string plate, bool bowl, int decks, int bays, int columns,
        int frontRows, int centreRows, int visitorRows, int sideRows, int sideColumns)
    {
        Plate = plate;
        Bowl = bowl;
        Decks = decks;
        Bays = bays;
        Lower = new(0, frontRows, columns);
        Centre = new(frontRows, centreRows, columns);
        Visiting = new(0, visitorRows, columns);
        Side = new(0, sideRows, sideColumns);
        if (!Lower.Fits(StandSurface.Lower) || !Centre.Fits(StandSurface.Centre) ||
            Visiting.Seats < 10 || Side.Seats <= 0 || Decks <= 0 || Bays <= 0)
            throw new ArgumentOutOfRangeException(nameof(plate));
    }

    // Same plate order as the existing illustrative view selector. These
    // are game configurations, not researched figures for real stadiums.
    public static IReadOnlyList<StadiumPlan> Templates { get; } = Array.AsReadOnly(new[]
    {
        new StadiumPlan("compact-english", false, 1, 3, 120, 10, 16, 20, 20, 180),
        new StadiumPlan("modern-arena", true, 2, 7, 240, 16, 32, 42, 48, 350),
        new StadiumPlan("eastern-europe", true, 1, 5, 160, 12, 14, 22, 32, 220),
        new StadiumPlan("balkan-terrace", false, 1, 4, 96, 6, 12, 14, 18, 152),
        new StadiumPlan("italian-curved", true, 1, 6, 210, 14, 24, 34, 36, 300),
        new StadiumPlan("south-american", true, 3, 5, 260, 20, 36, 50, 60, 390)
    });

    public static StadiumPlan? Assigned(VenueId ground) => ground.Value.ToString("D") switch
    {
        "73000000-0000-0000-0000-000000000001" => Templates[0],
        "73000000-0000-0000-0000-000000000002" => Templates[4],
        "73000000-0000-0000-0000-000000000003" => Templates[2],
        "73000000-0000-0000-0000-000000000004" => Templates[1],
        "73000000-0000-0000-0000-000000000006" => Templates[3],
        "73000000-0000-0000-0000-000000000007" => Templates[5],
        _ when ground == GroundTransfer.Wharf.Id => Templates[1],
        _ => null
    };

    // Preserve the established appearance of fictional regional saves.
    public static StadiumPlan Illustrative(string key)
    {
        uint code = 2166136261;
        foreach (var c in key) code = unchecked((code ^ c) * 16777619u);
        return Templates[(int)(code % (uint)Templates.Count)];
    }

    public static StadiumPlan? At(WorldState world, VenueId? id)
    {
        if (id is not { } address || !world.Venues.TryGetValue(address, out var venue)) return null;
        return Assigned(address) ?? (venue.Provenance is DataProvenance.Fictional or DataProvenance.Simulated
            ? Illustrative(address.Value.ToString("N")) : null);
    }
}
