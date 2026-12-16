using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    // Use existing pilot memberships. No pre-written proposal, vote or payment.
    private static readonly OrganizationId StudyRailway = new(Guid.Parse("20000000-0000-0000-0000-000000000002"));

    private void PrepareStudyCouncil()
    {
        _world.SelectOrganization(StudyRailway);
        _simulator.BeginPersonalCareer(new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000004")));
        _careerDuty = CareerDutyKind.TableQuestion;
    }

    private bool StudyCashShown(OrganizationId group) =>
        _world.SelectedOrganizationId == group && _balanceLabel.IsVisibleInTree()
        && _balanceLabel.Text == Money(_world.Organizations[group].Cash);

    private void StudyCouncil(ref StudyCue cue)
    {
        if (_world.Career is not { } career) return;
        var group = _world.Organizations[StudyRailway];
        var motion = career.Duties?.FirstOrDefault(d => d.Group == group.Id && d.Kind == CareerDutyKind.TableQuestion);
        var question = motion == null ? null : _world.PolicyDisputes.FirstOrDefault(q =>
            q.OrganizationId == group.Id && q.Id.Value == motion.Subject && q.RaisedOn == motion.Day);
        var agenda = BiographyText("Open Group duties and choose Table a council question.",
            "Откройте «Поручения» и выберите «Внести вопрос в совет».");
        var personal = BiographyText("Switch to Personal career to speak for Elena.",
            "Перейдите в «Личную карьеру», чтобы действовать от имени Елены.");
        bool AtDuty(CareerDutyKind kind) => career.IsPersonalMode && _careerDuty == kind && StudyVisible("career-duty-kind");
        if (_studyStep == 0)
        {
            cue = new StudyCue(career.IsPersonalMode ? agenda : personal, question != null || AtDuty(CareerDutyKind.TableQuestion));
            return;
        }
        if (_studyStep == 1 || question == null)
        {
            cue = new StudyCue(!career.IsPersonalMode ? personal : !AtDuty(CareerDutyKind.TableQuestion) ? agenda :
                BiographyText("Table a motion. Try club funding for stand materials. It costs one hour.",
                    "Внесите вопрос, например об оплате материалов клубом. На это уйдёт час."), question != null);
            return;
        }

        var vote = career.Duties?.LastOrDefault(d => d.Group == group.Id && d.Subject == question.Id.Value
            && d.Kind == CareerDutyKind.CouncilBallot && d.Ballot != null);
        var ready = (vote?.Day ?? question.RaisedOn).AddDays(GovernancePolicy.ConsultationCooldownDays);
        if (_studyStep == 2)
        {
            cue = new StudyCue(BiographyText($"Allow a week for discussion. Advance to {MatchDate(ready)} with +7 days.",
                $"Дайте группе неделю на обсуждение. Нажмите «+7 дней» до {MatchDate(ready)}."),
                vote != null || _world.CurrentDate >= ready);
            return;
        }

        var ballot = vote?.Ballot;
        bool decided = ballot != null && question.SettledHistoryId is { } record && vote.Day == question.SettledOn
            && _world.History.Any(h => h.Id == record && h.RelatedEntityIds.Contains(question.Id.Value))
            && (question.Status == PolicyDisputeStatus.Lapsed && ballot.Decision == null
                || question.Status == PolicyDisputeStatus.Settled && ballot.Decision == question.SettledPosition
                    && group.Principles.Contains(ballot.Decision == PolicyPosition.For ? question.ForPrinciple : question.AgainstPrinciple));
        if (_studyStep == 3 || _studyStep == 4 || !decided)
        {
            string instruction;
            if (vote != null && _world.CurrentDate < ready)
                instruction = BiographyText($"{ballot.For} for, {ballot.Against} against. Need {ballot.Required}. Wait another week with +7 days.",
                    $"За {ballot.For}, против {ballot.Against}. Нужно {ballot.Required}. До нового тура нажмите «+7 дней».");
            else if (!career.IsPersonalMode) instruction = personal;
            else if (!AtDuty(CareerDutyKind.CouncilBallot))
                instruction = BiographyText("Open Group duties and choose Vote at the council.",
                    "Откройте «Поручения» и выберите «Голосовать на совете».");
            else if (_simulator.PersonalBallotBlock(group.Id) is { } block) instruction = DutyReason(block);
            else instruction = vote == null
                ? BiographyText("Cast Elena’s vote. Both seats must agree. A public statement leaves the vote open.",
                    "Проголосуйте от имени Елены. Нужны оба голоса. Одного выступления недостаточно.")
                : BiographyText("Vote again. You can change sides. Three inconclusive rounds leave the old rule in place.",
                    "Проголосуйте ещё раз. Можно изменить выбор. После трёх безрезультатных туров останется прежнее правило.");
            cue = new StudyCue(instruction, _studyStep == 3 ? vote != null : decided);
            return;
        }

        var signed = question.SettledHistoryId!.Value;
        var link = $"minutes-record-{signed.Value:N}";
        bool owner = !career.IsPersonalMode && _world.SelectedOrganizationId == group.Id;
        bool reading = owner && _archiveShownId == signed && StudyVisible("archive-selected-detail");
        var minutes = career.IsPersonalMode ? BiographyText("Switch to Organization mode to check the council’s record.",
                "Выберите «Режим группы», чтобы свериться с протоколом совета.")
            : !owner ? BiographyText("Select Railway Terrace Group.", "Выберите Railway Terrace Group.")
            : BiographyText("Open Council → Minutes. Compare the count and the final ruling.",
                "Откройте «Совет» → «Протоколы». Сверьте голоса и итоговое решение.");
        if (_studyStep == 5)
            cue = new StudyCue(minutes, owner && StudyVisible(link));
        else if (_studyStep == 6)
            cue = new StudyCue(!owner || !StudyVisible(link) ? minutes : Ui("assembly-open-minutes"),
                reading && (StudyTapped(link) || StudyTapped("council-signed-record")));
        else
        {
            var review = question.Status == PolicyDisputeStatus.Lapsed
                ? BiographyText("The old rule stands. Check Ledger & archive → Receipts. The ballot made no payment.",
                    "Правило осталось прежним. Проверьте «Касса и архив» → «Проводки». Голосование прошло без оплаты.")
                : BiographyText("Check Ledger & archive → Receipts. Adopting a rule does not transfer money.",
                    "Сверьте «Касса и архив» → «Проводки». Решение совета само по себе денег не переводит.");
            cue = new StudyCue(owner ? review : minutes,
                owner && _reading == _accounts && _readingKey == "receipts" && StudyCashShown(group.Id), true);
        }
    }

    private void StudyFinance(ref StudyCue cue)
    {
        var group = _world.Organizations[StudyNorth];
        if (_world.Career?.IsPersonalMode == true || _world.SelectedOrganizationId != group.Id)
        {
            cue = new StudyCue(BiographyText("Return to Organization mode and choose North Stand Collective.",
                "Вернитесь в «Режим группы» и выберите North Stand Collective."), false);
            return;
        }
        bool inBooks = StudyCashShown(group.Id);
        var open = BiographyText("Open Ledger & archive. Compare spendable cash with the match estimate.",
            "Откройте «Касса и архив». Сравните свободные деньги с остатком по смете.");
        if (_studyStep == 0)
        {
            cue = new StudyCue(open, inBooks);
            return;
        }
        if (_studyStep == 1)
        {
            var picker = _cashbookPlan.FindChild("cashbook-quote-trip", true, false) as OptionButton;
            cue = new StudyCue(!inBooks ? open : picker == null ?
                BiographyText("Try an upcoming unbooked away match. Start over for the opening estimate.",
                    "Нужен выезд без брони. Начните заново, чтобы вернуться к первой смете.") :
                BiographyText("In the away estimate choose Leave out of estimate. Your cash stays unchanged.",
                    "В смете у выезда выберите «Не учитывать в смете». Деньги останутся в кассе."),
                inBooks && picker is { Selected: 0 } && picker.IsVisibleInTree());
            return;
        }

        var deposit = _world.HeadquartersCharges.LastOrDefault(c =>
            c.OrganizationId == group.Id && c.Kind == HeadquartersChargeKind.Deposit);
        var rent = deposit == null ? null : _world.HeadquartersCharges.FirstOrDefault(c =>
            c.TenancyId == deposit.TenancyId && c.Kind == HeadquartersChargeKind.WeeklyRent && c.HistoryId == deposit.HistoryId);
        bool Posted(HeadquartersCharge payment) => payment != null && _world.Transactions.Any(t => t.Id == payment.TransactionId
            && t.Source == group.Id.Value.ToString() && t.Date == payment.PaidOn && t.Amount == -payment.Amount);
        if (_studyStep == 2 || !Posted(deposit) || !Posted(rent))
        {
            var offer = _simulator.PreviewHeadquarters(group.Id);
            cue = new StudyCue(BiographyText($"Open HQ and rent a room. Deposit {Money(offer.Deposit)} plus {Money(offer.WeeklyRent)} for the first week.",
                $"Откройте «Штаб» и снимите комнату. Залог {Money(offer.Deposit)} и первая неделя {Money(offer.WeeklyRent)}."),
                Posted(deposit) && Posted(rent) && deposit.TransactionId != rent.TransactionId);
            return;
        }

        var search = BiographyText($"Ledger & archive → Receipts. Search for {Money(deposit.Amount)} and select the deposit.",
            $"«Касса и архив» → «Проводки». Введите в поиске {Money(deposit.Amount)} и выберите залог.");
        bool showing(HeadquartersCharge charge) => inBooks && _selectedReceiptTransaction == charge.TransactionId
            && _ledgerRecordId == charge.HistoryId && StudyVisible("cashbook-receipt");
        var second = $"archive-payment-{rent.TransactionId:N}";
        bool lease = _archiveShownId == deposit.HistoryId && StudyVisible(second);
        var source = showing(deposit) ? BiographyText("Open the filed record. The two charges belong to one lease.",
            "Нажмите «Открыть запись в архиве». Обе проводки относятся к одной аренде.") : search;
        if (_studyStep == 3)
            cue = new StudyCue(search, showing(deposit) && _postingQuery.Text.Trim().Length > 0);
        else if (_studyStep == 4)
            cue = new StudyCue(source, lease && StudyTapped("ledger-open-record"));
        else
            cue = new StudyCue(!lease ? source : BiographyText($"Open the weekly rent receipt for {Money(rent.Amount)}. This charge recurs every week.",
                $"Откройте квитанцию за неделю на {Money(rent.Amount)}. Эту сумму нужно платить каждую неделю."),
                StudyTapped(second) && showing(rent), true);
    }
}
