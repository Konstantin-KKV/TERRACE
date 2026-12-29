using Godot;
using System;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private string MotionTerms(string policy) => policy switch
    {
        TerraceMandate.Id => MandateTerms(),
        ClubMaterials.Policy => BiographyText(
            $"Pay up front. The club can repay one complete solo display at home within {ClubMaterials.Days} days. Flags {Money(ClubMaterials.FlagsCost)} or cards {Money(ClubMaterials.CardsCost)}. Vote against to stay independent.",
            $"Сначала платим сами. За один полный домашний показ своей группы клуб вернёт деньги в течение {ClubMaterials.Days} дней. Флаги {Money(ClubMaterials.FlagsCost)} или карточки {Money(ClubMaterials.CardsCost)}. Против — всё за свой счёт."),
        AdmissionArticle.Policy => BiographyText(
            "For gives one trial place per paid home match after nomination. Against keeps the recommendation requirement. The leader can still grant a waiver.",
            "За — одно испытательное место на оплаченном домашнем матче после подачи заявки. Против — нужна рекомендация. Руководитель вправе сделать исключение."),
        _ => PolicyTitle(policy,policy)
    };

    private void PreviewMotion(Button choice, string policy, Organization group, GovernanceView view)
    {
        var terms = MotionTerms(policy);
        choice.TooltipText = choice.AccessibilityDescription = terms;
        void Preview()
        {
            _councilMarginTitle.Text = BiographyText("IF ADOPTED", "ЕСЛИ ПРИМЕМ");
            _councilMargin.Text = terms;
        }
        void Restore()
        {
            if (choice.IsInsideTree() && !choice.IsQueuedForDeletion() && !choice.HasFocus() && !choice.IsHovered())
                ShowCouncilMargin(group,view,null);
        }
        choice.MouseEntered += Preview;
        choice.FocusEntered += Preview;
        choice.MouseExited += Restore;
        choice.FocusExited += Restore;
    }

    private string MaterialsProof(Choreography order)
    {
        var game = _world.Fixtures.First(f => f.Id == order.FixtureId);
        return $"{FixtureLabel(game)}   /   {MatchDate(game.Date)}\n{PaidPrintSubject(order)}   ·   +{Money(order.Cost)}\n" +
            BiographyText("Paid by ", "Возместил клуб ") + _world.Clubs[game.HomeClubId].Name +
            "   /   " + MatchDate(order.ClubPayment!.PaidOn);
    }

    private void ShowMaterialsOffer(Organization owner)
    {
        if (!_simulator.IsPlayerControlled(owner.Id) ||
            _world.PolicyDisputes.FindLast(q => q.OrganizationId == owner.Id && q.PolicyId == ClubMaterials.Policy &&
                q.Status == PolicyDisputeStatus.Settled) is not { SettledPosition: PolicyPosition.For, SettledHistoryId: {} minutes } adopted ||
            _simulator.HistoryTextFor(minutes,owner.Id) == null) return;
        var paid = _world.Choreographies.Find(c => c.OrganizationId == owner.Id && c.ClubPayment?.Agreement == adopted.Id);
        var invoices = _simulator.EligibleMaterials(owner.Id,adopted.Id);
        if (paid == null && invoices.Count == 0) return;
        _receiptPaper.Visible = true;
        Rule(_decisionReceipt,Burgundy,2);
        var header = BiographyText("CLUB OFFER", "ПОМОЩЬ КЛУБА");
        BoldLabel(_decisionReceipt,header+"   /   "+OverviewDate(adopted.SettledOn!.Value),17,Burgundy);
        if (paid?.ClubPayment is {} settlement)
        {
            OverviewLabel(_decisionReceipt,MaterialsProof(paid),18,Ink).Name="materials-settled";
            var row = new HFlowContainer();
            _decisionReceipt.AddChild(row);
            RoomLink(row,BiographyText("Credit","Поступление"),() => { OpenAccounts("receipts"); FocusPayment(settlement.Transfer); })
                .Name="materials-credit";
            RoomLink(row,BiographyText("Original expense","Оплата показа"),() => { OpenAccounts("receipts"); FocusPayment(paid.TransactionId); })
                .Name="materials-debit";
            RoomLink(row,BiographyText("Settlement record","Запись о возмещении"),() => OpenArchiveRecord(settlement.Receipt))
                .Name="materials-history";
            return;
        }
        OverviewLabel(_decisionReceipt,BiographyText(
            "Choose one paid display or keep it self-funded. Taking the credit uses the offer. Extras stay at our expense.",
            "Можно выбрать один показ или оставить расходы за группой. После возмещения предложение исчерпано. Доплаты остаются за нами."),18,Ink);
        foreach (var order in invoices)
        {
            var game = _world.Fixtures.First(f => f.Id == order.FixtureId);
            var until = OverviewDate(game.Date.AddDays(ClubMaterials.Days-1));
            OverviewLabel(_decisionReceipt,FixtureLabel(game)+"   /   "+OverviewDate(game.Date)+"   ·   "+PaidPrintSubject(order),18,Ink);
            var terms = BiographyText($"Cash {Money(owner.Cash)} → {Money(owner.Cash + order.Cost)}   ·   File by {until}",
                $"Касса {Money(owner.Cash)} → {Money(owner.Cash + order.Cost)}   ·   До {until} включительно");
            var label = OverviewLabel(_decisionReceipt,terms,18,Ink);
            var cmd = new FileMaterialsCommand(owner.Id,adopted.Id,order.Id);
            var actions = new HFlowContainer();
            _decisionReceipt.AddChild(actions);
            var submit = AddButton(actions, BiographyText("Claim from the club","Получить от клуба")+"   +"+Money(order.Cost),
                () => RunGovernance(() =>
                {
                    _simulator.Execute(cmd);
                    return BiographyText("Club reimbursement received","Клуб возместил затраты")+"   +"+Money(order.Cost);
                }));
            StylePrimaryAdvance(submit);
            submit.Name = $"materials-claim-{order.Id.Value:N}";
            label.Name = $"materials-terms-{order.Id.Value:N}";
            submit.SetMeta("debit",order.TransactionId.ToString("N"));
            submit.AccessibilityDescription = terms;
            submit.FocusEntered += () => _campaignScroll.EnsureControlVisible(submit);
            RoomLink(actions,BiographyText("Check the invoice","Проверить расход"),
                () => { OpenAccounts("receipts"); FocusPayment(order.TransactionId); }).Name=$"materials-check-{order.Id.Value:N}";
        }
    }
}
