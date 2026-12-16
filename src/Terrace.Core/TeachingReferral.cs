using System.Security.Cryptography;
using System.Text;

namespace Terrace.Core;

/// <summary>A private introduction. The newcomer has not attended, joined or learned anything yet.</summary>
public sealed record TeachingReferral(DateOnly On,CharacterId Mentor,OrganizationId Group,CharacterId Sender,
    CharacterId Learner,EventId Intake,EventId Home,EventId Example,ContributionKind Topic)
{
    public const string Offered = "TeachingReferral";
    public const string Passed = "TeachingReferralDeclined";
    public const string Taken = "TeachingReferralAnswered";
    public const int Days = 28;
    public const int MinimumGap = 548;
    public const int AfterRefusal = 913;
    public DateOnly Until => DateOnly.FromDayNumber(Math.Min(DateOnly.MaxValue.DayNumber,On.DayNumber + Days - 1));
    public Guid[] References => [Mentor.Value,Group.Value,Sender.Value,Learner.Value,Intake.Value,Home.Value,Example.Value];

    // These private letters must not consume any draws from the match simulation.
    public EventId Identity(string action,DateOnly date)
    {
        var proof = string.Join("/",References.Select(id => id.ToString("N")));
        var value = FormattableString.Invariant($"terrace/teaching/v1/{proof}/{Topic}/{On.DayNumber}/{action}/{date.DayNumber}");
        return new(new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(value)).AsSpan(0,16)));
    }

    public HistoricalEvent Letter() => new(Identity(Offered,On),On,Offered,Topic.ToString(),References)
        { RestrictedTo = [], Provenance = DataProvenance.Simulated };

    public HistoricalEvent Answer(DateOnly date,EventId? lesson)
    {
        string action = lesson == null ? Passed : Taken;
        Guid[] links = [Mentor.Value,Identity(Offered,On).Value,.. lesson is { } taken ? new[] { taken.Value } : []];
        return new(Identity(action,date),date,action,Topic.ToString(),links)
            { RestrictedTo = [], Provenance = DataProvenance.Simulated };
    }

    public static TeachingReferral Read(HistoricalEvent letter)
    {
        var ids = letter.RelatedEntityIds.ToArray();
        if (letter.Type != Offered || ids.Length != 7 || !Enum.TryParse<ContributionKind>(letter.Description,out var kind) ||
            !Enum.IsDefined(kind) || kind.ToString() != letter.Description)
            throw new InvalidDataException("A teaching letter needs an actual project, learner and recommender.");
        return new(letter.Date,new(ids[0]),new(ids[1]),new(ids[2]),new(ids[3]),new(ids[4]),new(ids[5]),new(ids[6]),kind);
    }
}
