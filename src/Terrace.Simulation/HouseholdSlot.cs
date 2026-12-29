using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>Last local slot before payroll. The bill is a forecast, never a new commitment.</summary>
public sealed record HouseholdSlot(DateOnly Last, DateOnly Due, decimal Saving, decimal ShortfallAfter, bool AvoidsCover);

public sealed partial class CampaignSimulator
{
    public HouseholdSlot? PreviewHouseholdSlot() =>
        PreviewHousehold() is { } bill ? HouseholdSlotFor(ActiveCareer(),bill) : null;

    private HouseholdSlot? HouseholdSlotFor(PersonalCareer career,HouseholdForecast bill)
    {
        if (bill.HouseworkDone) return null;
        bool cover=career.NeedsCover(bill.Due);
        // Keep ordinary paydays quiet. Only the Home aim opts into a
        // reminder for an avoidable monthly service when cash is sufficient.
        if (bill.Shortfall<=0 && (!cover || career.Aims?.LastOrDefault()?.Aim != CareerAim.Home)) return null;
        var today=_world.CurrentDate;
        for (int number=bill.Due.DayNumber-1;number>=today.DayNumber;number--)
        {
            var on=DateOnly.FromDayNumber(number);
            if (InTransit(career,on) || PersonalHoursBalance(on)<PersonalCareer.HouseworkHours) continue;
            if (on==today && PersonalActivityUnavailableReason(PersonalActionKind.Housework)!=null) continue;
            // Cooking supplies a meal and counts as help under both the
            // carer contract and the monthly rule. Reprice in-kind aid too.
            var saving=bill.Cost-PersonalCareer.HouseholdBill(true)-career.RentDelta(bill.Due);
            var gap=bill.Shortfall+bill.PantryEstimate-bill.Remaining-saving;
            decimal food=_world.Pantry?.InKind(_world,career,bill.Due,gap)??0m;
            return new(on,bill.Due,saving,Math.Max(0,gap-food),cover);
        }
        return null;
    }

    private DecisionEntry? HomeDecision(PersonalCareer career,DateOnly today,DateOnly end)
    {
        if (today.DayNumber>=DateOnly.MaxValue.DayNumber-7) return null;
        // A stop before Sunday requires a conflict later in the week.
        // Leave the common single-day query cheap for a quiet calendar.
        if (today==end && today.DayOfWeek!=DayOfWeek.Sunday)
        {
            var sunday=PersonalCareer.NextPayDay(today).AddDays(-1);
            if (!InTransit(career,sunday) && PersonalHoursBalance(sunday)>=PersonalCareer.HouseworkHours) return null;
        }
        if (PreviewHousehold() is not { } bill) return null;
        var window=HouseholdSlotFor(career,bill);
        if (window!=null)
            return new DecisionEntry(DecisionTopic.HomeBudget,DecisionPriority.Deadline,window.Last,bill.Due,Amount:bill.Shortfall)
                { Home=window };
        // Preserve the last cash warning even when time at home cannot
        // close the gap. It must not promise a second discount.
        return bill.Shortfall>0
            ? new(DecisionTopic.HomeBudget,DecisionPriority.Deadline,bill.Due.AddDays(-1),bill.Due,Amount:bill.Shortfall)
            : new(DecisionTopic.HomeBudget,DecisionPriority.Commitment,bill.Due,bill.Due,Amount:bill.Cost);
    }
}
