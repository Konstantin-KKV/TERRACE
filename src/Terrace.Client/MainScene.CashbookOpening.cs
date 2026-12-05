using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private HBoxContainer _cashbookOpening = null!;
    private VBoxContainer _cashbookDue = null!;
    private Label _cashbookDate = null!;

    private void BuildCashbookOpening(VBoxContainer records)
    {
        var opening = _cashbookOpening = new HBoxContainer { Name = "cashbook-opening", FocusMode = FocusModeEnum.All };
        opening.AddThemeConstantOverride("separation", 0);
        records.AddChild(opening);

        var cover = Panel(opening, PaperStyle(new Color("2c403b"), Ink, 19, 13), 1f);
        OverviewLabel(cover, _russian ? "Свободные деньги" : "Spendable cash", 21, Sheet);
        _balanceLabel = EditorialLabel(cover, string.Empty, 45, Sheet);
        _balanceLabel.Name = "cashbook-spendable";
        Rule(cover, new Color("99a297"), 1);
        _cashbookDate = OverviewLabel(cover, string.Empty, 17, Sheet);
        _ledgerFunds = OverviewLabel(cover, string.Empty, 17, Sheet);
        _ledgerFunds.Name = "ledger-restricted-funds";
        _ledgerFunds.Hide();

        var docket = Panel(opening, PaperStyle(new Color("eee9d9"), RuleInk, 20, 12), 1.65f);
        BoldLabel(docket, _russian ? "КАЛЕНДАРЬ ПЛАТЕЖЕЙ" : "PAYMENT CALENDAR", 16, Burgundy);
        Rule(docket, Ink, 2);
        _cashbookDue = new VBoxContainer { Name = "cashbook-due" };
        docket.AddChild(_cashbookDue);
    }

    private void RefreshCashbookOpening(Organization organization)
    {
        _cashbookDate.Text = MatchDate(_world.CurrentDate);
        ClearChildren(_cashbookDue);
        var due = _simulator.CashbookPaymentsOf(organization.Id);
        if (due.Count == 0)
        {
            EditorialLabel(_cashbookDue, _russian ? "Назначенных платежей нет" : "No payments due", 25, Ink)
                .Name = "cashbook-no-payment";
            return;
        }
        var dates = due.GroupBy(payment => payment.Due).ToList();
        DrawDueDate(_cashbookDue, dates[0], organization.Cash);
        if (dates.Count == 1) return;
        var later = new FoldableContainer { Folded = true, Title = _russian ? "Другие сроки" : "Other payment dates" };
        _cashbookDue.AddChild(later);
        var pages = new VBoxContainer();
        later.AddChild(pages);
        foreach (var date in dates.Skip(1)) DrawDueDate(pages, date, null);
    }

    private void DrawDueDate(VBoxContainer page, IGrouping<DateOnly, CashbookPayment> payments, decimal? cash)
    {
        var date = MatchDate(payments.Key);
        var heading = payments.Key < _world.CurrentDate ? (_russian ? $"Просрочено · {date}" : $"Overdue · {date}")
            : payments.Key == _world.CurrentDate ? (_russian ? $"Сегодня · {date}" : $"Due today · {date}") : date;
        EditorialLabel(page, heading, 25, Ink);
        foreach (var entry in payments)
        {
            var purpose = entry.Kind == CashbookPaymentKind.DebtRepayment && entry.Creditor is { } creditor
                ? (_russian ? $"Возврат долга · {OrganizationName(creditor)}" : $"Repayment · {OrganizationName(creditor)}")
                : (_russian ? "Аренда штаба" : "Headquarters rent");
            var text = $"{Money(entry.Amount)}   {purpose}";
            if (entry.Agreement is { } agreement)
            {
                var link = RoomLink(page, text, () => OpenArchiveRecord(agreement));
                link.Name = $"cashbook-agreement-{agreement.Value:N}";
                link.TooltipText = _russian ? "Открыть запись о соглашении" : "Open the agreement on file";
            }
            else OverviewLabel(page, text, 20, Ink);
        }
        if (cash is { } available && payments.Sum(payment => payment.Amount) > available)
        {
            var missing = Money(payments.Sum(payment => payment.Amount) - available);
            BoldLabel(page, _russian ? $"В кассе не хватает {missing}" : $"Cash short by {missing}", 18, Burgundy)
                .Name = "cashbook-shortfall";
        }
    }
}
