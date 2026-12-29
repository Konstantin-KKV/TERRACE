using Terrace.Core;

namespace Terrace.Simulation;

public sealed record StandBallotPrompt(OrganizationId Group, CommunityEventId Meeting, CharacterId Member, DateOnly Evening,
    DateOnly Today, DateOnly Closes, StandPosition Position, StandVoice Opening, StandBallot? Filed);

public sealed partial class CampaignSimulator
{
    // One person's statement, never a decision for the group. Declining to
    // file anything keeps the existing process for that evening intact.
    public IReadOnlyList<StandBallotPrompt> StandQuestions()
    {
        if (_world.Career is not { IsPersonalMode: true } career || _world.StandMinutes.Count == 0) return [];
        var today = _world.CurrentDate;
        var opportunities = new List<StandBallotPrompt>();
        foreach (var (owner, charter) in StandCompact.Charters.OrderBy(p => p.Key.Value))
        {
            if (_world.Compact(owner) is not { } last || last.Permits() || _world.IsDissolved(owner) ||
                !_world.Organizations.TryGetValue(owner, out var group) ||
                !VotingMembers(group).Contains(career.CharacterId) ||
                CompactEvening(owner) is not { } evening || evening.EventDate < career.StartedOn ||
                !evening.Outcome!.Participants.Contains(career.CharacterId) ||
                today.DayNumber - evening.EventDate.DayNumber is < 0 or > 13 ||
                evening.EventDate.DayNumber > DateOnly.MaxValue.DayNumber - 13) continue;
            opportunities.Add(new(owner, evening.Id, career.CharacterId, evening.EventDate, today,
                evening.EventDate.AddDays(13), last.Result, charter.Voice(career.CharacterId),
                _world.StandBallotFor(evening.Id)));
        }
        return opportunities;
    }

    // The diary may follow a later ruling only while the original signed page
    // and the council's group-restricted record are both still accessible.
    public StandMinute? ReviewOfMyAnswer(EventId signature)
    {
        if (_world.Career is not { IsPersonalMode: true, StandBallots: { } ballots } career ||
            ballots.Find(b => b.Evidence().Id == signature) is not { } ballot ||
            _world.History.Find(h => h.Id == signature) is not { } entry ||
            entry.Type != StandBallot.Record || entry.RestrictedTo?.SequenceEqual([ballot.Group]) != true ||
            !CanReadPersonalRecord(entry, career.CharacterId)) return null;
        var minute = _world.StandMinutes.FirstOrDefault(m => m.Reply == signature && m.Group == ballot.Group &&
            m.Source == ballot.Meeting && m.On >= ballot.Signed && m.On <= _world.CurrentDate);
        if (minute == null) return null;
        var id = minute.Evidence().Id;
        return _world.History.Find(h => h.Id == id) is { } proof && minute.MatchesRecord(proof) ? minute : null;
    }

    public StandBallot FileStandBallot(StandBallotPrompt question, StandOpinion answer)
    {
        var career = ActiveCareer();
        if (!Enum.IsDefined(answer) || question.Filed != null || !StandQuestions().Contains(question))
            throw new InvalidOperationException("This statement is no longer available.");
        var reply = new StandBallot(question.Group, question.Meeting, career.CharacterId, _world.CurrentDate, answer);
        var note = reply.Evidence();
        if (_world.History.Any(h => h.Id == note.Id))
            throw new InvalidOperationException("Duplicate stand response.");
        (career.StandBallots ??= []).Add(reply);
        _world.History.Add(note);
        return reply;
    }
}
