using Terrace.Core;

namespace Terrace.Simulation;

public enum CashbookPaymentKind { HeadquartersRent, DebtRepayment }

public sealed record CashbookPayment(DateOnly Due, decimal Amount, CashbookPaymentKind Kind, OrganizationId? Creditor, EventId? Agreement);

public sealed partial class CampaignSimulator
{
    /// <summary>Agreed cash payments from this group's own books, oldest unpaid date first.
    /// The current lease contributes its next unpaid week. A defaulted advance remains payable until settled.</summary>
    public IReadOnlyList<CashbookPayment> CashbookPaymentsOf(OrganizationId owner)
    {
        GetOrganization(owner);
        var payments = new List<CashbookPayment>();
        if (_world.HeadquartersTenancyOn(owner, _world.CurrentDate) is { } tenancy && NextUnsettledRent(tenancy) is { } due)
            payments.Add(new(due, tenancy.WeeklyRent, CashbookPaymentKind.HeadquartersRent, null, tenancy.HistoryId));

        foreach (var fact in _world.RelationshipFacts)
            if (fact.Kind == RelationshipFactKind.Obligation && fact.From == owner && fact.To is { } creditor
                && fact.IsOpen && fact.DueOn is { } repayment && fact.Amount > 0 && fact.IsKnownTo(owner))
                payments.Add(new(repayment, fact.Amount, CashbookPaymentKind.DebtRepayment, creditor, fact.SourceHistoryId));

        return payments.OrderBy(payment => payment.Due).ToList();
    }
}
