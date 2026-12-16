namespace Terrace.Core;

public enum ContributionKind { Journey, Edition, Archive }

/// <summary>One piece of the supporter's own work. The group does not transfer
/// a passenger list, printing rights or money to a prospective member.</summary>
public sealed record ContributionSource(ContributionKind Kind, EventId Evidence, DateOnly Date, string Title)
{
    public CharacterSkill Skill => Kind == ContributionKind.Journey ? CharacterSkill.Logistics : CharacterSkill.CulturalWork;
}

public sealed partial record PersonalCareer
{
    public const string ContributionRequest = "PersonalRequestAnswered";
    public const string ContributionProposal = "PersonalProjectOffered";
    public const string PublicArrival = "SupporterCameOfAge";
    public const int ContactDays = 365;

    // Replay the evidence as of the working day. Later office, residence, skill
    // or membership changes cannot invent or invalidate an earlier contribution.
    public IEnumerable<ContributionSource> ContributionSources(WorldState world, OrganizationId group, DateOnly day)
    {
        if (Duties is { Count: > 0 })
        {
            var work = Duties.Where(d => d != null && d.Group == group && d.Day < day).ToList();
            var bookings = work.Where(d => d.Kind == CareerDutyKind.ArrangeTravel).ToLookup(d => d.Subject);
            var paid = world.MatchdayPlans.Where(p => p.OrganizationId == group && p.Venue == MatchdayVenue.Away
                && p.Cancellation == null && p.Cost > 0 && p.Outcome is { Attendance: > 0 } trip && trip.ResolvedOn < day
                && bookings.Contains(p.Id.Value)).ToList();
            if (paid.Select(p => p.ConfirmedOn).Distinct().Take(3).Count() == 3)
                foreach (var trip in paid.Where(p => day.DayNumber - p.Outcome!.ResolvedOn.DayNumber <= ContactDays))
                {
                    var game = world.Fixtures.First(f => f.Id == trip.FixtureId);
                    yield return new(ContributionKind.Journey, bookings[trip.Id.Value].First().Record, game.Date,
                        world.VenueOf(game).Ground);
                }

            var edits = work.Where(d => d.Kind == CareerDutyKind.EditIssue).ToLookup(d => d.Subject);
            if (edits.SelectMany(g => g.Select(d => d.Day)).Distinct().Take(3).Count() == 3)
                foreach (var issue in world.FanzineIssues.Where(i => i.OrganizationId == group && i.EditorId == CharacterId
                    && edits.Contains(i.Id.Value) && i.PublishedOn < day && day.DayNumber - i.PublishedOn.DayNumber <= ContactDays))
                    yield return new(ContributionKind.Edition, edits[issue.Id.Value].First().Record, issue.PublishedOn, issue.Title);
        }

        if (Keepsakes is not { Count: > 0 } || day.Year <= StoryYears ||
            Commitments.LastOrDefault(c => c != null && c.On < day
                && c.Kind is CareerCommitmentKind.Retire or CareerCommitmentKind.ReturnToActivity) is not
                { Kind: CareerCommitmentKind.Retire } retirement || retirement.OrganizationId != group) yield break;
        var archive = Keepsakes.Where(k => k != null && k.FiledOn < day).ToLookup(k => k.FixtureId);
        foreach (var stamp in world.PassportStamps.Where(s => s.CharacterId == CharacterId
            && s.Date <= day.AddYears(-StoryYears) && archive.Contains(s.FixtureId)))
            yield return new(ContributionKind.Archive,archive[stamp.FixtureId].First().HistoryId,stamp.Date,stamp.Ground);
    }

    // Only a recorded earlier meeting can prompt a request. Volunteering is
    // possible at the home ground after the newcomer joined the public intake.
    public (EventId Proof, bool Requested)? ContributionContact(WorldState world, OrganizationId owner,
        CharacterId guest, DateOnly arrival, DateOnly day)
    {
        if (arrival >= day || day.DayNumber - arrival.DayNumber > ContactDays) return null;
        var meeting = Commitments.LastOrDefault(c => c != null && c.Kind == CareerCommitmentKind.MeetSupporter
            && c.Counterpart == guest && c.OrganizationId == owner && c.On >= arrival && c.On < day);
        if (meeting != null) return (meeting.RecordId,true);
        var club = world.Characters[CharacterId].ClubAffinity;
        var home = world.PassportStamps.LastOrDefault(s => s.CharacterId == CharacterId && s.HostClubId == club
            && s.Date >= StartedOn && s.Venue == MatchdayVenue.Home && s.Date >= arrival && s.Date < day);
        return home == null ? null : (home.HistoryId,false);
    }
}
