namespace Terrace.Core;

/// <summary>A disagreement over who gets a byline. Only real paid meetings can lead to this
/// optional exchange. A football report and a regulated tournament have independent evidence.
/// A food drive shares a shift without sharing an editorial position.</summary>
public enum StandReply
{
    Invite, Postpone, Decline, Withdraw, Discuss, Mediate, Accept, Sport,
    Expired, Refused, Reconciled, NoMandate, JointReport, SingleReport, EmptyReport, Played, ShortSide,
    Drive, Distributed, Unstaffed
}

public sealed record DebateEntry(StandReply Reply, DateOnly On, EventId Record,
    IReadOnlyList<CharacterId> People, DateOnly? Due=null, FixtureId? Match=null, CommunityEventId? Cup=null)
{
    public const string Kind="StandProgrammeDebate";
    public const string Depot="JointDepotShift";
    public string RecordKind() => Reply is StandReply.Drive or StandReply.Distributed or StandReply.Unstaffed ? Depot : Kind;
    public bool Waiting() => Reply is StandReply.Invite or StandReply.Postpone;
    public string Caption() => FormattableString.Invariant($"{(RecordKind()==Depot ? "Joint depot shift" : "Supporters' programme")} · {Reply} · {On:yyyy-MM-dd} · {People.Count}");
    public Guid[] References(StandDebate debate,EventId previous) =>
        [debate.Owner.Value,debate.Other.Value,debate.Meeting.Value,previous.Value,
         ..Match is { } match ? new[]{match.Value} : [], ..Cup is { } cup ? new[]{cup.Value} : [],
         ..People.Select(p=>p.Value)];

    // The benefit is cooperation between these two groups. No general prestige or cash.
    public (int Trust,int Affinity,int Reliability) Effect(bool host) => Reply switch
    {
        StandReply.Discuss => (0,1,0),
        StandReply.Reconciled => host ? (2,1,0) : (3,1,0),
        StandReply.JointReport => host ? (2,1,2) : (2,2,2),
        StandReply.Distributed => (0,0,2),
        StandReply.Played => host ? (1,3,1) : (2,3,1),
        StandReply.Expired when !host => (0,0,-1),
        StandReply.EmptyReport or StandReply.ShortSide or StandReply.Unstaffed => (0,0,-1),
        _ => (0,0,0)
    };
}

public sealed record StandDebate(OrganizationId Owner, OrganizationId Other, EventId Meeting,
    IReadOnlyList<DebateEntry> Entries)
{
    public DebateEntry Latest() => Entries[^1];
    public static bool Pair(WorldState w,OrganizationId owner,OrganizationId other) =>
        owner!=other && w.Organizations.TryGetValue(owner,out var home) &&
        w.Organizations.TryGetValue(other,out var peer) &&
        home.Provenance==DataProvenance.Fictional && peer.Provenance==DataProvenance.Fictional &&
        home.ClubId==DepotPlacement.Club && peer.ClubId==home.ClubId &&
        w.Clubs[home.ClubId].Provenance==DataProvenance.Fictional;

    public static bool MeetingProof(WorldState w,HistoricalEvent h,OrganizationId owner,OrganizationId other) =>
        h.Type=="OpenMeetingHeld" && h.RestrictedTo==null && h.Provenance==DataProvenance.Simulated &&
        h.RelatedEntityIds.Count==3 && h.RelatedEntityIds.Take(2).SequenceEqual([owner.Value,other.Value]) &&
        w.Transactions.Any(t=>t.Id==h.RelatedEntityIds.Last() && t.Date==h.Date && t.Amount==-50m &&
            t.Category=="Relations" && t.Source==owner.Value.ToString());

    public static StandReply EventReply(StandReply booking,CommunityEventResult result) => booking switch
    {
        StandReply.Sport => result==CommunityEventResult.Completed ? StandReply.Played : StandReply.ShortSide,
        StandReply.Drive => result==CommunityEventResult.Completed ? StandReply.Distributed : StandReply.Unstaffed,
        _ => throw new ArgumentOutOfRangeException(nameof(booking))
    };

    public static bool Reporter(WorldState w,CharacterId id) => w.Characters.TryGetValue(id,out var c) &&
        c.ClubAffinity==DepotPlacement.Club && c.Provenance is DataProvenance.Fictional or DataProvenance.Simulated;

    public (StandReply Reply,CharacterId[] Witnesses) Reports(WorldState w,FixtureId game)
    {
        var ids=new List<CharacterId>();
        int represented=0;
        foreach (var side in new[]{Owner,Other})
        {
            var plan=w.MatchdayPlans.FirstOrDefault(p=>p.OrganizationId==side && p.FixtureId==game &&
                p.Cancellation==null && p.Outcome!=null);
            if (plan?.Outcome is not { } actual) continue;
            var present=actual.Attendees.Where(id=>Reporter(w,id)).Except(ids).ToArray();
            if (present.Length>0) represented++;
            ids.AddRange(present);
        }
        return (represented switch {2=>StandReply.JointReport,1=>StandReply.SingleReport,_=>StandReply.EmptyReport},ids.ToArray());
    }
}

public sealed partial class WorldState
{
    public List<StandDebate> StandDebates { get; } = new();
    public StandDebate? ProgrammeBetween(OrganizationId owner,OrganizationId peer) =>
        StandDebates.LastOrDefault(d=>d.Owner==owner && d.Other==peer || d.Owner==peer && d.Other==owner);
}
