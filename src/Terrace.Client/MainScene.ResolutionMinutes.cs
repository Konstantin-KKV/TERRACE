using System.Collections.Generic;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private ReceiptPaper FiledBallotMinutes(OrganizationId group, VisibleHistoryEntry record)
    {
        var question = _world.PolicyDisputes.FirstOrDefault(q => q.OrganizationId == group && q.SettledHistoryId == record.Id);
        if (question?.SettledPosition is not { } decision || question.SettledOn != record.Date
            || _world.Career?.Duties is not { } duties) return null;
        var ballot = duties.FirstOrDefault(d => d.Kind == CareerDutyKind.CouncilBallot && d.Group == group
            && d.Subject == question.Id.Value && d.Day == record.Date && d.Ballot?.Decision == decision)?.Ballot;
        if (ballot is null) return null;
        var lines = new List<string> { PolicyTitle(question.PolicyId, question.Title) };
        if (duties.Any(d => d.Kind == CareerDutyKind.TableQuestion && d.Group == group && d.Subject == question.Id.Value))
            lines.Add(BiographyText("Proposed by ", "Вопрос внёс участник · ") + CharacterName(_world.Career.CharacterId) + " · " + MatchDate(question.RaisedOn));
        lines.Add(BiographyText($"For {ballot.For} · Against {ballot.Against} · Abstained {ballot.Abstentions}",
            $"За {ballot.For} · Против {ballot.Against} · Воздержались {ballot.Abstentions}"));
        lines.Add(BiographyText($"Votes required: {ballot.Required}", $"Для принятия нужно голосов: {ballot.Required}"));
        lines.Add(MatchDate(record.Date) + " · " + PolicyPositionTitle(question.PolicyId, decision, question.Label(decision)));
        return new ReceiptPaper("minutes", BiographyText("Minutes of the members’ ballot", "Протокол голосования"), string.Join("\n", lines));
    }
}
