using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private EventId? _letterTopic;

    private string PublicWork(PublicBrief brief)
    {
        var activity = brief.Subject switch
        {
            PressSubject.Display => BiographyText("Stand display", "Перформанс"),
            PressSubject.Voices => BiographyText("Chant", "Заряд"),
            PressSubject.Community => BiographyText("Community gathering", "Встреча сообщества"),
            _ => BiographyText("Change of leadership", "Смена руководителя")
        };
        return $"{brief.Day:dd.MM.yyyy}  ·  {activity}" + (brief.Subject == PressSubject.Succession ? "" :
            BiographyText($"  ·  {brief.Participants} took part, {brief.Needed} needed", $"  ·  участвовали {brief.Participants}, требовалось {brief.Needed}"));
    }

    private string QuestionFromPaper(PublicBrief brief) => brief.Subject switch
    {
        PressSubject.Display => BiographyText("Did the stand take on a bigger display than it could manage?",
            "Трибуна замахнулась на слишком большой перформанс?"),
        PressSubject.Voices => BiographyText("Why did the chant fall short this time?", "Почему на этот раз заряд не удался?"),
        _ => BiographyText("Could the group rally enough people for the gathering?", "Удалось ли собрать людей на встречу?")
    };

    private OfficialStatement PrintedLetter(VisibleHistoryEntry entry) =>
        entry.Type is OfficialStatement.Published or OfficialStatement.Reply
            ? _world.OfficialLetters.FirstOrDefault(mail => mail.Statement.Id == entry.Id)?.Statement : null;

    private string OfficialHeading(OfficialStatement item)
    {
        var admission = item.Subject.Question ? BiographyText("We fell short.", "Мы не справились.")
            : BiographyText("We confirm the result.", "Подтверждаем итог.");
        return $"{item.Byline}  /  {admission}";
    }

    private string OfficialCopy(OfficialStatement item) => $"{OfficialHeading(item)} {OfficialDetails(item)}";

    private string OfficialDetails(OfficialStatement item)
    {
        var proof = item.Citation == null ? "" : BiographyText(" Completed work — ", " Выполненная работа — ") + PublicWork(item.Citation) + ".";
        return $"{PublicWork(item.Subject)}.{proof} " +
            BiographyText($"Readers reached: {item.Reach} · new: {item.NewReaders} · 90-day audience at issue: {item.Audience}.",
                $"Получили выпуск: {item.Reach} · новых: {item.NewReaders} · за 90 дней к дате выпуска: {item.Audience}.");
    }

    private EventId? PrintOfficialDesk(VBoxContainer page, OrganizationId owner)
    {
        var choices = _simulator.OfficialPressOpportunities(owner);
        var previous = _world.OfficialLetters.LastOrDefault(m => m.Statement.Owner == owner)?.Statement;
        if (choices.Count == 0 && previous == null) return null;
        EventId? selected = null;
        var count = _simulator.OfficialReadership(owner);
        var header = BiographyText($"GROUP COLUMN   /   readers in 90 days: {count}", $"СЛОВО ГРУППЫ   /   читателей за 90 дней — {count}");
        var account = BoldLabel(page, header, 17, Burgundy);
        account.Name = "official-account";
        account.AddThemeFontOverride("font", _figureFont);
        if (previous != null && previous.Issued.AddDays(OfficialStatement.Interval) > _world.CurrentDate)
        {
            var next = previous.Issued.AddDays(OfficialStatement.Interval);
            OverviewLabel(page, BiographyText($"Next column from {next:dd.MM.yyyy}.", $"Следующая колонка с {next:dd.MM.yyyy}."), 17, Ink);
        }
        if (choices.Count != 0)
        {
            int index = Math.Max(0, choices.ToList().FindIndex(c => c.Subject.Source == _letterTopic));
            var topic = choices[index];
            var source = topic.Subject;
            selected = source.Source;
            var id = source.Source.Value.ToString("N");
            var closing = source.Day.AddDays(OfficialStatement.Deadline);
            var prompt = source.Question ? BiographyText("Opinion   /   ", "Мнение   /   ") + QuestionFromPaper(source) : BiographyText("Confirm the outcome", "Подтвердить итог");
            EditorialLabel(page, prompt, 23, Ink).Name = "official-prompt";
            var tools = new HFlowContainer();
            page.AddChild(tools);
            RoomLink(tools, PublicWork(source), () => OpenArchiveRecord(source.Source)).Name = "official-review-" + id;
            if (choices.Count > 1)
                RoomLink(tools, BiographyText($"Next topic  {index+1}/{choices.Count}", $"Другая тема  {index+1}/{choices.Count}"), () =>
                {
                    _letterTopic = choices[(index+1)%choices.Count].Subject.Source;
                    RefreshNewsDesk();
                    _newsColumns.FindChild("official-next", true, false)?.CallDeferred(Control.MethodName.GrabFocus);
                }).Name = "official-next";
            var signature = topic.Basic.Byline;
            OverviewLabel(page, BiographyText($"{signature} · sign by {closing:dd.MM} · one column per week",
                $"{signature} · подпись до {closing:dd.MM} · одна колонка в неделю"), 17, MutedInk);
            var verb = source.Question ? BiographyText("Acknowledge shortfall", "Признать неудачу") : BiographyText("Confirm", "Подтвердить");
            LetterButton(page, verb, topic.Basic, "official-answer-" + id);
            if (topic.WithEvidence is { Citation: { } proof } backed)
            {
                var append = BiographyText(" and cite completed work", " и сослаться на успех");
                OverviewLabel(page, PublicWork(proof), 17, Ink);
                LetterButton(page, verb + append, backed, "official-cite-" + id);
            }
        }
        Rule(page, Burgundy, 2);
        return selected;
    }

    private void LetterButton(Container page, string verb, OfficialStatement draft, string name)
    {
        var label = verb + BiographyText($"  ·  reach {draft.Reach} (+{draft.NewReaders})",
            $"  ·  охват {draft.Reach} (+{draft.NewReaders})");
        var link = RoomLink(page, label, () =>
        {
            try
            {
                var signed = _simulator.PublishOfficialStatement(draft.Owner, draft.Signer, draft.Subject.Source, draft.Citation?.Source);
                _letterTopic = null;
                _archiveNeedsRefresh = true;
                OpenArchiveRecord(signed.Id);
            }
            catch (InvalidOperationException)
            {
                RefreshNewsDesk();
                _statusLabel.Text = BiographyText("Review the current issue and signing authority.", "Проверьте свежий выпуск и право подписи.");
            }
        });
        link.Name = name;
        link.Alignment = HorizontalAlignment.Left;
        link.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        link.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
    }

    private void OfficialSources(OfficialStatement signed)
    {
        void SourceLink(string key, string kind, PublicBrief source)
        {
            var link = RoomLink(_archivePaymentLinks, $"{kind} · {source.Day:dd.MM.yyyy}", () => OpenArchiveRecord(source.Source));
            link.Name = key + source.Source.Value.ToString("N");
        }
        SourceLink("official-source-", BiographyText("Original result", "Исходное событие"), signed.Subject);
        if (signed.Citation != null)
            SourceLink("official-proof-", BiographyText("Completed work", "Выполненная работа"), signed.Citation);
    }
}
