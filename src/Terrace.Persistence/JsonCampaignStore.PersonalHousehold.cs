using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidatePersonalHousehold(CampaignSnapshot snapshot, WorldState world)
    {
        ValidateCareerStanding(world);
        const string bill = "Personal: " + PersonalCareer.HouseholdCategory;
        var markers = world.History.Where(h => h.Type == PersonalCareer.CoverStarted).ToArray();
        var services = world.Transactions.Where(t => t.Category == "Personal: " + PersonalCareer.CoverCategory).ToArray();
        var charges = world.Transactions.Where(item => item.Category == bill).ToArray();
        if (world.Career is not { FirstHouseholdBill: { } first } career)
        {
            if (charges.Length + markers.Length + services.Length > 0 || snapshot.FormatVersion == HouseholdBudgetFormatVersion
                || world.Career?.ShiftWeeksFrom != null || world.Career?.Activities.Any(a => a.Kind == PersonalActionKind.Housework) == true)
                throw new InvalidDataException("A personal household has no starting date.");
            return;
        }
        if (snapshot.FormatVersion < HouseholdBudgetFormatVersion || first.DayOfWeek != DayOfWeek.Monday
            || first < career.EarliestHouseholdBill() || first > PersonalCareer.NextPayDay(world.CurrentDate))
            throw new InvalidDataException("Invalid household budget version or opening date.");

        if (career.ShiftWeeksFrom is { } startWeek && (startWeek.DayOfWeek != DayOfWeek.Monday
            || startWeek < first || startWeek > world.CurrentDate || !career.ShiftWeekEligible(startWeek)))
            throw new InvalidDataException("Invalid working household start date.");

        var workWeeks = new HashSet<DateOnly>();
        foreach (var task in career.Activities.Where(a => a.Kind == PersonalActionKind.Housework))
        {
            var payday = PersonalCareer.NextPayDay(task.On);
            if (payday < first || !workWeeks.Add(payday) || task.Hours != PersonalCareer.HouseworkHours)
                throw new InvalidDataException("Duplicate or invalid household hours.");
        }
        if (first > world.CurrentDate && !workWeeks.Contains(first))
            throw new InvalidDataException("A future budget must correspond to this week's housework.");

        var account = career.CharacterId.Value.ToString();
        var cover = new Dictionary<DateOnly, decimal>();
        DateOnly? activation = null;
        if (markers.Length > 0)
        {
            if (markers is not [var start] || start.Date < first || start.Date > world.CurrentDate
                || start.RestrictedTo is not { Count: 0 } || !start.RelatedEntityIds.SequenceEqual([career.CharacterId.Value])
                || start.Id.Value != career.HomeHelpId(start.Date, true) || !career.NeedsCover(start.Date))
                throw new InvalidDataException("Invalid home help activation.");
            activation = start.Date;
        }
        foreach (var t in services)
            if (activation == null || t.Date < activation || t.Date > world.CurrentDate || !career.NeedsCover(t.Date)
                || t.Source != account || t.Destination != PersonalCareer.CoverCategory || t.Amount >= 0
                || t.Id != career.HomeHelpId(t.Date) || !cover.TryAdd(t.Date, -t.Amount))
                throw new InvalidDataException("Invalid or repeated home help charge.");
        var paid = new Dictionary<DateOnly, decimal>();
        foreach (var charge in charges)
        {
            if (charge.Source != account || charge.Destination != PersonalCareer.HouseholdCategory
                || charge.Date < first || charge.Date > world.CurrentDate || charge.Date.DayOfWeek != DayOfWeek.Monday
                || charge.Amount >= 0 || !paid.TryAdd(charge.Date, -charge.Amount))
                throw new InvalidDataException("Invalid personal household charge.");
        }

        // The bill follows Monday's wages and precedes any discretionary spending.
        // Replay only this holder's account from the first live settlement. Earlier
        // receipts provide its opening balance, never a retrospective bill.
        var personal = world.Transactions.Where(item => item.Source == account || item.Destination == account)
            .OrderBy(item => item.Date).ToArray();
        decimal balance = 0;
        int next = 0;
        for (int day = first.DayNumber; day <= world.CurrentDate.DayNumber; day += 7)
        {
            var date = DateOnly.FromDayNumber(day);
            while (next < personal.Length && personal[next].Date < date) balance += personal[next++].Amount;
            decimal available = balance;
            for (int i = next; i < personal.Length && personal[i].Date == date; i++)
                if (personal[i].Category == "Personal: Weekly pay") available += personal[i].Amount;
            var due = career.WeeklyCost(date, workWeeks.Contains(date));
            if (activation <= date && career.NeedsCover(date)
                && cover.GetValueOrDefault(date) != Math.Clamp(available - due, 0m, PersonalCareer.CoverCost))
                throw new InvalidDataException("Home help disagrees with remaining private funds.");
            if (paid.GetValueOrDefault(date) != Math.Min(available, due))
                throw new InvalidDataException("Personal household spending disagrees with the weekly budget.");
        }
    }
}
