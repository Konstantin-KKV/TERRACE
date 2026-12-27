namespace Terrace.Core;

/// <summary>A retirement with two or more prepared successors uses the existing
/// leadership vote. Preserve the actual short list, including people with no votes.</summary>
public sealed record VacancyBallot(CharacterId Predecessor, CharacterId[] Candidates,
    LeadershipDecision Decision)
{
    public const string Evidence="VacancyShortlist";
    public LeadershipOutcome Result=>Decision.Outcome!;
    public int Support=>Result.Ballots.Where(b=>b.ChoiceId==Result.LeaderId).Sum(b=>b.Weight);
    public int Cast=>Result.Ballots.Sum(b=>b.Weight);

    public HistoricalEvent Seal(EventId step)
    {
        if(Result.SuccessionHistoryId is not { } appointment)
            throw new InvalidDataException("A contested vacancy needs an appointment.");
        Guid[] ids=[Decision.OrganizationId.Value,Decision.Id.Value,step.Value,
            Predecessor.Value,Decision.OpenedHistoryId.Value,Result.HistoryId.Value,appointment.Value,
            ..Candidates.Select(id=>id.Value)];
        var key=FormattableString.Invariant($"terrace/vacancy/1/{Decision.OpenedOn.DayNumber}/{Result.Governance}/{Result.LeaderId.Value:N}/{Result.Legitimacy}/")
            +string.Join("/",ids.Select(id=>id.ToString("N")))+"/"+
            string.Join("/",Result.Ballots.Select(b=>FormattableString.Invariant($"{b.VoterId.Value:N}-{b.ChoiceId?.Value:N}-{b.Weight}")));
        return new HistoricalEvent(new(new Guid(CupPartners.Draw(key).AsSpan(0,16))),Decision.OpenedOn,
            Evidence,"Retirement vote",ids)
            { RestrictedTo=[Decision.OrganizationId],Provenance=DataProvenance.Simulated };
    }

    public static VacancyBallot Read(HistoricalEvent row,LeadershipDecision decision)
    {
        var ids=row.RelatedEntityIds.ToArray();
        if(ids.Length is not (9 or 10) || decision.Outcome==null)
            throw new InvalidDataException("Invalid successor list.");
        return new(new CharacterId(ids[3]),ids.Skip(7).Select(id=>new CharacterId(id)).ToArray(),decision);
    }
}
