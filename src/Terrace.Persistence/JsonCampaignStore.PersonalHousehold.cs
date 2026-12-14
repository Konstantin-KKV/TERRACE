using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidatePersonalHousehold(CampaignSnapshot snapshot, WorldState world)
    {
        const string bill = "Personal: " + PersonalCareer.HouseholdCategory;
        var charges = world.Transactions.Where(item => item.Category == bill).ToArray();
        if (world.Career is not { FirstHouseholdBill: { } first } career)
        {
            if (charges.Length > 0 || snapshot.FormatVersion == HouseholdBudgetFormatVersion
                || world.Career?.Activities.Any(a => a.Kind == PersonalActionKind.Housework) == true)
                throw new InvalidDataException("A personal household has no starting date.");
            return;
        }
        if (snapshot.FormatVersion < HouseholdBudgetFormatVersion || first.DayOfWeek != DayOfWeek.Monday
            || first < career.EarliestHouseholdBill() || first > PersonalCareer.NextPayDay(world.CurrentDate))
            throw new InvalidDataException("Invalid household budget version or opening date.");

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
            var due = PersonalCareer.HouseholdBill(workWeeks.Contains(date));
            if (paid.GetValueOrDefault(date) != Math.Min(available, due))
                throw new InvalidDataException("Personal household spending disagrees with the weekly budget.");
        }
    }
}
