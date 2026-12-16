namespace Terrace.Core;

/// <summary>Optional, fictional art direction for one paid print. Values are persisted.</summary>
public enum StandProgramme { Colours = 1, Paper = 2, Lights = 3, Panorama = 4 }
public enum EditionResult { Absent = 1, ClothOnly = 2, AsOrdered = 3, PermissionWithdrawn = 4 }

public sealed record StandEdition(StandProgramme Programme, DateOnly OrderedOn, decimal Cost, Guid Payment,
    Guid Receipt, EditionResult? Result = null)
{
    public const string Category = "StandEdition";
    public const string Ordered = "StandEditionOrdered";

    // Locked version-one tariff. Changing prices requires preserving this table for historical receipts.
    public static decimal Price(StandProgramme programme) => programme switch
    {
        StandProgramme.Colours => 12m, StandProgramme.Paper => 24m,
        StandProgramme.Lights => 30m, StandProgramme.Panorama => 48m,
        _ => throw new ArgumentOutOfRangeException(nameof(programme))
    };

    public static EditionResult Resolve(ChoreographyResult result, bool withdrawn) => result switch
    {
        ChoreographyResult.NotDisplayed => EditionResult.Absent,
        _ when withdrawn => EditionResult.PermissionWithdrawn,
        ChoreographyResult.Partial => EditionResult.ClothOnly,
        _ => EditionResult.AsOrdered
    };
}
