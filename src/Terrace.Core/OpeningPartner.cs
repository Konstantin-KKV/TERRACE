namespace Terrace.Core;

public sealed record OpeningPartner(EventId Conversation,CharacterId Peer,int Cost)
{
    public const int Days=28;
    public const string Evidence="PrivateOpeningShift";

    public HistoricalEvent Entry(PersonalCareer career,CareerCommitment work)
    {
        var key=FormattableString.Invariant($"terrace/opening/1/{career.StartedId.Value:N}/{career.StartAs!.Entry(career).Id.Value:N}/{work.RecordId.Value:N}/{work.On.DayNumber}/{Conversation.Value:N}/{Peer.Value:N}/{Cost}");
        return new(new EventId(new Guid(CupPartners.Draw(key).AsSpan(0,16))),work.On,Evidence,
            "First workshop partnership",[career.CharacterId.Value,work.RecordId.Value,Conversation.Value,Peer.Value])
            {RestrictedTo=[],Provenance=DataProvenance.Simulated};
    }
}
