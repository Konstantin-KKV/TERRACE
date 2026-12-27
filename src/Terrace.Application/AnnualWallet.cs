using Terrace.Core;

namespace Terrace.Application;

public sealed record AnnualWallet(decimal Opening,decimal Receipts,decimal Spent,decimal Closing,
    FinancialTransaction? LargestReceipt,FinancialTransaction? LargestExpense)
{
    public decimal Change => Receipts - Spent;
}

public sealed partial class SupporterYearbook
{
    private readonly Dictionary<int,AnnualWallet> _wallets = [];
    public AnnualWallet? Wallet(int year) => _wallets.GetValueOrDefault(year);

    private void IndexWallet()
    {
        decimal balance = 0;
        foreach (int year in Years.Reverse())
        {
            var t = _totals.GetValueOrDefault(year);
            var opening = balance + (t?.StartingCash ?? 0);
            balance += (t?.Income ?? 0) - (t?.Expenses ?? 0);
            _wallets.Add(year,new(opening,(t?.Income ?? 0) - (t?.StartingCash ?? 0),
                t?.Expenses ?? 0,balance,t?.Inflow,t?.Outflow));
        }
    }

    private static void WalletEntry(Totals t,FinancialTransaction bill)
    {
        if (bill.Category == "Personal: Starting savings" && bill.Amount > 0) t.StartingCash += bill.Amount;
        else if (bill.Amount > 0 && (t.Inflow == null || bill.Amount > t.Inflow.Amount)) t.Inflow = bill;
        else if (bill.Amount < 0 && (t.Outflow == null || bill.Amount < t.Outflow.Amount)) t.Outflow = bill;
    }
}
