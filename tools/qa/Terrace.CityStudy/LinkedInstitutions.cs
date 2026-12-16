using System.IO.Compression;
using System.Text.Json;
using Terrace.Application;
using Terrace.Core;

// Read only the institution fields of previously validated synthetic July checkpoints.
// First input is year one. Changes are relative to that year, not to the immediately preceding file.
internal static class LinkedInstitutions
{
    private sealed record Summary(DateOnly CurrentDate, int RandomSeed, List<Club> Clubs,
        List<Group> Organizations, List<Decision> TriggeredEvents, List<Season> Seasons,
        List<ClubTransition>? ClubTransitions, List<Relation> OrganizationRelationships);
    private sealed record Group(Guid Id, Guid ClubId, Guid? LeaderId, GovernanceKind Governance, int LeadershipConfidence);
    private sealed record Club(Guid Id);
    private sealed record Decision(string DefinitionId, Guid OrganizationId, DateOnly TriggeredOn, DateOnly? ResolvedOn, string? SelectedChoiceId);
    private sealed record Season(Guid Id, Guid CompetitionId, List<Guid> ParticipantClubIds, DateOnly? CompletedOn);
    private sealed record Relation(Guid From, Guid To, DateOnly? LastChangedOn);

    public static void Read(IEnumerable<string> paths)
    {
        var registered = CircuitStarts.LinkedOptions().Select(o => o.Group.Value).ToHashSet();
        Dictionary<Guid, Group>? reference = null;
        HashSet<Guid>? clubs = null;
        int? seed = null;
        int previous = 0;
        Console.WriteLine("seed,season,clubs,linked_clubs,groups,single,council,democratic,leader_diff_y1,governance_diff_y1,confidence_below_50,completed_seasons,active_competitions,linked_decisions_y,distinct_rules_y,chosen_y,other_rules_y,dated_edges_y,club_transitions,transfers,hearings,boycotts");
        foreach (var path in paths)
        {
            using var stream = File.OpenRead(path);
            using var gz = new GZipStream(stream, CompressionMode.Decompress);
            var shot = JsonSerializer.Deserialize<Summary>(gz) ?? throw new InvalidDataException("Empty checkpoint.");
            var day = shot.CurrentDate;
            int year = day.Year - 2026;
            seed ??= shot.RandomSeed;
            if (seed != shot.RandomSeed || day.Month != 7 || day.Day != 1 || previous >= year || (previous == 0 && year != 1))
                throw new InvalidDataException("Use one seed and ordered July checkpoints starting at year 1.");
            previous = year;
            var groups = shot.Organizations.Where(g => registered.Contains(g.Id)).ToDictionary(g => g.Id);
            var roster = groups.Values;
            reference ??= groups;
            clubs ??= shot.Clubs.Select(c => c.Id).ToHashSet();
            if (shot.Clubs.Count != clubs.Count || !clubs.SetEquals(shot.Clubs.Select(c => c.Id)) ||
                !registered.SetEquals(groups.Keys) || roster.Any(g => !clubs.Contains(g.ClubId) ||
                    reference[g.Id].ClubId != g.ClubId || !Enum.IsDefined(g.Governance)) ||
                shot.Seasons.Any(s => !s.ParticipantClubIds.All(clubs.Contains)))
                throw new InvalidDataException("Missing club, registration or governance identifier.");
            bool Current(DateOnly? d) => d > day.AddYears(-1) && d <= day;
            var events = shot.TriggeredEvents.Where(e => registered.Contains(e.OrganizationId) && Current(e.TriggeredOn)).ToList();
            var policies = shot.ClubTransitions ?? [];
            var linked = roster.Select(g => g.ClubId).ToHashSet();
            var seasons = shot.Seasons.Where(s => s.ParticipantClubIds.Any(linked.Contains)).ToList();
            Console.WriteLine(string.Join(",",seed,year,clubs.Count,linked.Count,roster.Count,
                roster.Count(g => g.Governance == GovernanceKind.SingleLeader),
                roster.Count(g => g.Governance == GovernanceKind.CollectiveCouncil),
                roster.Count(g => g.Governance == GovernanceKind.Democratic),
                roster.Count(g => g.LeaderId != reference[g.Id].LeaderId),
                roster.Count(g => g.Governance != reference[g.Id].Governance),
                roster.Count(g => g.LeadershipConfidence < 50),
                seasons.Count(s => s.CompletedOn != null),
                seasons.Where(s => s.CompletedOn == null).Select(s => s.CompetitionId).Distinct().Count(),
                events.Count,events.Select(e => e.DefinitionId).Distinct().Count(),
                events.Count(e => e.ResolvedOn != null && e.SelectedChoiceId != null),
                events.Count(e => e.DefinitionId is not ("dues-review" or "fixture-reflection")),
                shot.OrganizationRelationships.Count(e => registered.Contains(e.From) && registered.Contains(e.To) && Current(e.LastChangedOn)),
                policies.Count,policies.Count(p => p.TransferId != null),
                policies.Sum(p => p.AccessReviews?.Count ?? 0),policies.Sum(p => p.Boycotts.Count)));
        }
    }
}
