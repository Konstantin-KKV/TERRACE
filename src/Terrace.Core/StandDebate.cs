namespace Terrace.Core;

/// <summary>A disagreement over who gets a byline. Only real paid meetings can lead to this
/// optional exchange. A football report and a regulated tournament have independent evidence.
/// A food drive shares a shift without sharing an editorial position.</summary>
public enum StandReply
{
    Invite, Postpone, Decline, Withdraw, Discuss, Mediate, Accept, Sport,
    Expired, Refused, Reconciled, NoMandate, JointReport, SingleReport, EmptyReport, Played, ShortSide,
    Drive, Distributed, Unstaffed, MoveReview
}

public sealed record DebateEntry(StandReply Reply, DateOnly On, EventId Record,
    IReadOnlyList<CharacterId> People, DateOnly? Due=null, FixtureId? Match=null, CommunityEventId? Cup=null)
{
    public const string Kind="StandProgrammeDebate";
    public const string Depot="JointDepotShift";
    // A replacement commission is limited to the two consenting eyewitnesses.
    // Previously saved unrestricted calls still collect the full set of reports.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool NamedOnly { get; init; }
    public string RecordKind() => Reply is StandReply.Drive or StandReply.Distributed or StandReply.Unstaffed ? Depot : Kind;
    public bool Waiting() => Reply is StandReply.Invite or StandReply.Postpone;
    public bool Reviewing() => Reply is StandReply.Mediate or StandReply.MoveReview;

    // The host can explain the change using its own paid booking. The joint record
    // names the same delegates without disclosing either side's private diary.
    public CommunityEvent? ReviewClash(WorldState state, OrganizationId host, DateOnly asOf) =>
        Reviewing() && On <= asOf && Due > asOf
            ? state.CommunityEvents.FirstOrDefault(e => e.OrganizationId == host && e.EventDate == Due
                && e.ScheduledOn <= asOf && e.Cost > 0) : null;
    public string Caption() => FormattableString.Invariant($"{(RecordKind()==Depot ? "Joint depot shift" : "Supporters' programme")} · {Reply} · {On:yyyy-MM-dd} · {People.Count}")+(NamedOnly ? " · two named editors" : "");
    public Guid[] References(StandDebate debate,EventId previous) =>
        [debate.Owner.Value,debate.Other.Value,debate.Meeting.Value,previous.Value,
         ..debate.Column?.References() ?? Array.Empty<Guid>(),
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

/// <summary>Two fictional clubs dispute which recollection to print. The
/// meeting concerns the recorded match only. No off-field incident is inferred.</summary>
public sealed record RivalColumn(FixtureId Fixture, EventId Result, EventId Visit, EventId? Exchange)
{
    public static bool Pair(WorldState w, OrganizationId owner, OrganizationId other) =>
        w.Organizations.TryGetValue(owner, out var a) && w.Organizations.TryGetValue(other, out var b) &&
        a.ClubId != b.ClubId && a.Provenance == DataProvenance.Fictional && b.Provenance == DataProvenance.Fictional &&
        w.Clubs[a.ClubId].Provenance == DataProvenance.Fictional && w.Clubs[b.ClubId].Provenance == DataProvenance.Fictional &&
        !NationsCup.IsSelect(a.ClubId) && !NationsCup.IsSelect(b.ClubId);

    public static RivalColumn? Read(WorldState w, OrganizationId owner, OrganizationId other, DateOnly meeting)
    {
        if (!Pair(w, owner, other)) return null;
        var a = w.Organizations[owner].ClubId;
        var b = w.Organizations[other].ClubId;
        foreach (var game in w.Fixtures.Where(f => f.Result != null && meeting.DayNumber - f.Date.DayNumber is >= 1 and <= 28 &&
                     (f.HomeClubId == a && f.AwayClubId == b || f.HomeClubId == b && f.AwayClubId == a))
                     .OrderByDescending(f => f.Date).ThenBy(f => f.Id.Value))
        {
            EventId? exchange = null;
            if (game.Kind == FootballFixtureKind.InternationalClubFriendly)
            {
                if (w.InternationalPrograms.Find(p => p.FixtureId == game.Id && p.OrganizerId == owner && p.PartnerId == other)
                    is not { Outcome: { Participants.Count: >0 } trip }) continue;
                exchange = trip.HistoryId;
            }
            else
            {
                var score = game.Result!.Value;
                if (game.Kind != FootballFixtureKind.Club || Math.Abs(score.HomeGoals - score.AwayGoals) > 1 ||
                    w.HomeGroundOn(w.Clubs[a],game.Date) is not { } x || w.HomeGroundOn(w.Clubs[b],game.Date) is not { } y ||
                    w.Venues[x].CityId != w.Venues[y].CityId) continue;
            }
            var visit = w.MatchdayPlans.Find(p => p.FixtureId == game.Id && p.OrganizationId == owner &&
                p.Cancellation == null && p.Outcome is { Attendees.Count: >0 })?.Outcome;
            if (visit == null) continue;
            var result = w.History.Find(h => h.Type == "FixtureResult" && h.RestrictedTo == null && h.Date == game.Date &&
                h.RelatedEntityIds.SequenceEqual([game.Id.Value, game.HomeClubId.Value, game.AwayClubId.Value]));
            if (result != null) return new(game.Id, result.Id, visit.HistoryId, exchange);
        }
        return null;
    }

    public Guid[] References() => [Fixture.Value, Result.Value, Visit.Value,
        ..Exchange is { } deal ? new[]{deal.Value} : Array.Empty<Guid>()];
}

public sealed record StandDebate(OrganizationId Owner, OrganizationId Other, EventId Meeting,
    IReadOnlyList<DebateEntry> Entries)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public RivalColumn? Column { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public CupRuling? Ruling { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public DeskReturn? ReturnDesk { get; init; }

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

    public static bool Reporter(WorldState w,CharacterId id,ClubId? club=null) => w.Characters.TryGetValue(id,out var c) &&
        c.ClubAffinity==(club ?? DepotPlacement.Club) && c.Provenance is DataProvenance.Fictional or DataProvenance.Simulated;

    public (StandReply Reply,CharacterId[] Witnesses) Reports(WorldState w,FixtureId game)
    {
        var ids=new List<CharacterId>();
        var commission=Entries.FirstOrDefault(e=>e.Reply==StandReply.Accept && e.Match==game && e.NamedOnly);
        int represented=0;
        foreach (var side in new[]{Owner,Other})
        {
            var plan=w.MatchdayPlans.FirstOrDefault(p=>p.OrganizationId==side && p.FixtureId==game &&
                p.Cancellation==null && p.Outcome!=null);
            if (plan?.Outcome is not { } actual) continue;
            var present=actual.Attendees.Where(id=>(commission==null || commission.People.Contains(id)) &&
                Reporter(w,id,w.Organizations[side].ClubId)).Except(ids).ToArray();
            if (present.Length>0) represented++;
            ids.AddRange(present);
        }
        return (represented switch {2=>StandReply.JointReport,1=>StandReply.SingleReport,_=>StandReply.EmptyReport},ids.ToArray());
    }
}

public sealed partial class WorldState
{
    public StandDebate? CupHold(OrganizationId guest) =>
        StandDebates.FindLast(d=>d.Other==guest && d.Ruling?.Active(CurrentDate)==true);
    public StandDebate? DueAsVisitor(OrganizationId guest,DateOnly day) =>
        StandDebates.Find(d=>d.Other==guest && d.Latest() is {Reply:StandReply.Sport} entry && entry.Due==day);

    public List<StandDebate> StandDebates { get; } = new();
    public StandDebate? ProgrammeBetween(OrganizationId owner,OrganizationId peer) =>
        StandDebates.LastOrDefault(d=>d.Owner==owner && d.Other==peer || d.Owner==peer && d.Other==owner);
}

/// <summary>One guest organization accepted two incompatible paid rosters.
/// Only new entries in the supporters' cup are affected. Ordinary absence
/// never establishes a case. The separate booking stays in the guest ledger.</summary>
public sealed record CupRuling(DateOnly On, CommunityEventId Conflict, EventId Notice, CupReturn? Return = null)
{
    public const string Issued = "CupEntrySuspended";
    public const string Restored = "CupEntryRestored";
    public const string Elapsed = "CupEntryElapsed";
    public const string CalendarReason = "New cup entries are on hold. See the other group's dossier for review and expiry.";
    public DateOnly ReviewOn() => On.AddDays(14);
    public DateOnly Ends() => On.AddDays(28);
    public bool Active(DateOnly day) => day >= On && day < (Return?.On ?? Ends());
    public string Caption() => FormattableString.Invariant($"Guest cup registration · {On:yyyy-MM-dd} · review {ReviewOn():yyyy-MM-dd} · ends {Ends():yyyy-MM-dd}");
    public static CommunityEvent? Clash(WorldState w,StandDebate d)
    {
        if (d.Latest() is not {Reply:StandReply.ShortSide} loss || d.Entries.Count<2 ||
            d.Entries[^2] is not {Reply:StandReply.Sport} signed ||
            signed.People.Skip(2).Any(loss.People.Contains)) return null;
        var second=w.CommunityEvents.Find(e=>e.OrganizationId==d.Other && e.EventDate==loss.On && e.ScheduledOn>=signed.On);
        if (second==null || second.Outcome==null) return null;
        if (second.ScheduledOn==signed.On && w.History.FindIndex(h=>h.Id==second.SchedulingHistoryId) <=
            w.History.FindIndex(h=>h.Id==signed.Record)) return null;
        return second;
    }

    public static Guid[] Sources(StandDebate d,CommunityEventId conflict) =>
        [d.Owner.Value,d.Other.Value,d.Latest().Record.Value,d.Entries[^2].Record.Value,conflict.Value];

    public bool Service(StandDebate d,CommunityEvent e,DateOnly at) =>
        e.OrganizationId==d.Other && e.Kind is CommunityEventKind.Charity or CommunityEventKind.Culture &&
        e.ScheduledOn>=On && e.EventDate>On && e.EventDate<=at &&
        e.Outcome is {Result:CommunityEventResult.Completed} work && d.Entries[^2].People.Skip(2).Any(work.Participants.Contains);
}

public sealed record CupEvidence(EventId Meeting,CommunityEventId Shift);
public sealed record CupReturn(DateOnly On,EventId Record,CupEvidence? Evidence)
{
    public string Kind() => Evidence==null ? CupRuling.Elapsed : CupRuling.Restored;
    public string Caption() => FormattableString.Invariant($"Cup register · {Kind()} · {On:yyyy-MM-dd}");
    public Guid[] Sources(StandDebate d) => [d.Other.Value,d.Owner.Value,d.Ruling!.Notice.Value,
        ..Evidence is { } e ? new[]{e.Meeting.Value,e.Shift.Value} : Array.Empty<Guid>()];
}

// A returning audience follows the first public result posted after the
// meeting. A later delivery in the same discipline can repair a
// missed date. Private minutes, a volunteer's identity and injuries play no part.
public sealed record MeetingResponse(EventId Earlier,EventId First,EventId? Repair,CommunityEventKind Kind,
    DateOnly On,bool Delivered)
{
    public const string Marker=" The visitors reviewed the public programme.";
    public int ReliabilityChange()=>Repair!=null ? 1 : Delivered ? 2 : -2;

    public static MeetingResponse? Read(WorldState w,OrganizationId host,OrganizationId guest,DateOnly date,int before)
    {
        if(before<=0 || host==guest || w.CommunityEvents.Count==0) return null;
        var earlier=w.History.FindLastIndex(before-1,h=>h.Type=="OpenMeetingHeld" && h.RelatedEntityIds.Count==3 &&
            h.RelatedEntityIds.Take(2).Contains(host.Value) && h.RelatedEntityIds.Take(2).Contains(guest.Value));
        if(earlier<0) return null;
        var met=w.History[earlier];
        if(date.DayNumber-met.Date.DayNumber is <14 or >90 ||
            !(StandDebate.MeetingProof(w,met,host,guest) || StandDebate.MeetingProof(w,met,guest,host))) return null;

        int At(EventId id)=>w.History.FindIndex(earlier+1,before-earlier-1,h=>h.Id==id && h.RestrictedTo==null);
        bool Posted(CommunityEvent e)=>e.OrganizationId==host && e.EventDate>=met.Date &&
            e.EventDate<=date && e.Outcome!=null && At(e.Outcome.HistoryId)>=0;
        var dates=w.CommunityEvents.Where(Posted).OrderBy(e=>e.EventDate).ThenBy(e=>e.Id.Value).ToList();
        if(dates.Count==0) return null;
        var first=dates[0];
        var result=first.Outcome!;
        var delivered=result.Result==CommunityEventResult.Completed;
        var retry=delivered ? null : dates.Find(e=>e.Kind==first.Kind && e.EventDate>first.EventDate &&
            At(e.Outcome!.HistoryId)>At(result.HistoryId) && e.Outcome!.Result==CommunityEventResult.Completed);
        return new(met.Id,result.HistoryId,retry?.Outcome?.HistoryId,first.Kind,first.EventDate,delivered);
    }
}
