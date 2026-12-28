namespace Terrace.Core;

/// <summary>A group can bring the work of two seasons to one home price hearing.
/// Both distributions and the earlier vote are existing, dated records.</summary>
public sealed record PricePartnership(EventId PriorReply, EventId FirstDrive, EventId Renewal,
    CharacterId Witness, EventId? Transfer)
{
    public static PricePartnership? Read(WorldState w, OrganizationId owner, Fixture fixture, DateOnly day)
    {
        if (w.CommunityEvents.Count < 2 ||
            w.Seasons.FirstOrDefault(s => s.FixtureIds.Contains(fixture.Id)) is not { } season)
            return null;

        var club = fixture.HomeClubId;
        var last = w.Seasons.Where(s => s.CompetitionId == season.CompetitionId &&
                s.Participants.Contains(club) && s.CompletedOn < day)
            .OrderByDescending(s => s.CompletedOn).FirstOrDefault();
        if (last?.CompletedOn is not { } cutoff) return null;
        var transfer = w.ClubTransitions.Where(t => t.ClubId == club && t.TransferOn <= day && t.TransferId != null)
            .OrderByDescending(t => t.TransferOn).FirstOrDefault();

        var drives = w.CommunityEvents.Where(e => e.OrganizationId == owner &&
                e.Kind == CommunityEventKind.Charity && e.Cost > 0 && e.EventDate < day &&
                e.Outcome is { Result: CommunityEventResult.Completed, Impact: > 0 })
            .OrderByDescending(e => e.EventDate).ThenBy(e => e.Id.Value).ToArray();
        var renewals = drives.Where(e => e.EventDate > cutoff &&
            day.DayNumber - e.EventDate.DayNumber <= TicketMeeting.MemoryDays &&
            (transfer == null || e.EventDate >= transfer.TransferOn)).ToArray();
        if (renewals.Length == 0) return null;

        // A later booking need not come after the earlier one in the saved plan list.
        // Match by season and occurrence, never by list position or today's roster.
        foreach (var plan in w.MatchdayPlans.Where(p => p.OrganizationId == owner &&
                     p.AdmissionVote is { Mandate: true, Reply: not null } &&
                     p.Outcome is { Attendance: > 0 } && last.FixtureIds.Contains(p.FixtureId))
                 .OrderByDescending(p => p.Outcome!.ResolvedOn).ThenBy(p => p.Id.Value))
        {
            var paid = plan.Outcome!;
            var ballot = plan.AdmissionVote!;
            foreach (var prior in drives.Where(e => e.EventDate <= cutoff &&
                         Math.Abs(e.EventDate.DayNumber - paid.ResolvedOn.DayNumber) <= TicketMeeting.MemoryDays))
            foreach (var renewed in renewals)
            {
                if (renewed.EventDate.DayNumber - prior.EventDate.DayNumber < 28) continue;
                foreach (var v in ballot.Ballot.Where(v => v.Supports).OrderBy(v => v.Person.Value))
                {
                    if (!paid.Attendees.Contains(v.Person) || !prior.Outcome!.Participants.Contains(v.Person) ||
                        !renewed.Outcome!.Participants.Contains(v.Person)) continue;
                    var match = w.Fixtures.First(f => f.Id == plan.FixtureId);
                    return new(ballot.Evidence(plan, match, true).Id, prior.Outcome.HistoryId,
                        renewed.Outcome.HistoryId, v.Person, transfer?.TransferId);
                }
            }
        }
        return null;
    }
}
