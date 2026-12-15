using System.Linq;
using Terrace.Core;

public partial class MainScene
{
    private string TravelMandateText(HistoricalEvent receipt)
    {
        var ids = receipt.RelatedEntityIds.ToArray();
        if (receipt.Type is TravelMandate.Exits or TravelMandate.Renewal)
        {
            var decision = _world.LeadershipDecisions.First(d => d.Id.Value == ids[2]);
            var vote = decision.Outcome!;
            var support = vote.Ballots.Count(b => b.ChoiceId == vote.LeaderId);
            var reason = receipt.Type == TravelMandate.Exits
                ? BiographyText("After two members left over away places", "После ухода двух участников из-за нехватки мест")
                : BiographyText("After a confidence crisis", "После кризиса доверия");
            var name = CharacterName(vote.LeaderId);
            var tied = vote.Ballots.Where(b => b.ChoiceId != vote.LeaderId)
                .GroupBy(b => b.ChoiceId).Any(g => g.Count() == support);
            string result;
            if (vote.Kind == LeadershipOutcomeKind.Retained)
                result = tied ? BiographyText("the incumbent stayed after a tie", "при равенстве голосов полномочия сохранены")
                    : BiographyText("the incumbent stayed", "полномочия сохранены");
            else result = BiographyText("the group changed leaders", "избран новый руководитель");
            return BiographyText(
                $"{reason}, {result}. {name} · {support}/{vote.Ballots.Count} votes. A trip for everyone takes priority over new invitations.",
                $"{reason} {result}. {name} · {support} из {vote.Ballots.Count} голосов. Сначала общий выезд, потом новые приглашения.");
        }
        var leader = CharacterName(new CharacterId(ids[2]));
        if (receipt.Type == TravelMandate.Missed)
            return BiographyText($"{leader} · No away match brought everyone together this season.",
                $"{leader} · За сезон так и не удалось вывезти всю группу.");
        var trip = _world.MatchdayPlans.First(p => p.Outcome?.HistoryId.Value == ids[4]);
        var date = trip.Outcome!.ResolvedOn.ToString("dd.MM.yyyy");
        var count = trip.Outcome.Attendance;
        return BiographyText($"Away together · {date} · {leader}. All {count} available members travelled. Spare seats now go first to less frequent travellers.",
            $"Вместе на выезд · {date} · {leader}. Поехали все, кто мог. Участников — {count}. Теперь свободные места в первую очередь получат те, кто ездил реже.");
    }
}
