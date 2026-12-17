using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum CivilJob { ParcelCounter, LibraryDesk }

/// <summary>Four weeks of temporary cover on the existing part-time contract.
/// The first shift is next Monday. Leaving that contract ends this assignment.</summary>
public sealed record CivilPosting(CivilJob Job,DateOnly Signed,EventId Contract)
{
    public const string Evidence="CivilianPostAccepted";
    public const int Days=28;
    [JsonIgnore] public DateOnly First=>PersonalCareer.NextPayDay(Signed);
    [JsonIgnore] public DateOnly End=>First.AddDays(Days);
    public bool Covers(DateOnly day)=>day>=First && day<End;
    public int ExtraHours(DateOnly day) => !Covers(day) ? 0 : (Job,day.DayOfWeek) switch
    {
        (CivilJob.ParcelCounter,DayOfWeek.Wednesday or DayOfWeek.Friday)=>2,
        (CivilJob.LibraryDesk,DayOfWeek.Wednesday)=>-2,
        (CivilJob.LibraryDesk,DayOfWeek.Friday)=>-1,
        _=>0
    };
    public HistoricalEvent Entry(PersonalCareer career)
    {
        var bytes=JsonSerializer.SerializeToUtf8Bytes(this);
        var hash=SHA256.HashData([..career.StartedId.Value.ToByteArray(),..bytes]);
        return new(new EventId(new Guid(hash.AsSpan(0,16))),Signed,Evidence,Job.ToString(),
            [career.CharacterId.Value,Contract.Value])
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
