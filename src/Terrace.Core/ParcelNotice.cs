using System.Security.Cryptography;
using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>Loss of paid extra shifts on the depot route. Ordinary part-time
/// employment continues. A public announcement has a separate private receipt.</summary>
public sealed record ParcelNotice(EventId Appointment,EventId Announcement,DateOnly Issued,DateOnly Closed)
{
    public const string Evidence="PrivateParcelReassignment";

    public HistoricalEvent Entry(PersonalCareer career)
    {
        var key=FormattableString.Invariant($"terrace/parcel/{career.StartedId.Value:N}/{Appointment.Value:N}/{Announcement.Value:N}/{Issued.DayNumber}/{Closed.DayNumber}");
        var hash=SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key));
        return new(new EventId(new Guid(hash.AsSpan(0,16))),Issued,Evidence,"Part-time rota without parcel shifts",
            [career.CharacterId.Value,Appointment.Value,Announcement.Value])
            {RestrictedTo=[],Provenance=DataProvenance.Simulated};
    }

    public static bool Affected(CivilPosting post,EconomicCrisis crisis) =>
        post.Job==CivilJob.ParcelCounter && post.First.AddDays(2)<crisis.RecoversOn &&
        post.End.AddDays(-3)>=crisis.StartsOn;
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ParcelNotice? ParcelLoss {get;set;}

    public DateOnly PostingEnd(CivilPosting post) =>
        ParcelLoss is { } notice && post.Job==CivilJob.ParcelCounter &&
        post.Signed<=notice.Issued && post.End>notice.Closed &&
        notice.Appointment==post.Entry(this).Id ? notice.Closed : post.End;
}
