using System;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private const string ServiceTitleRu = "Годы на трибуне";

    private string ServiceLabel(string choice) => choice switch
    {
        GroupService.Print => BiographyText("Print the booklet", "Напечатать выпуск") + $" · {GroupService.Cost}",
        GroupService.Teach => BiographyText("Hand over the work", "Передать дело"),
        _ => BiographyText("Keep the record only", "Оставить запись в архиве")
    };

    private string ServiceSubject(ServiceKind kind) => kind switch
    {
        ServiceKind.MatchArchive => BiographyText("Home and away archive","Дома и на выезде"),
        ServiceKind.Away => BiographyText("Away travel", "Выезды"),
        ServiceKind.Community => BiographyText("Community gatherings", "Встречи группы"),
        ServiceKind.Press => BiographyText("Fanzines", "Фанзины"),
        _ => BiographyText("Home support", "Домашняя трибуна")
    };

    private string AcrossGenerations(MatchChronicle book)
    {
        var older = CharacterName(book.Witness);
        var younger = CharacterName(book.Newcomer);
        var overlap = book.HomeYears + book.AwayYears - book.Records.Length;
        return BiographyText($"Home matches in {book.HomeYears} years, away trips in {book.AwayYears}. Both · {overlap}. " +
            $"{older} is on the first and last sheets. The last one also lists {younger}.",
            $"За {book.HomeYears} из {book.Records.Length} лет есть записи о домашних матчах, за {book.AwayYears} — о выездах. Общих лет · {overlap}. " +
            $"{older} в первой и последней ведомостях. В последней есть и {younger}.");
    }

    private string ServiceBrief(TriggeredEvent item)
    {
        var (years, kind, skill) = GroupService.Describe(_world, item);
        var group = _world.Organizations[item.OrganizationId];
        var gain = Math.Min(100 - group.LeadershipConfidence, GroupService.Confidence);
        var end = MatchDate(item.TriggeredOn.AddDays(GroupService.Window - 1));
        var title = ServiceSubject(kind);
        var confidence = gain > 0
            ? BiographyText($"Leadership confidence +{gain}.", $"Доверие к руководству +{gain}.")
            : BiographyText("Leadership confidence is already at its maximum.", "Доверие к руководству уже на максимуме.");
        var print = _russian
            ? $"{title} · {years} лет. До {end} можно выпустить сборник №{years} за {GroupService.Cost}. В кассе {group.Cash:0.##}. {confidence}"
            : $"{title} · {years} years. Print booklet No. {years} by {end} for {GroupService.Cost}. Cash {group.Cash:0.##}. {confidence}";
        if (kind == ServiceKind.MatchArchive && GroupService.ForOffer(_world,item)?.Chronicle is { } book)
            print += "\n" + AcrossGenerations(book);
        if (item.EligibleCharacters is not [var person]
            || _simulator.ChoiceUnavailableReason(item.Id, GroupService.Teach) != null)
            return print + "\n" + BiographyText("No eligible apprentice this year.", "В этом году некому передать дело.");
        var name = CharacterName(person);
        var topic = LocalizedSkill(skill);
        return print + "\n" + (_russian ? $"Или передать дело бесплатно. {name} освоит навык «{topic}»."
            : $"Alternatively, {name} can learn {topic} at no cost.");
    }

    // Expand the selected record only. The first and last documented years
    // are evidence of activity, never a guess about when the group was founded.
    private string ServiceArchiveTrail(VisibleHistoryEntry entry)
    {
        if (entry.Type is not (GroupService.Source or GroupService.Paid or GroupService.Taught)) return string.Empty;
        var owner = GetSelectedOrganization().Id;
        var item = ServiceDecision(entry,owner);
        if (item == null || GroupService.ForOffer(_world,item) is not { } service
            || _world.History.FirstOrDefault(h => h.Id == service.Records[0]) is not { } first) return string.Empty;
        var dates = $"{FormatDate(first.Date)} — {FormatDate(item.TriggeredOn)}";
        var trail = BiographyText($"Records used · {dates}", $"Записи к юбилею · {dates}");
        if (service.Chronicle is { } book) trail += "\n" + AcrossGenerations(book);
        if (entry.Type == GroupService.Source && item.SelectedChoiceId != null && item.ResolvedOn is { } settled)
        {
            var decision = item.SelectedChoiceId switch
            {
                GroupService.Print => BiographyText($"Booklet printed for {GroupService.Cost}.", $"Сборник напечатан за {GroupService.Cost}."),
                GroupService.Teach => BiographyText("A younger member learned the work.", "Младшему участнику передали опыт."),
                _ => BiographyText("Kept in the archive at no extra cost.", "Запись оставили в архиве без дополнительных расходов.")
            };
            trail += "\n" + FormatDate(settled) + " · " + decision;
        }
        return "\n" + trail;
    }

    private TriggeredEvent ServiceDecision(VisibleHistoryEntry entry, OrganizationId group)
    {
        var record = _world.History.FirstOrDefault(h => h.Id == entry.Id && h.RestrictedTo?.Contains(group) == true);
        if (record == null) return null;
        return _world.TriggeredEvents.FirstOrDefault(e => e.OrganizationId == group && e.DefinitionId == GroupService.Key
            && (entry.Type == GroupService.Source ? e.TriggeringHistoryId == entry.Id : e.Id.Value == record.RelatedEntityIds.First()));
    }

    private string ServiceReceipt(VisibleHistoryEntry entry, OrganizationId group)
    {
        var item = ServiceDecision(entry,group);
        if (item == null) return entry.Text;
        var (years, kind, skill) = GroupService.Describe(_world, item);
        var subject = ServiceSubject(kind);
        return entry.Type switch
        {
            GroupService.Paid => $"«{subject}» · Выпущен юбилейный сборник №{years}. Из кассы оплачено {GroupService.Cost}.",
            GroupService.Taught => $"«{subject}» · {CharacterName(item.EligibleCharacters.Single())} осваивает навык «{LocalizedSkill(skill)}».",
            _ => $"{subject} · В архиве группы есть записи за {years} лет."
        };
    }
}
