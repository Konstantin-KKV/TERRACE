using Terrace.Core;

namespace Terrace.Simulation;

public sealed record RestOffer(CharacterId Person,PlannedRest Plan,int HoursAvailable,int Condition);

public sealed partial class CampaignSimulator
{
    public RestOffer? PreviewRest(DateOnly day)
    {
        var career=ActiveCareer();
        var today=_world.CurrentDate;
        if (day.DayNumber-today.DayNumber is <1 or >6 || career.PendingRest()!=null) return null;
        var free=PersonalHoursBalance(day);
        return free<PlannedRest.Hours ? null :
            new(career.CharacterId,new((career.RestPlans?.Count??0)+1,today,day),free,career.Health);
    }

    public void ReserveRest(RestOffer offer)
    {
        if (offer==null || PreviewRest(offer.Plan.On)!=offer)
            throw new InvalidOperationException("Review this week's available hours again.");
        var career=ActiveCareer();
        (career.RestPlans??=[]).Add(offer.Plan);
        _world.History.Add(offer.Plan.Reservation(career));
    }

    public void ReleaseRest(PlannedRest plan)
    {
        var career=ActiveCareer();
        if (plan==null || career.PendingRest()!=plan || plan.On<=_world.CurrentDate)
            throw new InvalidOperationException("Review this week's rest date again.");
        var released=plan with {Closed=_world.CurrentDate,Result=RestOutcome.Released};
        career.RestPlans![^1]=released;
        _world.History.Add(released.Receipt(career)!);
    }

    private void TakePlannedRest(DateOnly day)
    {
        if (_world.Career is not { } career || career.PendingRest() is not { } plan || plan.On!=day) return;
        // The reservation is already included in the balance. Payroll and
        // earlier commitments settle first. Never spend the same hours twice.
        bool fits=PersonalHoursBalance(day)>=0 && !career.Activities.Any(a=>a.On==day && a.Kind==PersonalActionKind.Rest);
        var closed=plan with { Closed=day,Result=fits ? RestOutcome.Taken : RestOutcome.Displaced,
            Before=fits ? career.Health : null,After=fits ? PlannedRest.Recover(career.Health) : null };
        career.RestPlans![^1]=closed;
        var receipt=closed.Receipt(career)!;
        _world.History.Add(receipt);
        if (!fits) return;
        career.Health=closed.After!.Value;
        career.Activities.Add(new(PersonalActionKind.Rest,day,PlannedRest.Hours,receipt.Id,null));
    }
}
