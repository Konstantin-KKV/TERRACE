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

public enum StandPermission { Approved, NoMandate, AlreadyOrdered, Boycott, Venue, Competition, Club, Funds }

/// <summary>Venue programming, independent of supporter origin. A renderer receives cues, never region identifiers.</summary>
public sealed record StandTradition(string Key, float Singing, float Rhythm, float Home, float Away,
    float PublicDensity, bool AllowsPaper, bool AllowsColourStudy, StandProgramme Signature)
{
    private static readonly StandTradition Common = new("common", .7f, .4f, .65f, .6f, .48f, true, false, StandProgramme.Colours);
    private static readonly Dictionary<Guid, StandTradition> Grounds = new()
    {
        [GroundTransfer.Wharf.Id.Value] = new("wharf",.68f,.78f,.69f,.48f,.57f,true,false,StandProgramme.Paper),
        [Guid.Parse("73000000-0000-0000-0000-000000000001")] = new("bank", .94f,.7f,.8f,.55f,.71f,true,true,StandProgramme.Panorama),
        [Guid.Parse("73000000-0000-0000-0000-000000000002")] = new("oval", .65f,.92f,.65f,.78f,.56f,false,false,StandProgramme.Lights),
        [Guid.Parse("73000000-0000-0000-0000-000000000003")] = new("meadow", .84f,.3f,.62f,.72f,.32f,true,false,StandProgramme.Paper),
        [Guid.Parse("73000000-0000-0000-0000-000000000004")] = new("foundry", .7f,.65f,.85f,.55f,.78f,true,true,StandProgramme.Panorama),
        [Guid.Parse("73000000-0000-0000-0000-000000000006")] = new("harbour", .8f,.4f,.7f,.65f,.48f,true,true,StandProgramme.Paper),
        [Guid.Parse("73000000-0000-0000-0000-000000000007")] = new("common-field", .9f,.35f,.55f,.72f,.24f,false,false,StandProgramme.Colours)
    };

    public static StandTradition For(WorldState world, Fixture fixture) =>
        Grounds.GetValueOrDefault(world.GroundIdOf(fixture)?.Value ?? Guid.Empty, Common);
}

public sealed partial class WorldState
{
    // Successful programmes build a local track record. A failed arrangement cannot buy trust.
    public int StandCredit(OrganizationId id, DateOnly before) => Math.Min(2, Choreographies.Count(c =>
        c.OrganizationId == id && c.Edition?.Result == EditionResult.AsOrdered && c.Outcome?.ResolvedOn < before));

    // A later boycott or credential change cannot revoke a historical performance.
    private int PriorStanding(Organization organization, DateOnly before) =>
        ClubTransitions.Where(t => t.ClubId == organization.ClubId).SelectMany(t => t.Boycotts)
            .Where(b => b.OrganizationId == organization.Id && b.Result != null
                && Fixtures.Any(f => f.Id == b.FixtureId && f.Date < before))
            .Sum(b => b.Result!.ClubStandingChange);

    public StandPermission ProgrammePolicy(Organization organization, Fixture fixture, StandProgramme programme)
    {
        if (ClubTransitions.SelectMany(t => t.Boycotts).Any(b => b.Approved &&
                b.FixtureId == fixture.Id && b.OrganizationId == organization.Id))
            return StandPermission.Boycott;
        var site = StandTradition.For(this, fixture);
        if (programme is StandProgramme.Paper or StandProgramme.Panorama && !site.AllowsPaper)
            return StandPermission.Venue;
        if (programme != StandProgramme.Panorama) return StandPermission.Approved;
        if (fixture.Kind != FootballFixtureKind.Club) return StandPermission.Competition;
        if (!site.AllowsColourStudy) return StandPermission.Venue;
        if (StadiumIdentificationOn(fixture) != null ||
            PriorStanding(organization, fixture.Date) + 4 * StandCredit(organization.Id, fixture.Date) < 0)
            return StandPermission.Club;
        return StandPermission.Approved;
    }
}
