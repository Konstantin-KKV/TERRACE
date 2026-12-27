namespace Terrace.Core;

public enum DepartureReason { TimeAway, Independent, Transfer }

public static class DepartureNote
{
    public const string Evidence="PrivateDepartureReason";
    public const int QuietDays=7;

    public static HistoricalEvent Entry(PersonalCareer career,CareerCommitment exit)
    {
        var key=FormattableString.Invariant($"terrace/depart/1/{career.StartedId.Value:N}/{exit.RecordId.Value:N}/{exit.On.DayNumber}/{exit.OrganizationId!.Value.Value:N}/{exit.Reason}");
        return new(new EventId(new Guid(CupPartners.Draw(key).AsSpan(0,16))),exit.On,Evidence,exit.Reason!.Value.ToString(),
            [career.CharacterId.Value,exit.RecordId.Value,exit.OrganizationId.Value.Value])
            {RestrictedTo=[],Provenance=DataProvenance.Simulated};
    }
}
