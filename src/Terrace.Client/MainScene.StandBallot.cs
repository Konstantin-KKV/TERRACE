using Godot;
using System;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private string StandAnswerText(StandOpinion vote) => vote switch
    {
        StandOpinion.Reopen => BiographyText("Support reopening", "За возобновление заказов"),
        StandOpinion.Wait => BiographyText("Keep the pause", "Продлить паузу"),
        _ => BiographyText("Abstain", "Воздержаться")
    };

    private string StandSignature(StandBallot record) =>
        CharacterName(record.Member) + " · " + StandAnswerText(record.Answer) + " · " + OverviewDate(record.Signed);

    private string HearingSummary(StandMinute verdict)
    {
        var minimum = verdict.Restricted ? 3 : 2;
        var basis = verdict.Motion == StandMotion.Archive
            ? BiographyText("Recorded without changing the decision.", "Позиции записаны. Решение оставлено в силе.")
            : verdict.For == verdict.Against
            ? BiographyText("Tied. The earlier decision stands.", "Поровну. Прежнее решение остаётся в силе.")
            : verdict.For < verdict.Against
            ? BiographyText("The call lacked a majority.", "Большинство против.")
            : verdict.For < minimum
            ? BiographyText($"At least {minimum} supporters needed.", $"Нужно не меньше {minimum} голосов за.")
            : verdict.Permits()
            ? BiographyText("Orders can resume. Each person still decides whether to go.",
                "Общие заказы возобновлены. Каждый решает сам, идти ли на матч.")
            : BiographyText("Another meeting is needed before orders resume.",
                "До возобновления общих заказов нужна ещё одна встреча.");
        return StandMinuteText(verdict) + "   /   " + basis;
    }

    private string StandPicker(OrganizationId group) => "stand-response-" + group.Value;

    private void PersonalStandQuestions(Container page)
    {
        foreach (var question in _simulator.StandQuestions())
        {
            var group = question.Group;
            var date = OverviewDate(question.Evening);
            var identity = OrganizationName(group);
            var file = new VBoxContainer { Name = "stand-statement-" + group.Value };
            page.AddChild(file);
            Rule(file, Burgundy, 2);
            BoldLabel(file, identity + "   /   " + date, 18, Burgundy);
            if (question.Filed is { } reply)
            {
                var proof = reply.Evidence().Id;
                var signed = SeasonLink(file, StandSignature(reply), "stand-signed-" + group.Value,
                    () => OpenLifeSource(proof, StoryKind.Groups));
                signed.SetMeta("entry", proof.Value.ToString());
                OverviewLabel(file, BiographyText("Sent to the group for one review. Personal tickets stay separate.",
                    "Передано в группу для одного обсуждения. Личные билеты отдельно."), 17, Ink);
                continue;
            }

            var close = OverviewDate(question.Closes);
            OverviewLabel(file, BiographyText(
                $"Should the group resume joint orders? Through {close}, you can replace your own position for this evening. Only the group sees your signed answer. Signing is final.",
                $"Возобновить общие заказы? По {close} включительно можно изменить свой голос для этой встречи. Подпись окончательная. Ответ увидит только группа."), 18, Ink);
            var previous = question.Opening switch
            {
                StandVoice.Hold => BiographyText("Keep the pause", "Продлить паузу"),
                StandVoice.Return => BiographyText("Ready to return", "Вернуться на трибуну"),
                _ => BiographyText("Document the meeting. Support a second call if two witnesses suffice",
                    "Записать итоги. Поддержать повторный призыв, если достаточно двух свидетелей")
            };
            OverviewLabel(file, BiographyText($"Without a reply · {previous}. The council decides separately.",
                $"Без ответа · {previous}. Решение примет совет."), 17, MutedInk);
            var row = Columns(file, 8);
            var choices = new OptionButton { Name = StandPicker(group), FitToLongestItem = false,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                AccessibilityName = BiographyText("My position for this meeting", "Мой голос на этой встрече") };
            row.AddChild(choices);
            choices.AddItem(BiographyText("Choose a response", "Выбрать ответ"), 0);
            foreach (var answer in Enum.GetValues<StandOpinion>())
                choices.AddItem(StandAnswerText(answer), (int)answer + 1);
            choices.Select(0);
            var submit = RoomLink(row, BiographyText("Sign once", "Подписать"), () =>
            {
                int selected = choices.GetSelectedId();
                if (selected <= 0) return;
                RunCareerAction(() => StandSignature(_simulator.FileStandBallot(question, (StandOpinion)(selected - 1))),
                    "stand-signed-" + group.Value);
            }, arrow: false);
            submit.Name = "stand-sign-" + group.Value;
            submit.Disabled = true;
            submit.AccessibilityDescription = submit.TooltipText =
                BiographyText("A signed response cannot be changed. No ticket is booked.",
                    "После подписи голос не изменить. Билет не бронируется.");
            choices.ItemSelected += _ => submit.Disabled = choices.GetSelectedId() <= 0;
        }
    }

    private void ShowSignedStandAnswer(Container page, StandBallot reply)
    {
        var proof = reply.Evidence().Id;
        var line = OverviewLabel(page, StandSignature(reply), 18, Burgundy);
        line.Name = "stand-signed-answer";
        line.SetMeta("entry", proof.Value.ToString());
        RoomLink(page, BiographyText("Signed response", "Подписанный ответ"),
            () => OpenArchiveRecord(proof)).Name = "stand-signed-file";
    }
}
