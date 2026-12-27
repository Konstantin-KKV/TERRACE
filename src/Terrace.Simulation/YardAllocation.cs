using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>The temporary Harbour Cup lease covers a single block. It follows
/// the actual ground and competition, never the club's usual home address.</summary>
public sealed record YardAllocation(EventId Source, int Places)
{
    public const string Material = "Mill Yard accepts paper, card and light cloth only.";
    public const string Crew = "This display needs more holders than the temporary block allows.";
    public const string Section = "The Mill Yard allocation covers only one section.";

    public static YardAllocation? For(WorldState world, Fixture fixture) =>
        fixture.Id == InterruptedSeason.First && world.Interruption is { Reissued: {} issued } notice &&
        world.GroundIdOf(fixture) == InterruptedSeason.Yard.Id && fixture.HomeClubId == HarbourLease.Northport &&
        world.CountryOf(InterruptedSeason.Yard.Id)?.Id == HarbourLease.Norhaven &&
        world.Seasons.Any(s => s.CompetitionId == InterruptedSeason.Cup && s.FixtureIds.Contains(fixture.Id))
            ? new(issued, notice.Places()) : null;

    public string? Refusal(StandDesignRevision? cut, int minimum) =>
        cut == null ? minimum > Places ? Crew : null : Refusal(cut.Layers,cut.Rows,cut.Columns,minimum);

    public string? Refusal(IReadOnlyList<DesignElement> layers, int rows, int columns, int minimum)
    {
        if (layers.Any(l => l.Material is DesignMaterial.HeavyFabric or DesignMaterial.Foil &&
                StandDesignGeometry.FilledCells(l,rows,columns)>0))
            return Material;
        return minimum > Places ? Crew : null;
    }
}
