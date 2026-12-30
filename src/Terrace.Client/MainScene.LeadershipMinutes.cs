using System;
using System.Collections.Generic;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    // One projection for the council, opened minutes and history search.
    // A public position on the policy is independent of consent to the terms.
    private string DecisionMinutes(LeadershipDecision decision)
    {
        var result = decision.Outcome;
        var leader = CharacterName(result.LeaderId);
        var title = result.Kind == LeadershipOutcomeKind.Retained
            ? BiographyText($"{leader} stays in office", $"{leader} сохраняет пост")
            : BiographyText($"New leader · {leader}", $"Новый руководитель · {leader}");
        var lines = new List<string> { title };
        if (result.Approach == LeadershipApproach.DecideByOffice)
            lines.Add(BiographyText("Appointed by the leader in office. No vote.",
                "Решение действующего руководителя. Голосования не было."));
        else if (result.Approach == LeadershipApproach.Vote)
        {
            var count = result.Ballots.Where(b => b.ChoiceId == result.LeaderId).Sum(b => b.Weight);
            var total = result.Ballots.Sum(b => b.Weight);
            lines.Add(total == 0 ? BiographyText("Election", "Выборы") :
                BiographyText($"Votes for the winner · {count} of {total}", $"За победителя · {count} из {total}"));
        }
        else
        {
            if (GovernancePolicy.SettlementCount(result) is { } count)
            {
                var weighted = result.Ballots.Any(b => b.Weight != 1);
                var caption = weighted ? BiographyText("Weight for the settlement", "Вес голосов за соглашение")
                    : BiographyText("Backed the settlement", "За соглашение");
                lines.Add(caption + BiographyText($" · {count.Accepted} of {count.Total}   /   {count.Required} needed",
                    $" · {count.Accepted} из {count.Total}   /   нужно {count.Required}"));
                var withheld = result.Ballots.Where(b => b.ChoiceId == null).Select(b => CharacterName(b.VoterId)).ToList();
                if (withheld.Count > 0) lines.Add(BiographyText("Withheld consent · ", "Не поддержали условия · ") + string.Join(", ", withheld));
            }
            else lines.Add(BiographyText("Negotiated settlement", "Соглашение по итогам переговоров"));

            if (result.Terms?.RoleOfferedTo is { } promoted)
                lines.Add(Ui("assembly-settled-promoted", CharacterName(promoted)));
            if (result.Terms?.PolicyCommitment is { } position)
            {
                // A question can be tabled after the review opens. Only the settlement
                // record links that exact question to this decision in older saves.
                var record = _world.History.FirstOrDefault(e => e.Type == "PolicySettled" &&
                    e.RelatedEntityIds.Contains(decision.Id.Value));
                var question = record == null ? null : _world.PolicyDisputes.FirstOrDefault(p =>
                    p.OrganizationId == decision.OrganizationId && p.SettledHistoryId == record.Id && p.SettledPosition == position);
                if (question != null)
                {
                    var term = PolicyPositionTitle(question.PolicyId, position, question.Label(position));
                    lines.Add(BiographyText("Commitment · ", "Обязательство · ") + term);
                    var objections = PolicyObjections(question, position);
                    if (objections.Length > 0)
                        lines.Add(BiographyText("Opposed this policy · ", "Против этой меры · ") + objections);
                }
            }
        }
        if (result.Approach != LeadershipApproach.Negotiate)
        {
            var dissent = result.Disagreements.Where(d => d.Voiced).Select(d => d.CharacterId).Distinct().Select(CharacterName).ToList();
            if (dissent.Count != 0) lines.Add(BiographyText("Spoke against · ", "Открыто против · ") + string.Join(", ", dissent));
        }
        return string.Join("\n", lines);
    }

    private string PolicyObjections(PolicyDispute question, PolicyPosition position)
    {
        var opposite = position == PolicyPosition.For ? PolicyPosition.Against : PolicyPosition.For;
        return string.Join(", ", question.DeclaredStances.Where(s => s.Position == opposite)
            .Select(s => s.CharacterId).Distinct().Select(CharacterName));
    }

    private string RefusedTerms(LeadershipAttempt attempt)
    {
        var candidate = CharacterName(attempt.Terms.CandidateId);
        var summary = BiographyText(
            $"{candidate} · Settlement rejected. Support {attempt.ConsentWeight} of {attempt.TotalWeight}, {attempt.RequiredWeight} needed.",
            $"{candidate} · Условия отклонены. Поддержка {attempt.ConsentWeight} из {attempt.TotalWeight}, нужно {attempt.RequiredWeight}.");
        var withheld = string.Join(", ", attempt.Withheld.Select(CharacterName));
        if (withheld.Length > 0) summary += BiographyText(" Withheld consent · ", " Не поддержали · ") + withheld;
        return MatchDate(attempt.On) + "   /   " + summary;
    }

    private string LeadershipEntry(VisibleHistoryEntry entry)
    {
        // The archive supplies an already-visible event. Never use a later decision
        // or the group's current voting rule to explain the earlier event.
        var owner = GetSelectedOrganization().Id;
        foreach (var decision in _world.LeadershipDecisions)
        {
            if (decision.OrganizationId != owner) continue;
            if (decision.Outcome?.HistoryId == entry.Id) return DecisionMinutes(decision);
            if (decision.OpenedHistoryId == entry.Id)
                return decision.Cause == LeadershipDecisionCause.Challenge
                    ? BiographyText("A public challenge opened a leadership review.", "Публичное возражение привело к пересмотру руководства.")
                    : BiographyText("The group opened a leadership review.", "Группа открыла обсуждение руководства.");
            if (decision.FailedAttempts.FirstOrDefault(a => a.HistoryId == entry.Id) is { } failed)
                return RefusedTerms(failed);
        }
        return null;
    }
}
