using System.Security.Cryptography;

namespace Terrace.Core;

public enum PracticeReply { Compare, Independent, LearnerLeads }

/// <summary>One private exchange between the first paid day and the second.
/// The second day's skill stays governed solely by IndependentRole.</summary>
public sealed record PracticeConversation(IndependentRole Role,MatchdayPlanId First,EventId Attendance,
    DateOnly On,bool Both)
{
    public const string Evidence="ApprenticeDebrief";

    public static PracticeConversation? At(WorldState world,IndependentRole role,DateOnly day)
    {
        if (day>role.End) return null;
        var days=role.Practice(world);
        if (days.Length==0 || days[0].Outcome is not { } seen || day<=seen.ResolvedOn ||
            days.Length>1 && days[1].Outcome!.ResolvedOn<=day) return null;
        return new(role,days[0].Id,seen.HistoryId,day,seen.Attendees.Contains(role.Mentor));
    }

    public PracticeReply Answer(bool floor) => floor ? PracticeReply.LearnerLeads :
        Both ? PracticeReply.Compare : PracticeReply.Independent;

    public HistoricalEvent Entry(bool floor)
    {
        var reply=Answer(floor);
        var key=FormattableString.Invariant($"apprentice-debrief/{Role.Admission.Value:N}/{Attendance.Value:N}/{On.DayNumber}/{(int)reply}");
        var hash=SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key));
        return new(new EventId(new Guid(hash.AsSpan(0,16))),On,Evidence,reply.ToString(),
            [Role.Group.Value,Role.Learner.Value,Role.Mentor.Value,Role.Admission.Value,Role.Receipt().Id.Value,
                First.Value,Attendance.Value]) { RestrictedTo=[Role.Group], Provenance=DataProvenance.Simulated };
    }

    public static HistoricalEvent? Filed(WorldState world,IndependentRole role) =>
        world.History.FirstOrDefault(e=>e.Type==Evidence && e.RelatedEntityIds.ElementAtOrDefault(3)==role.Admission.Value);
}
