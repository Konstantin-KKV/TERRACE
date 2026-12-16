using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public int StandCredit(OrganizationId id, DateOnly before) => _world.StandCredit(id, before);

    public StandPermission EditionPermission(OrganizationId id, FixtureId match, StandProgramme programme)
    {
        var price = StandEdition.Price(programme);
        if (ChoreographyCancellationUnavailableReason(id, match) != null) return StandPermission.NoMandate;
        if (ChoreographyFor(id, match)!.Edition != null) return StandPermission.AlreadyOrdered;
        var organization = GetOrganization(id);
        var permission = _world.ProgrammePolicy(organization, GetFixture(match), programme);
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
