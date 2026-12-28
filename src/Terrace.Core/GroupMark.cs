using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terrace.Core;

public sealed record MarkVote(CharacterId Voter, int Weight, bool Backs);

/// <summary>One private decision on a two-ink identity for an existing group's own
/// printed work. Rejected proposals remain in the chain without spending a version.</summary>
public sealed record GroupMark(OrganizationId Owner, StandDesignId Design, int Revision, EventId Edition,
    string Name, DesignColour Field, DesignColour Ink, DateOnly On, int Version, EventId? Previous,
    GovernanceKind Rule, int Required, IReadOnlyList<MarkVote> Votes, Guid Seal)
{
    // A supporters' club edition and the organization's own mark have
    // independent ballots. The original, absent field keeps pre-290 seals stable.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ClubPrintSource? ClubPrint {get;init;}
    public const string Evidence = "GroupMarkDecision";
    public const int NameLimit = 28;
    private const string Declaration = "Original work · local campaign only";
    [JsonIgnore] public int Support => Votes.Where(v => v.Backs).Sum(v => v.Weight);
    [JsonIgnore] public bool Accepted => Support >= Required;
    [JsonIgnore] public EventId Record => new(Digest(new { Declaration, decision = this }));

    private static Guid Digest(object value) =>
        new(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value)).AsSpan(0,16));

    public HistoricalEvent Entry() => new(Record, On, Evidence,
        FormattableString.Invariant($"{Declaration} · {Name} · v{Version} · {Field}/{Ink} · {Support}/{Required} · {(Accepted ? "approved" : "declined")}"),
        [Owner.Value,Design.Value,Edition.Value,Seal,
         .. ClubPrint is {} club ? new[]{club.Club.Value,club.Home.Value,club.Attendance.Value} : Array.Empty<Guid>(),
         .. Previous is { } p ? new[]{p.Value} : Array.Empty<Guid>()])
        { RestrictedTo = [Owner] };

    public static bool ValidName(WorldState w, OrganizationId owner, string name) =>
        name is { Length: <= NameLimit } && WorkshopEntry.ValidName(name) &&
        w.Organizations.TryGetValue(owner,out var org) && w.Clubs.TryGetValue(org.ClubId,out var club) &&
        !string.Equals(name,club.Name,StringComparison.OrdinalIgnoreCase);

    public static bool Contrasts(DesignColour field, DesignColour ink)
    {
        static bool Light(DesignColour c) => c is DesignColour.White or DesignColour.Yellow or DesignColour.Orange;
        return Light(field) != Light(ink);
    }

    // Only the group's own cut qualifies. Imported mosaics, borrowed symbols and
    // prefabricated stencils cannot be asserted as an original group emblem.
    public static Guid? Source(StandDesign art, StandDesignRevision cut)
    {
        if (art.Provenance != DataProvenance.Simulated || cut.HistoryId.Value == Guid.Empty ||
            art.Revisions.Take(cut.Number).Any(r => r.Layers.Any(l => l.LocalMosaic != null || l.StencilId != null)))
            return null;
        var colours = StandDesignGeometry.Pattern(cut.Rows,cut.Columns,cut.Layers)
            .SelectMany(row => row).Distinct().ToArray();
        if (colours.Length < 2 || colours.Count(c => c != StandDesignGeometry.EmptyCell) > 2) return null;
        return Digest(new { Declaration, art.OwnerId, art.Id, art.Name, art.DesignerId, first = art.Revisions[0].HistoryId, cut });
    }

    // The two dyes may change. The visible emblem is the silhouette of
    // the first ink, with all blank margins removed, including leading rows.
    public static string[] Silhouette(StandDesignRevision cut)
    {
        var grid=StandDesignGeometry.Pattern(cut.Rows,cut.Columns,cut.Layers);
        var lead=grid.SelectMany(row=>row).First(c=>c!=StandDesignGeometry.EmptyCell);
        var points=grid.SelectMany((row,y)=>row.Select((c,x)=>(c,x,y))).Where(v=>v.c==lead).ToArray();
        int left=points.Min(v=>v.x), right=points.Max(v=>v.x);
        return grid.Skip(points.Min(v=>v.y)).Take(points.Max(v=>v.y)-points.Min(v=>v.y)+1)
            .Select(row=>new string(row[left..(right+1)].Select(c=>c==lead?'#':'.').ToArray())).ToArray();
    }

    public IReadOnlyList<string> Pattern(StandDesignRevision cut)
    {
        if (cut.HistoryId != Edition || cut.Number != Revision)
            throw new InvalidOperationException("Choose the approved edition of the group mark.");
        var pattern = StandDesignGeometry.Pattern(cut.Rows,cut.Columns,cut.Layers);
        char lead = pattern.SelectMany(row => row).First(c => c != StandDesignGeometry.EmptyCell);
        return pattern.Select(row => new string(row.Select(c =>
            StandDesignGeometry.Code(c == lead ? Ink : Field)).ToArray())).ToArray();
    }
}

/// A name and mark for this club's supporter editions. A real home receipt
/// establishes the link. Nothing here renames a registered team or alters flags.
public sealed record ClubPrintSource(ClubId Club,FixtureId Home,EventId Attendance);

public sealed partial class WorldState
{
    public ClubPrintSource? ClubSource(OrganizationId owner,DateOnly date)
    {
        if(!Organizations.TryGetValue(owner,out var org) || !Clubs.TryGetValue(org.ClubId,out var club)) return null;
        var eligible=MatchdayPlans.Where(p=>p.OrganizationId==owner && p.Venue==MatchdayVenue.Home &&
            p.Outcome is {Attendees.Count:>0} paid && date.DayNumber-paid.ResolvedOn.DayNumber is >=0 and <365);
        foreach(var plan in eligible.OrderByDescending(p=>p.Outcome!.ResolvedOn).ThenBy(p=>p.FixtureId.Value))
            if(Fixtures.Any(f=>f.Id==plan.FixtureId && f.HomeClubId==club.Id &&
                f.Kind==FootballFixtureKind.Club && f.Result!=null))
                return new(club.Id,plan.FixtureId,plan.Outcome!.HistoryId);
        return null;
    }

    public bool SeparatePrint(OrganizationId owner,StandDesignId design,StandDesignRevision cut,string name,bool club)
    {
        string[]? silhouette=null;
        foreach(var m in GroupMarks.Where(m=>m.Accepted && m.Owner==owner && (m.ClubPrint!=null)!=club))
        {
            if(m.Design==design || string.Equals(m.Name,name,StringComparison.OrdinalIgnoreCase)) return false;
            var earlier=StandDesigns.Single(d=>d.Id==m.Design).Revisions.Single(r=>r.HistoryId==m.Edition);
            if((silhouette??=GroupMark.Silhouette(cut)).SequenceEqual(GroupMark.Silhouette(earlier))) return false;
        }
        return true;
    }

    public List<GroupMark> GroupMarks { get; } = new();
    public GroupMark? LastMark(OrganizationId owner,bool club=false,bool accepted=false) =>
        GroupMarks.LastOrDefault(m=>m.Owner==owner && (m.ClubPrint!=null)==club && (!accepted || m.Accepted));
    public GroupMark? CurrentMark(OrganizationId owner,bool club=false)=>LastMark(owner,club,true);
}
