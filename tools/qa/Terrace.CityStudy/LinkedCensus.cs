using System.IO.Compression;
using System.Text.Json;
using Terrace.Application;
using Terrace.Core;

// Diagnostic over the synthetic --linked output, after the generator's full store validation.
// Stream past long archives and memories. No live slot, game RNG or write is involved.
internal static class LinkedCensus
{
    private sealed record Summary(DateOnly CurrentDate, int RandomSeed, List<Group> Organizations,
        List<Person> Characters, List<Plan> MatchdayPlans);
    private sealed record Group(Guid Id, decimal Cash, Guid? LeaderId, Dictionary<Guid,MembershipStatus> Members);
    private sealed record Person(Guid Id, DateOnly BirthDate);
    private sealed record Plan(Guid OrganizationId, Attendance? Outcome);
    private sealed record Attendance(DateOnly ResolvedOn, List<Guid> AttendeeIds);

    public static void Read(IEnumerable<string> paths)
    {
        var options = CircuitStarts.LinkedOptions();
        var registered = options.Select(o=>o.Group.Value).ToHashSet();
        var first = options.First(o=>o.City.Name=="Niš").Group.Value;
        var second = options.First(o=>o.City.Name=="Dresden").Group.Value;
        Console.WriteLine("seed,season,registered,candidates,inactive,roster,roster_75,roster_100,leaders,leaders_75,leaders_100,distinct_attendees,attendees_75,attendees_100,oldest_attendee,oldest_leader,without_attendance,observer_no_attendance,low_cash,median_cash,high_cash");
        foreach (var path in paths)
        {
            using var stream = File.OpenRead(path);
            using var gz = new GZipStream(stream,CompressionMode.Decompress);
            var shot = JsonSerializer.Deserialize<Summary>(gz) ?? throw new InvalidDataException("Empty input.");
            var day = shot.CurrentDate;
            var ages = shot.Characters.ToDictionary(p=>p.Id,p=>day.Year-p.BirthDate.Year-
                ((day.Month,day.Day).CompareTo((p.BirthDate.Month,p.BirthDate.Day))<0 ? 1 : 0));
            var groups = shot.Organizations.Where(g=>registered.Contains(g.Id)).ToList();
            if (groups.Count!=registered.Count || day.Month!=7 || day.Day!=1)
                throw new InvalidDataException("Expected a complete --linked July snapshot.");
            var members = groups.SelectMany(g=>g.Members.Where(m=>WorldState.IsCurrentMember(m.Value))).ToList();
            var active = members.Where(m=>m.Value is not (MembershipStatus.Candidate or MembershipStatus.InactiveMember))
                .Select(m=>m.Key).Distinct().ToList();
            var leaders = groups.Where(g=>g.LeaderId!=null).Select(g=>g.LeaderId!.Value).ToList();
            var attended = shot.MatchdayPlans.Where(p=>registered.Contains(p.OrganizationId) &&
                p.Outcome!=null && p.Outcome.ResolvedOn>day.AddYears(-1) && p.Outcome.ResolvedOn<=day).ToList();
            var visitors = attended.SelectMany(p=>p.Outcome!.AttendeeIds).Distinct().ToList();
            int Oldest(List<Guid> list) => list.Select(i=>ages[i]).DefaultIfEmpty().Max();
            string Ages(List<Guid> list) => $"{list.Count},{list.Count(i=>ages[i]>=75)},{list.Count(i=>ages[i]>=100)}";
            var represented = attended.Where(p=>p.Outcome!.AttendeeIds.Count>0).Select(p=>p.OrganizationId).ToHashSet();
            // The observer switches *after* the season, before the snapshot is written.
            int dormant = registered.Count - represented.Count;
            int noPlayer = represented.Contains((day.Year-2026)%2==1 ? first : second) ? 0 : 1;
            var cash = groups.Select(g=>g.Cash).Order().ToArray();
            string Quantile(int i) => cash[i].ToString("0.00",System.Globalization.CultureInfo.InvariantCulture);
            Console.WriteLine(string.Join(",",shot.RandomSeed,day.Year-2026,members.Select(m=>m.Key).Distinct().Count(),
                members.Count(m=>m.Value==MembershipStatus.Candidate),members.Count(m=>m.Value==MembershipStatus.InactiveMember),
                Ages(active),Ages(leaders),Ages(visitors),Oldest(visitors),Oldest(leaders),dormant,noPlayer,Quantile(0),Quantile(cash.Length/2),Quantile(cash.Length-1)));
        }
    }
}
