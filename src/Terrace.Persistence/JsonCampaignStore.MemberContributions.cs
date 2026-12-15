using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateMemberContributions(WorldState world)
    {
        var debits = world.Transactions.Where(t => t.Category == MemberContribution.Ledger).ToList();
        if (world.Career is not { Opening: not null, Contributions: { Count: > 0 } entries } career)
        {
            if (debits.Count > 0 || world.Career?.Contributions != null)
                throw new InvalidDataException("A contribution has no eligible career.");
            return;
        }

        // Reconstruct funds at collection. Later spending on the same day must
        // never turn a valid payment into a waiver, or the reverse.
        var id = career.CharacterId.Value.ToString();
        var account = world.Transactions.Where(t => t.Source == id || t.Destination == id).OrderBy(t => t.Date).ToArray();
        var income = world.Transactions.Where(t => t.Category == "Membership dues").ToLookup(t => (t.Date,t.Destination));
        int next = 0, index = 0;
        decimal balance = 0, available = 0;
        DateOnly day = career.StartedOn;
        Guid previous = Guid.Empty;
        foreach (var item in entries)
        {
            if (item == null || item.Payers <= 0 || item.Payers > world.Characters.Count || item.Day.Day != 1
                || item.Day <= career.StartedOn || item.Day > world.CurrentDate || item.Day < day
                || day == item.Day && previous.CompareTo(item.Group.Value) >= 0
                || !world.Organizations.TryGetValue(item.Group, out var group))
                throw new InvalidDataException("Invalid member statement.");
            if (day != item.Day)
            {
                day = item.Day;
                while (next < account.Length && account[next].Date < day) balance += account[next++].Amount;
                available = balance;
                for (int i = next; i < account.Length && account[i].Date == day; ++i)
                    if (account[i].Category is "Personal: Weekly pay" or "Personal: " + PersonalCareer.HouseholdCategory
                        or "Personal: " + PersonalCareer.CoverCategory or "Personal: " + PersonalAwayDay.WageCategory)
                        available += account[i].Amount;
            }
            previous = item.Group.Value;
            var other = world.DuesForHeadcount(group, day, item.Payers - 1);
            var share = world.DuesForHeadcount(group, day, item.Payers) - other;
            var expected = available >= career.ProtectedSavings(day) + share ? share : 0m;
            var collected = income[(day, previous.ToString())].ToArray();
            if (item.Paid != expected || (other + expected == 0 ? collected.Length != 0 :
                collected is not [{ Source: "Members" } receipt] || receipt.Amount != other + expected))
                throw new InvalidDataException("Dues disagree with the household reserve or combined receipt.");
            if (expected == 0) continue;
            if (index >= debits.Count || debits[index++] != new FinancialTransaction(item.DebitId(career), day,
                    -expected, id, "Members", MemberContribution.Ledger))
                throw new InvalidDataException("Invalid personal contribution.");
            available -= expected;
        }
        if (index != debits.Count) throw new InvalidDataException("Orphan personal contribution.");
    }
}
