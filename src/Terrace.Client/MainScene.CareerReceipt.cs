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
            BoldLabel(paper, BiographyText("PERSONAL RECORD", "ЛИЧНАЯ ЗАПИСЬ"), 17, Burgundy);
            var entry = _simulator.PersonalHistory(career.CharacterId).FirstOrDefault();
            if (entry is null) return;
            OverviewLabel(paper, LongDate(entry.Date), 18, MutedInk);
            if (entry.Id == career.StartedId)
            {
                EditorialLabel(paper, BiographyText("Opened the personal account", "Открыт личный счёт"), 27, Ink);
                OverviewLabel(paper, BiographyText("Opening savings", "Стартовые накопления") + " · " + Money(PersonalCareer.OpeningSavings), 19, Ink);
            }
            else EditorialLabel(paper, BiographyRecordText(entry, career), 23, Ink);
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
                RenderDuty(duties[(int)index]);
            };
        }
        body.AddThemeConstantOverride("separation", 4);
        paper.AddChild(body);
        void RenderDuty(CareerDuty duty)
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
                consequence = BiographyText($"Signed by {CharacterName(career.CharacterId)} · {edition.Copies} copies printed.",
                    $"Подпись — {CharacterName(career.CharacterId)} · отпечатано {edition.Copies} экз.");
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
                consequence = question.SettledPosition is { } position && question.SettledOn is { } date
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
        RenderDuty(duties[selected]);
    }
}
