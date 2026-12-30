using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private Button _budgetReviewFile;
    private EventId? _lastBudgetReview;

    private string BudgetFundLabel(FundView fund)
    {
        if (!_russian) return fund.Label;
        var held = _world.RestrictedFunds.FirstOrDefault(entry => entry.Id == fund.Id && entry.HolderId == GetSelectedOrganization().Id);
        return held is null ? fund.Label : held.GrantorId is { } grantor
            ? $"Средства от {OrganizationName(grantor)} · {LedgerPurpose(held.PurposeId)}"
            : $"Взносы участников · {LedgerPurpose(held.PurposeId)}";
    }

    private IEnumerable<string> BudgetFundMovements(FundView fund)
    {
        if (!_russian) return fund.Movements;
        var held = _world.RestrictedFunds.FirstOrDefault(entry => entry.Id == fund.Id && entry.HolderId == GetSelectedOrganization().Id);
        if (held is null) return fund.Movements;
        return held.Movements.Select(move =>
        {
            var action = move.Kind switch
            {
                FundMovementKind.Credit => "Поступление",
                FundMovementKind.PurposeSpend => "Целевой расход",
                FundMovementKind.OffPurposeSpend => "Нецелевой расход",
                FundMovementKind.Returned => "Возврат",
                FundMovementKind.Released when move.ExpenseId?.StartsWith(MatchGrant.Prefix,StringComparison.Ordinal)==true => "Возмещение",
                _ => "Ограничение снято"
            };
            var note = move.Kind == FundMovementKind.Credit
                ? held.GrantorId is { } grantor ? $"выделила группа {OrganizationName(grantor)}" : "взносы участников"
                : move.Description == "Settled at the split" ? "расчёт при отделении"
                : _world.Transactions.FirstOrDefault(item => item.Id == move.TransactionId) is { } tx ? LedgerCounterparty(tx, held.HolderId) : move.Description;
            return $"{FormatDate(move.On)} · {action} {Money(move.Amount)} · {note}";
        }).Concat(held.Redesignations.Select(change => $"{FormatDate(change.On)} · Назначение изменено: {LedgerPurpose(change.FromPurposeId)} → {LedgerPurpose(change.ToPurposeId)}"));
    }

    private IEnumerable<string> BudgetCommitments(FinanceView view, OrganizationId owner)
    {
        if (!_russian) return view.Commitments;
        return _world.RelationshipFacts.Where(fact => fact.Kind == RelationshipFactKind.Obligation && fact.IsOpen
                && fact.IsKnownTo(owner) && (fact.From == owner || fact.To == owner))
            .OrderBy(fact => fact.RecordedOn).ThenBy(fact => fact.Id.Value).Select(fact =>
                (fact.From == owner ? "Наш долг" : $"Долг группы {OrganizationName(fact.From)} перед нами")
                + $" — {Money(fact.Amount)}" + (fact.DueOn is { } due ? $", срок {MatchDate(due)}" : string.Empty)
                + (fact.DefaultedOn is { } missed ? $", просрочено {MatchDate(missed)}" : string.Empty) + $". {fact.Description}");
    }

    private string BudgetPaymentLabel(OrganizationId owner, ExpenseOptionView expense, PaymentOptionView option)
    {
        if (!_russian) return option.Label;
        if (option.FundId is null) return "из кассы";
        var fund = _world.RestrictedFunds.FirstOrDefault(item => item.Id == option.FundId && item.HolderId == owner);
        if (fund is null) return option.Label;
        return $"из фонда «{LedgerPurpose(fund.PurposeId)}»"
            + (BranchPolicy.FindExpense(expense.ExpenseId)?.PurposeId == fund.PurposeId ? string.Empty : " (не по назначению)");
    }

    private string BudgetExpenseLabel(ExpenseOptionView expense) => !_russian ? expense.Label : expense.ExpenseId switch
    {
        BranchPolicy.KalinovkaAwayCoach => "Автобус из Калиновки на выезд",
        BranchPolicy.KalinovkaBanner => "Баннер Калиновки",
        _ => expense.Label
    };

    private static string BudgetExpenseSummary(ExpenseOptionView expense) => expense.ExpenseId switch
    {
        BranchPolicy.KalinovkaAwayCoach => "Места для местной группы на один выезд.",
        BranchPolicy.KalinovkaBanner => "Ткань, краска и древки для баннера с названием города.",
        _ => expense.Summary
    };

    private string BudgetPaidLine(string line) => !_russian ? line : line.Replace("Paid ", "Оплачено ")
        .Replace(" from ordinary cash.", " из кассы.").Replace(" from a restricted fund, off purpose.", " из целевого фонда не по назначению.")
        .Replace(" from a restricted fund.", " из целевого фонда.");

    private string LocalBudgetReportLine(string line)
    {
        if (!_russian) return line.StartsWith(StandEdition.Category + ": ", StringComparison.Ordinal)
            ? LedgerCategoryText(StandEdition.Category) + line[StandEdition.Category.Length..] : line;
        var split = line.LastIndexOf(": ", StringComparison.Ordinal);
        var count = line.LastIndexOf(" (", StringComparison.Ordinal);
        if (split < 0 || count <= split) return line;
        var label = LedgerCategoryText(line[..split]);
        var amount = line[(split + 2)..count].Replace('.',',');
        var entries = line[(count + 2)..].Split(' ')[0];
        return $"{label} · {amount} · проводок: {entries}";
    }

    private string LocalBudgetReviewScope(string original, Terrace.Core.CharacterId? treasurer)
    {
        const string keeper = " keeps the accounts, so findings can be established.";
        var at = original.IndexOf(keeper, StringComparison.Ordinal);
        if (at < 0 && !original.StartsWith("No member keeps accounts (finance skill)", StringComparison.Ordinal)) return original;
        var scope = at >= 0 ? $"Кассу ведёт {(treasurer is { } id ? CharacterName(id) : original[..at])}. Нарушения можно подтвердить по отчётности."
            : "В группе нет участника с навыком ведения кассы. Ревизия может выявить признаки нарушений, но для подтверждения не хватает отчётности.";
        return scope + " Проверка охватывает наши целевые средства и деньги, выделенные нашим отделениям.";
    }
}
