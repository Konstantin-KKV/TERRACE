namespace Terrace.Core;

public enum ElectionRule { Mandate, Authority, Incumbent, RegisterOrder }

public sealed record ElectionLine(CharacterId Candidate, int Votes, int Authority);

/// <summary>One signed recommendation on each side of an open question.
/// The evidence is shared service. It never specifies who followed the speaker.</summary>
public sealed record ElectionLetter(CharacterId Speaker, CharacterId Nominee, PolicyDisputeId Question,
    PolicyPosition Side, EventId First, EventId Last, int Standing)
{
    public const int Days=365, Gap=7, MinimumStanding=15;
    public string Key()=>FormattableString.Invariant($"{Speaker.Value:N}-{Nominee.Value:N}-{Question.Value:N}-{Side}-{First.Value:N}-{Last.Value:N}-{Standing}");

    // Both must have done the work. Merely being in the room is insufficient.
    public static IEnumerable<(DateOnly Day,EventId Report,CharacterId[] Crew)> Work(WorldState world,OrganizationId group,DateOnly day) =>
        EventTeam.Credits(world,group,day).Where(c=>day.DayNumber-c.Day.DayNumber<Days)
            .GroupBy(c=>c.Project).Select(g=>(g.First().Day,g.Key,g.Select(c=>c.Job.Worker).Distinct().ToArray()))
            .Where(item=>item.Item3.Length>=2).OrderBy(item=>item.Day).ThenBy(item=>item.Key.Value);
}

/// <summary>Facts available when the polls closed. The order of Authority
/// follows the recorded voter roll. Never look up today's influence to break
/// a historical tie. Even candidates who polled zero remain on the sheet.</summary>
public sealed record ElectionSheet(Guid[] Candidates, int[] Authority, Guid? InOffice)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ElectionLetter[]? Letters { get; init; }

    public static readonly Guid Marker = new("825b9001-4493-483b-93db-418202620001");

    public IReadOnlyList<ElectionLine> Rank(IReadOnlyList<LeadershipBallot> roll)
    {
        var votes = Candidates.ToDictionary(id=>id, _=>(Votes:0,Authority:0));
        for (int i=0;i<roll.Count;i++)
        {
            if (roll[i].ChoiceId is not {} choice) continue;
            var prior = votes[choice.Value];
            votes[choice.Value] = (checked(prior.Votes+roll[i].Weight),checked(prior.Authority+Authority[i]));
        }
        return votes.Select(pair=>new ElectionLine(new(pair.Key),pair.Value.Votes,pair.Value.Authority))
            .OrderByDescending(row=>row.Votes).ThenByDescending(row=>row.Authority)
            .ThenByDescending(row=>row.Candidate.Value==InOffice).ThenBy(row=>row.Candidate.Value).ToList();
    }

    public ElectionRule Rule(IReadOnlyList<ElectionLine> rows) =>
        rows[0].Votes!=rows[1].Votes ? ElectionRule.Mandate :
        rows[0].Authority!=rows[1].Authority ? ElectionRule.Authority :
        rows[0].Candidate.Value==InOffice ? ElectionRule.Incumbent : ElectionRule.RegisterOrder;

    public Guid Receipt(LeadershipDecision decision, DateOnly day, GovernanceKind governance,
        IReadOnlyList<LeadershipBallot> roll)
    {
        var message = FormattableString.Invariant($"terrace/election/1/{decision.Id.Value:N}/{decision.OrganizationId.Value:N}/{decision.OpenedOn.DayNumber}/{day.DayNumber}/{governance}/{InOffice:N}/")
            + string.Join("/",Candidates.Select(id=>id.ToString("N"))) + "/"
            + string.Join("/",roll.Select((b,i)=>FormattableString.Invariant($"{b.VoterId.Value:N}-{b.ChoiceId?.Value:N}-{b.Weight}-{Authority[i]}")));
        if (Letters!=null) message+="/letters/"+string.Join("/",Letters.Select(l=>l.Key()));
        return new Guid(CupPartners.Draw(message).AsSpan(0,16));
    }
}
