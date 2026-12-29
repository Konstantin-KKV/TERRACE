using System;
using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private EventId? _journalDutySelection;

    // The person can keep a dated note while access to a former group's internal receipts ends with membership.
    private void BuildCareerReceipt(Container head, PersonalCareer career)
    {
        var paper = DocumentSurface(head, "document", Sheet, 1.15f, 19, 13);
        paper.Name = "career-action-file";
        var duties = (career.Duties ?? []).AsEnumerable().Reverse().Where(d =>
            _world.Organizations.TryGetValue(d.Group, out var group) &&
            group.Members.TryGetValue(career.CharacterId, out var status) && WorldState.IsCurrentMember(status)).ToList();
        if (duties.Count == 0)
        {
            // The cover tells the player what the day permits. The complete dated
            // opening entry and transactions are already in the diary and personal book.
            int available = _simulator.PersonalFreeHours(_world.CurrentDate);
            var practice = _simulator.CareerPractice();
            BoldLabel(paper, CareerUi($"job-{career.Employment}").ToUpper(UiCulture), 18, Burgundy);
            EditorialLabel(paper, BiographyText($"{available} h free today", $"Свободно сегодня · {available} ч"), 29, Ink)
                .Name = "career-day-balance";
            Rule(paper, Burgundy, 2);
            PrintLine(paper, BiographyText("Recognition", "Известность"), career.Reputation.ToString(UiCulture));
            PrintLine(paper, BiographyText("Away trips", "Посещено выездов"), practice.CompletedAwayTrips.ToString(UiCulture));
            PrintLine(paper, BiographyText("Workshop weeks", "Недель практики"), practice.WorkshopWeeks.ToString(UiCulture));
            // The diary retains dated decisions. A months-old household rule is
            // not a current demand. Use the same estimate as this week's planner.
            if (_simulator.PreviewHousehold() is { } bill)
            {
                var day = OverviewDate(bill.Due);
                var estimate = bill.Shortfall > 0
                    ? BiographyText($"{day} · short by {Money(bill.Shortfall)}", $"{day} · не хватит {Money(bill.Shortfall)}")
                    : BiographyText($"{day} · after bills {Money(bill.Remaining)}", $"{day} · после счетов {Money(bill.Remaining)}");
                var amount = OverviewLabel(paper, estimate, 18, bill.Shortfall > 0 ? Burgundy : Ink);
                amount.Name = "career-next-payday";
                amount.SetMeta("due", bill.Due.ToString("yyyy-MM-dd"));
                amount.SetMeta("margin", (double)(bill.Remaining - bill.Shortfall));
            }
            else if (_simulator.UpcomingPersonalFixtures().FirstOrDefault() is { } match)
                OverviewLabel(paper, OverviewDate(match.Date) + "   /   " + FixtureLabel(match), 18, Ink);
            var aim = career.Aims?.LastOrDefault()?.Aim ?? CareerAim.None;
            var direction = RoomLink(paper, aim == CareerAim.None ? BiographyText("Choose a goal", "Выбрать цель") : AimTitle(aim),
                () =>
                {
                    ReadPaper(_journalDesk, "career-path");
                    FocusCareer("career-direction-picker");
                });
            direction.ThemeTypeVariation = TerraceDesign.PaperLink;
            direction.Name = "career-current-direction";
            direction.SetMeta("aim", (int)aim);
            direction.TooltipText = direction.AccessibilityDescription =
                BiographyText("Review, change or pause a personal goal", "Посмотреть, сменить или отложить личную цель");
            var action = RoomLink(paper, BiographyText("Plan my day", "Распланировать день"), () => ReadPaper(_journalDesk, "day"));
            action.ThemeTypeVariation = TerraceDesign.PaperLink;
            action.Name = "career-plan-day";
            return;
        }

        BoldLabel(paper, BiographyText("GROUP DUTY RECORD", "ЗАПИСЬ О ПОРУЧЕНИИ"), 17, Burgundy);
        int selected = Math.Max(0, duties.FindIndex(d => d.Record == _journalDutySelection));
        var body = new VBoxContainer();
        if (duties.Count > 1)
        {
            var picker = new OptionButton { Name = "career-action-picker", FitToLongestItem = false, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            foreach (var duty in duties) picker.AddItem($"{LongDate(duty.Day)} · {DutyLabel(duty.Kind)}");
            picker.Select(selected);
            paper.AddChild(picker);
            picker.ItemSelected += index =>
            {
                _journalDutySelection = duties[(int)index].Record;
                RenderCareerDutyReceipt(body, duties[(int)index]);
            };
        }
        body.AddThemeConstantOverride("separation", 4);
        paper.AddChild(body);
        RenderCareerDutyReceipt(body, duties[selected]);
    }

    private void RenderCareerDutyReceipt(VBoxContainer body, CareerDuty duty)
    {
        ClearChildren(body);
        var group = _world.Organizations[duty.Group];
        OverviewLabel(body, $"{LongDate(duty.Day)} · {group.Name}", 17, MutedInk);
        var title = DutyLabel(duty.Kind);
        var consequence = "";
        Guid? paymentId = null;
        if (duty.Kind == CareerDutyKind.EditIssue && _world.FanzineIssues.FirstOrDefault(i => i.Id.Value == duty.Subject) is { } edition)
        {
            title = edition.Title;
            consequence = BiographyText($"Signed by {CharacterName(_world.Career.CharacterId)} · {edition.Copies} copies printed.",
                $"Подпись — {CharacterName(_world.Career.CharacterId)} · отпечатано {edition.Copies} экз.");
            paymentId = edition.TransactionId;
        }
        else if (duty.Kind == CareerDutyKind.ArrangeTravel && _world.MatchdayPlans.FirstOrDefault(p => p.Id.Value == duty.Subject) is { } trip)
        {
            var fixture = _world.Fixtures.First(f => f.Id == trip.FixtureId);
            title = FixtureLabel(fixture);
            consequence = OptionLabel(trip.OptionId) + " · " + LongDate(fixture.Date);
            if (trip.Outcome is { } result) consequence += BiographyText($" · attended {result.Attendance}", $" · поехали {result.Attendance}");
            if (trip.Cancellation is not null) consequence += BiographyText(" · cancelled", " · отменено");
            paymentId = trip.TransactionId;
        }
        else if (duty.Kind is CareerDutyKind.TableQuestion or CareerDutyKind.CouncilBallot &&
            _world.PolicyDisputes.FirstOrDefault(q => q.Id.Value == duty.Subject) is { } question)
        {
            title = PolicyTitle(question.PolicyId, question.Title);
            consequence = question.Status == PolicyDisputeStatus.Lapsed
                ? BiographyText("Closed without changing policy.", "Вопрос снят. Правила остались прежними.")
                : question.SettledPosition is { } position && question.SettledOn is { } date
                ? $"{LongDate(date)} · {PolicyPositionTitle(question.PolicyId, position, question.Label(position))}"
                : BiographyText("The question is still open.", "Вопрос остаётся открытым.");
            if (duty.Ballot is { } poll)
                consequence += BiographyText($" · for {poll.For}, against {poll.Against}, abstained {poll.Abstentions}",
                    $" · за {poll.For}, против {poll.Against}, воздержались {poll.Abstentions}");
        }
        else if (duty.Kind == CareerDutyKind.ReviewPayment) paymentId = duty.Subject;
        EditorialLabel(body, title, 26, Ink).Name = "career-action-title";
        if (consequence.Length > 0) OverviewLabel(body, consequence, 19, Ink).Name = "career-action-consequence";
        if (paymentId.HasValue && _world.Transactions.FirstOrDefault(t => t.Id == paymentId && t.Source == group.Id.Value.ToString()) is { } payment)
        {
            Rule(body, RuleInk, 1);
            BoldLabel(body, BiographyText("Paid from the group account", "Из кассы группы") +
                $" · {Money(Math.Abs(payment.Amount))} · {OverviewDate(payment.Date)}", 17, Burgundy).Name = "career-action-payment";
        }
    }
}
