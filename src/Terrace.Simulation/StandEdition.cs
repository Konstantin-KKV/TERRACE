using Terrace.Core;

namespace Terrace.Simulation;

public enum StandPermission { Approved, NoMandate, AlreadyOrdered, Boycott, Venue, Competition, Club, Funds }

/// <summary>Venue programming, independent of supporter origin. A renderer receives cues, never region identifiers.</summary>
public sealed record StandTradition(string Key, float Singing, float Rhythm, float Home, float Away,
    float PublicDensity, bool AllowsPaper, bool AllowsColourStudy, StandProgramme Signature)
{
    private static readonly StandTradition Common = new("common", .7f, .4f, .65f, .6f, .48f, true, false, StandProgramme.Colours);
    private static readonly Dictionary<Guid, StandTradition> Grounds = new()
    {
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

public sealed partial class CampaignSimulator
{
    // Successful programmes build a local track record. A failed arrangement cannot buy trust.
    public int StandCredit(OrganizationId id, DateOnly before) => Math.Min(2, _world.Choreographies.Count(c =>
        c.OrganizationId == id && c.Edition?.Result == EditionResult.AsOrdered && c.Outcome?.ResolvedOn < before));

    private StandPermission ProgrammePolicy(Organization organization, Fixture fixture, StandProgramme programme)
    {
        if (_world.ClubTransitions.SelectMany(t => t.Boycotts).Any(b => b.Approved &&
                b.FixtureId == fixture.Id && b.OrganizationId == organization.Id))
            return StandPermission.Boycott;
        var site = StandTradition.For(_world, fixture);
        if (programme is StandProgramme.Paper or StandProgramme.Panorama && !site.AllowsPaper)
            return StandPermission.Venue;
        if (programme != StandProgramme.Panorama) return StandPermission.Approved;
        if (fixture.Kind != FootballFixtureKind.Club) return StandPermission.Competition;
        if (!site.AllowsColourStudy) return StandPermission.Venue;
        if (_world.StadiumIdentificationOn(fixture) != null ||
            _world.AdministrationStanding(organization.Id, organization.ClubId) + 4 * StandCredit(organization.Id, fixture.Date) < 0)
            return StandPermission.Club;
        return StandPermission.Approved;
    }

    public StandPermission EditionPermission(OrganizationId id, FixtureId match, StandProgramme programme)
    {
        var price = StandEdition.Price(programme);
        if (ChoreographyCancellationUnavailableReason(id, match) != null) return StandPermission.NoMandate;
        if (ChoreographyFor(id, match)!.Edition != null) return StandPermission.AlreadyOrdered;
        var organization = GetOrganization(id);
        var permission = ProgrammePolicy(organization, GetFixture(match), programme);
        if (permission != StandPermission.Approved) return permission;
        return organization.Cash < price ? StandPermission.Funds : StandPermission.Approved;
    }

    public StandEdition OrderStandEdition(OrganizationId id, FixtureId match, StandProgramme programme)
    {
        var permission = EditionPermission(id, match, programme);
        if (permission != StandPermission.Approved) throw new InvalidOperationException(permission.ToString());
        var organization = GetOrganization(id);
        var order = ChoreographyFor(id, match)!;
        var cost = StandEdition.Price(programme);
        var payment = _world.NextDeterministicGuid();
        _world.Organizations[id] = organization with { Cash = organization.Cash - cost };
        _world.Transactions.Add(new FinancialTransaction(payment, _world.CurrentDate, -cost, id.Value.ToString(),
            programme.ToString(), StandEdition.Category));
        var entry = RecordOrganizationEvent(organization, StandEdition.Ordered,
            $"{organization.Name} reserved {programme} for {FixtureLabel(GetFixture(match))}. Paid {cost} for the stand programme. No refund.",
            [id.Value, match.Value, order.Id.Value, order.TransactionId, payment]);
        var edition = new StandEdition(programme, _world.CurrentDate, cost, payment, entry.Id.Value);
        _world.Choreographies[_world.Choreographies.IndexOf(order)] = order with { Edition = edition };
        return edition;
    }
}
