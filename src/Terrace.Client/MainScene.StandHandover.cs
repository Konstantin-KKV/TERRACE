using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private static string HandoverTitleRu(EventDefinitionId id) => id == StandHandover.Lesson
        ? "Урок у старших" : "Ученик вернулся";

    private static string HandoverChoiceRu(string key) => key switch
    {
        StandHandover.Teach => "Обучить и позвать снова",
        StandHandover.Independent => "Только обучить",
        StandHandover.Decline => "Оставить записи в группе",
        StandHandover.Bid => "Выдвинуть в кандидаты",
        _ => "Оставить вне группы"
    };

    private string HandoverLabel(string key) => _russian ? HandoverChoiceRu(key) : key switch
    {
        StandHandover.Teach => "Teach and invite back",
        StandHandover.Independent => "Teach only",
        StandHandover.Decline => "Keep records private",
        StandHandover.Bid => "Open a membership bid",
        _ => "Stay independent"
    };

    private string HandoverBrief(TriggeredEvent e)
    {
        var mentor = CharacterName(e.EligibleCharacters[0]);
        var guest = CharacterName(e.EligibleCharacters[1]);
        var work = StandHandover.Activity(_world,e);
        var topic = LocalizedSkill(work.Skill);
        var activity = work.Skill == CharacterSkill.CommunityWork ? BiographyText("Culture night","Вечер культуры")
            : BiographyText("Home support","Домашняя трибуна");
        var end = MatchDate(e.TriggeredOn.AddDays(StandHandover.Window - 1));
        var heading = $"{activity} · {mentor} → {guest} · {topic}";
        if (e.DefinitionId == StandHandover.Review)
            return heading + "\n" + BiographyText(
                $"The mentor has returned to the same work. By {end}, invite the guest to apply or leave them independent. Admission requires a separate decision.",
                $"Наставник вернулся к делу. До {end} можно выдвинуть ученика в кандидаты. Приём в группу решается отдельно.");
        var proof = _world.History.First(h => h.Id == e.TriggeringHistoryId).RelatedEntityIds.ElementAt(1);
        var since = _world.History.First(h => h.Id.Value == proof).Date.Year;
        return heading + "\n" + BiographyText(
            $"By {end}, teach from records dating back to {since}. ",
            $"До {end} можно передать навык по записям с {since} года. ") + HandoverTerms(work.Skill,_world.CurrentDate.Year + 1);
    }

    private string HandoverTerms(CharacterSkill skill, int year)
    {
        var next = skill == CharacterSkill.CommunityWork
            ? BiographyText("another paid culture night","ещё один оплаченный вечер культуры")
            : BiographyText("another paid home display","ещё одну оплаченную акцию на домашнем матче");
        return BiographyText(
            $"For a review in {year}, the mentor must attend {next}. The guest may join another group.",
            $"Для выдвижения в {year} г. наставнику нужно посетить {next}. Ученик может выбрать другую группу.");
    }

    private string HandoverTrail(VisibleHistoryEntry entry)
    {
        if (entry.Type != StandHandover.Taught) return string.Empty;
        var source = _world.History.FirstOrDefault(h => h.Id == entry.Id);
        var first = _world.TriggeredEvents.FirstOrDefault(e => e.DefinitionId == StandHandover.Lesson
            && e.Id.Value == source?.RelatedEntityIds.FirstOrDefault());
        if (first?.SelectedChoiceId != StandHandover.Teach || first.ResolvedOn is not { } on) return string.Empty;
        var review = _world.TriggeredEvents.FirstOrDefault(e => e.OrganizationId == first.OrganizationId
            && e.DefinitionId == StandHandover.Review);
        if (review == null) return "\n" + (_world.CurrentDate.Year > on.Year + 1
            ? BiographyText("The review window closed.", "Срок повторной встречи истёк.")
            : HandoverTerms(StandHandover.Activity(_world,first).Skill,on.Year + 1));
        return "\n" + FormatDate(review.ResolvedOn ?? review.TriggeredOn) + " · " +
            (review.SelectedChoiceId != null ? HandoverLabel(review.SelectedChoiceId)
                : review.ResolvedOn == null ? BiographyText("Before the council", "На рассмотрении совета")
                : BiographyText("Invitation expired", "Приглашение истекло"));
    }

    private string HandoverProblemLabel(string reason) => !_russian ? reason : reason switch
    {
        "Resolve the council dispute first." => "Сначала решите спор в совете.",
        "The teacher or guest is no longer available." => "Наставник или ученик больше не может участвовать.",
        _ => "Приглашение больше не действует."
    };

    private string HandoverReceipt(VisibleHistoryEntry entry, OrganizationId group)
    {
        if (entry.Type == StandHandover.Lapsed) return "Встреча не состоялась за год. Навык остался у ученика.";
        var h = _world.History.FirstOrDefault(h => h.Id == entry.Id && h.RestrictedTo?.Contains(group) == true);
        if (h == null) return null;
        var item = _world.TriggeredEvents.FirstOrDefault(e => e.OrganizationId == group && StandHandover.Applies(e.DefinitionId)
            && (e.TriggeringHistoryId == entry.Id || e.Id.Value == h.RelatedEntityIds.FirstOrDefault()));
        if (item == null) return null;
        var names = $"{CharacterName(item.EligibleCharacters[0])} → {CharacterName(item.EligibleCharacters[1])}";
        var skill = LocalizedSkill(StandHandover.Activity(_world,item).Skill);
        return entry.Type switch
        {
            StandHandover.Taught => $"{names} · Передан навык «{skill}».",
            StandHandover.Proposed => $"{names} · Открыта заявка на вступление.",
            _ => $"{HandoverTitleRu(item.DefinitionId)} · {names} · {skill}."
        };
    }
}
