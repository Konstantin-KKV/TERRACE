namespace Terrace.Core;

public enum DepartureReason { TimeAway, Independent, Transfer, Mandate }

public static class DepartureNote
{
    public const string Evidence="PrivateDepartureReason";
    public const int QuietDays=7;

    public static EventId? Disagreed(WorldState world, OrganizationId group, EventId? beforeExit = null)
    {
        var rule = beforeExit is { } exit ? world.DecisionBefore(group, exit) : world.Decision(group);
        if (rule?.SettledHistoryId is not { } minutes || rule.SettledPosition == null) return null;
        var duty = world.Career?.Duties?.FirstOrDefault(d => d.Kind == CareerDutyKind.CouncilBallot &&
            d.Group == group && d.Subject == rule.Id.Value && d.Day == rule.SettledOn &&
            d.Ballot?.Decision == rule.SettledPosition &&
            d.Ballot.Vote is PolicyPosition.For or PolicyPosition.Against && d.Ballot.Vote != rule.SettledPosition);
        if (duty == null || !world.History.TakeWhile(h => h.Id != beforeExit).Any(h => h.Id == duty.Record))
            return null;
        return minutes;
    }

    public static HistoricalEvent Entry(PersonalCareer career,CareerCommitment exit,EventId? mandate = null)
    {
        if ((exit.Reason == DepartureReason.Mandate) != mandate.HasValue)
            throw new InvalidOperationException("The private note must match the contested rule.");
        var ids = new List<Guid> { career.CharacterId.Value, exit.RecordId.Value, exit.OrganizationId!.Value.Value };
        if (mandate is { } minutes) ids.Add(minutes.Value);
        var key=FormattableString.Invariant($"terrace/depart/1/{career.StartedId.Value:N}/{exit.RecordId.Value:N}/{exit.On.DayNumber}/{exit.OrganizationId!.Value.Value:N}/{exit.Reason}");
        return new(new EventId(new Guid(CupPartners.Draw(key).AsSpan(0,16))),exit.On,Evidence,exit.Reason!.Value.ToString(),
            ids)
            {RestrictedTo=[],Provenance=DataProvenance.Simulated};
    }
}
