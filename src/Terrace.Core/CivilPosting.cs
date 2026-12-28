using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum CivilJob { ParcelCounter, LibraryDesk, SportsHall, CommunityDesk, ArchiveRoom, CopyDesk }

/// <summary>Four weeks of temporary cover on the existing part-time contract.
/// The first shift is next Monday. Leaving that contract ends this assignment.</summary>
public sealed record CivilPosting(CivilJob Job,DateOnly Signed,EventId Contract)
{
    public const string Evidence="CivilianPostAccepted";
    public const int Days=28;

    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public InterestPair? Work { get; init; }

    // A real handover lets the temporary community desk combine its two
    // extra hours on Wednesday. The usual pattern stays available as well.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public EventId? CoverProof { get; init; }

    public EventId? RotaReference(WorldState world)
    {
        if(Job!=CivilJob.CommunityDesk || Work==null || world.Career==null) return null;
        return world.StandBreaks.Select(d=>d.Cover).OfType<ReliefShift>()
            .Where(s=>s.Helper==world.Career.CharacterId && Signed.DayNumber-s.Day.DayNumber is >0 and <=Days &&
                (Work.First.Source==s.Activity || Work.Latest.Source==s.Activity))
            .OrderByDescending(s=>s.Day).FirstOrDefault()?.Proof;
    }

    public static CareerAim? EvidenceFor(CivilJob job)=>job switch
    {
        CivilJob.SportsHall=>CareerAim.LocalSport,
        CivilJob.CommunityDesk=>CareerAim.Community,
        CivilJob.ArchiveRoom=>CareerAim.Collecting,
        CivilJob.CopyDesk=>CareerAim.Press,
        _=>null
    };

    // The personnel desk sees completed examples, never drafts or future reservations.
    // The last signed pair cannot be used to renew the same assignment indefinitely.
    public static InterestPair? Qualify(CivilJob job,DateOnly day,IEnumerable<InterestExample> examples,
        IEnumerable<CivilPosting> prior)
    {
        if(EvidenceFor(job) is not { } field) return null;
        var used=prior.Where(p=>p.Job==job && p.Signed<day && p.Work!=null)
            .SelectMany(p=>new[]{p.Work!.First.Source,p.Work.Latest.Source}).ToHashSet();
        return PersonalCareer.PairFor(field,day,examples.Where(e=>!used.Contains(e.Source)),[]);
    }
    [JsonIgnore] public DateOnly First=>PersonalCareer.NextPayDay(Signed);
    [JsonIgnore] public DateOnly End=>First.AddDays(Days);
    public bool Covers(DateOnly day)=>day>=First && day<End;
    public int ExtraHours(DateOnly day) => !Covers(day) ? 0 : (Job,day.DayOfWeek) switch
    {
        (CivilJob.ParcelCounter,DayOfWeek.Wednesday or DayOfWeek.Friday)=>2,
        (CivilJob.LibraryDesk,DayOfWeek.Wednesday)=>-2,
        (CivilJob.LibraryDesk,DayOfWeek.Friday)=>-1,
        (CivilJob.SportsHall,DayOfWeek.Wednesday)=>2,
        (CivilJob.SportsHall,DayOfWeek.Friday)=>-1,
        (CivilJob.CommunityDesk,DayOfWeek.Wednesday) when CoverProof!=null=>2,
        (CivilJob.CommunityDesk,DayOfWeek.Friday) when CoverProof!=null=>0,
        (CivilJob.CommunityDesk,DayOfWeek.Wednesday or DayOfWeek.Friday)=>1,
        (CivilJob.ArchiveRoom,DayOfWeek.Wednesday)=>-1,
        (CivilJob.ArchiveRoom,DayOfWeek.Friday)=>2,
        (CivilJob.CopyDesk,DayOfWeek.Wednesday)=>1,
        (CivilJob.CopyDesk,DayOfWeek.Friday)=>2,
        _=>0
    };
    public HistoricalEvent Entry(PersonalCareer career)
    {
        var bytes=JsonSerializer.SerializeToUtf8Bytes(this);
        var hash=SHA256.HashData([..career.StartedId.Value.ToByteArray(),..bytes]);
        return new(new EventId(new Guid(hash.AsSpan(0,16))),Signed,Evidence,Job.ToString(),
            Work==null ? [career.CharacterId.Value,Contract.Value] :
                [career.CharacterId.Value,Contract.Value,Work.First.Source.Value,Work.Latest.Source.Value,
                    ..CoverProof is {} receipt ? new[]{receipt.Value} : Array.Empty<Guid>()])
            {RestrictedTo=[],Provenance=DataProvenance.Simulated};
    }
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<CivilPosting>? Postings { get; set; }

    public CivilPosting? PostingOn(DateOnly date)
    {
        if(Postings is not {Count:>0} posts) return null;
        int lo=0,hi=posts.Count;
        while(lo<hi)
        {
            int mid=lo+(hi-lo)/2;
            if(posts[mid].Signed>date) hi=mid;
            else lo=mid+1;
        }
        if(lo==0) return null;
        var post=posts[lo-1];
        return date<PostingEnd(post) && EmploymentOn(date)==PersonalEmployment.PartTime &&
            ContractOn(date)==post.Contract ? post:null;
    }

    public int CivilHours(DateOnly date)=>PostingOn(date)?.ExtraHours(date) ?? 0;
}
