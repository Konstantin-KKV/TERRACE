using Terrace.Core;

namespace Terrace.Application;

/// <summary>Ordinary cash only. The caller supplies the same reconciled effects used by
/// the receipt. A release is an inflow, spending restricted money is not a cash expense.</summary>
public sealed record CashbookMonth(DateOnly Month, decimal Inflow, decimal Outflow, decimal MemberDues,
    decimal? Opening, decimal? Closing, IReadOnlyDictionary<string, decimal> Spending)
{
    public static IReadOnlyList<CashbookMonth> FromBook(IReadOnlyList<FinancialTransaction> newestFirst,
        Func<FinancialTransaction, decimal> cashEffect, IReadOnlyDictionary<Guid, decimal>? balanceAfter)
    {
        // Preserve the ledger's order even within a day. Never derive closing cash
        // from the subset of entries a player happens to be searching for.
        var months = new List<CashbookMonth>();
        for (int i = 0; i < newestFirst.Count;)
        {
            var first = newestFirst[i];
            var month = new DateOnly(first.Date.Year, first.Date.Month, 1);
            decimal? closing = balanceAfter != null && balanceAfter.TryGetValue(first.Id, out var end) ? end : null;
            decimal incoming = 0, outgoing = 0, dues = 0;
            var spent = new Dictionary<string, decimal>();
            while (i < newestFirst.Count && newestFirst[i].Date >= month)
            {
                var entry = newestFirst[i++];
                var amount = cashEffect(entry);
                if (amount < 0)
                {
                    outgoing -= amount;
                    spent[entry.Category] = spent.GetValueOrDefault(entry.Category) - amount;
                }
                else
                {
                    incoming += amount;
                    if (entry.Category == "Membership dues") dues += amount;
                }
            }
            months.Add(new(month, incoming, outgoing, dues, closing - incoming + outgoing, closing, spent));
        }
        return months;
    }
}

/// <summary>One accounting day in newest-first order. A zero net movement can still have receipts.</summary>
public sealed record CashbookDay(DateOnly Date, decimal Inflow, decimal Outflow, decimal? Opening,
    decimal? Closing, IReadOnlyList<FinancialTransaction> Entries)
{
    public decimal Net => Inflow - Outflow;

    public static IEnumerable<CashbookDay> FromBook(IEnumerable<FinancialTransaction> newestFirst,
        Func<FinancialTransaction, decimal> effect, IReadOnlyDictionary<Guid, decimal>? balanceAfter)
    {
        foreach (var day in newestFirst.GroupBy(t => t.Date).OrderBy(g => g.Key))
        {
            decimal incoming = 0, outgoing = 0;
            decimal? closing = null, running = null;
            var entries = new List<FinancialTransaction>();
            foreach (var entry in day)
            {
                var value = effect(entry);
                if (value == 0) continue;
                if (balanceAfter != null && balanceAfter.TryGetValue(entry.Id, out var end) &&
                    (entries.Count == 0 || running == end) && end >= 0 && end - value >= 0)
                {
                    if (entries.Count == 0) closing = end;
                    running = end - value;
                }
                else closing = running = null;
                if (value > 0) incoming += value;
                else outgoing -= value;
                entries.Add(entry);
            }
            if (entries.Count != 0)
                yield return new(day.Key, incoming, outgoing, running, closing, entries);
        }
    }
}
