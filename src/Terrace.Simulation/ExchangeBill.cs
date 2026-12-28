using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>One side's share of an exchange only. Rehearsals, displays and any
/// personal travel are separate. Reopening this statement never settles it again.</summary>
public sealed record ExchangeBill(decimal Agreement,decimal Room,decimal Plan,decimal Returned,
    int? MatchAttendance,int? FestivalAttendance,EventId? Result)
{
    public decimal Entry {get;init;}
    public decimal Net=>Agreement+Room+Entry+Plan-Returned;
}

public sealed partial class CampaignSimulator
{
    public ExchangeBill? ExchangeStatement(OrganizationId group,FixtureId fixture)
    {
        if (_world.SelectedOrganizationId!=group) return null;
        var program=_world.InternationalPrograms.SingleOrDefault(p=>p.FixtureId==fixture);
        if (program==null || program.OrganizerId!=group && program.PartnerId!=group) return null;
        var owner=program.OrganizerId==group;
        var plan=CancelledMatchdayPlanFor(group,fixture) ?? MatchdayPlanFor(group,fixture);
        var outcome=program.Festival?.Result;
        int? visiting=program.Outcome==null ? null : plan?.Outcome?.Attendance ?? 0;
        int? attended=outcome==null ? null : outcome.State==FestivalState.Held
            ? (owner ? outcome.Hosts : outcome.Guests).Length : 0;
        return new(owner ? program.Cost : 0m,owner ? program.Festival?.Fee ?? 0m : 0m,
            plan?.Cost ?? 0m,plan?.Cancellation?.Refund ?? 0m,visiting,attended,outcome?.Record)
            {Entry=!owner ? 0m : program.Shield!=null ? InvitationShield.Cost :
                _world.Nations?.Opening==fixture ? NationsCup.Cost : 0m};
    }
}
