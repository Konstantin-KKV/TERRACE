using System.Security.Cryptography;
using System.Text;

namespace Terrace.Core;

/// <summary>A former pupil has taken office and returned twice with their teacher
/// to the ground of a real lesson. The group can credit both only with consent.</summary>
public sealed record ArchiveReturn(CharacterId Teacher,CharacterId Pupil,OrganizationId Group,EventId Lesson,
    EventId Appointment,PassportStamp Original,PassportStamp First,PassportStamp Second)
{
    public const string Asked = "ArchiveReturnRequested";
    public const string Passed = "ArchiveReturnDeclined";
    public const string Signed = "ArchiveReturnSigned";
    public const int Window = 28;
    public DateOnly On => Second.Date.AddDays(1);
    public DateOnly Until => DateOnly.FromDayNumber(Math.Min(DateOnly.MaxValue.DayNumber,On.DayNumber + Window - 1));
    public PassportKeepsakeKind Kind => Second.Venue == MatchdayVenue.Away
        ? PassportKeepsakeKind.TravelNotes : PassportKeepsakeKind.MatchMemory;
    public Guid[] References => [Teacher.Value,Pupil.Value,Group.Value,Lesson.Value,Appointment.Value,
        First.HistoryId.Value,Second.HistoryId.Value];

    // Neither mail nor a refusal changes the sequence used by football and NPCs.
    public HistoricalEvent Entry(string type,DateOnly date)
    {
        var proof = string.Join("/",References.Select(id => id.ToString("N")));
        var value = FormattableString.Invariant($"terrace/archive-return/v1/{proof}/{type}/{date.DayNumber}");
        var key = new EventId(new(SHA256.HashData(Encoding.UTF8.GetBytes(value)).AsSpan(0,16)));
        var text = type == Signed ? FormattableString.Invariant(
            $"A teacher and former pupil co-signed the group record for {Original.Ground}. First visit in the lesson {Original.Date:yyyy-MM-dd}. Joint returns {First.Date:yyyy-MM-dd} and {Second.Date:yyyy-MM-dd}.")
            : type == Asked ? "A former pupil asked to record two shared returns." : "The invitation was declined.";
        return new(key,date,type,text,References) { RestrictedTo = type == Signed ? [Group] : [] };
    }

    public bool SameTenure(WorldState world,EventId? through = null)
    {
        foreach (var h in world.History.SkipWhile(h => h.Id != Appointment).Skip(1))
        {
            if (h.Id == through) break;
            if (h.Type is "LeadershipSuccession" or "LeadershipVacated" or OrganizationLifecycle.DissolvedHistoryType &&
                h.RelatedEntityIds.Contains(Group.Value)) return false;
        }
        return true;
    }

    /// <summary>Use dated records, never today's leadership to reconstruct a completed chapter.</summary>
    public static ArchiveReturn? At(WorldState world,OrganizationId group,DateOnly day)
    {
        if (world.Career is not { } career || day == DateOnly.MinValue) return null;
        var teacher = career.CharacterId;
        var tenure = world.History.FindLast(h => h.Date < day && h.Type is "LeadershipSuccession" or
            "LeadershipVacated" or OrganizationLifecycle.DissolvedHistoryType && h.RelatedEntityIds.Contains(group.Value));
        if (tenure?.Type != "LeadershipSuccession" || tenure.RelatedEntityIds.ToArray() is not [var person,var owner] ||
            owner != group.Value || person == teacher.Value) return null;
        var pupil = new CharacterId(person);
        var story = world.History.FindLast(h => h.Type == PersonalCareer.StoryHistory && h.Date < tenure.Date &&
            h.RelatedEntityIds.Take(3).SequenceEqual([teacher.Value,person,owner]));
        if (story?.RelatedEntityIds.ToArray() is not [_,_,_,var game,_,var initial,_,_]) return null;
        var stamps = world.PassportStamps.Where(s => s.CharacterId == teacher && s.OrganizationId == group && s.PlanId != null);
        var original = stamps.FirstOrDefault(s => s.FixtureId.Value == game && s.HistoryId.Value == initial);
        if (original == null || world.Fixtures.FirstOrDefault(f => f.Id == original.FixtureId) is not { } match ||
            world.GroundIdOf(match) is not { } venue) return null;
        var visits = stamps.Where(s => s.Date > tenure.Date && s.Date < day && s.Venue == original.Venue)
            .ToDictionary(s => s.PlanId!.Value);
        if (visits.Count < 2 || !visits.Values.Any(s => s.Date.DayNumber == day.DayNumber-1)) return null;
        var games = world.Fixtures.Where(f => world.GroundIdOf(f) == venue && f.Result != null).Select(f => f.Id).ToHashSet();
        var shared = world.MatchdayPlans.Where(p => p.OrganizationId == group && p.Cancellation == null && p.Cost > 0 &&
            games.Contains(p.FixtureId) && p.Outcome is { } result && result.Attendees.Contains(teacher) &&
            result.Attendees.Contains(pupil) && visits.TryGetValue(p.Id,out var stamp) &&
            stamp.HistoryId == result.HistoryId && stamp.FixtureId == p.FixtureId && stamp.Date == result.ResolvedOn)
            .Select(p => visits[p.Id]).OrderBy(s => s.Date).Take(3).ToArray();
        if (shared is not [var first,var second] || first.Date >= second.Date ||
            second.Date.DayNumber != day.DayNumber-1) return null;
        return new(teacher,pupil,group,story.Id,tenure.Id,original,first,second);
    }
}
