namespace Terrace.Core;

/// <summary>A private conversation after two independent entries to the same home end.
/// Only the eventual signer may use it and only while both visits are recent.</summary>
public sealed record HomeReference(EventId Ticket, EventId Host, EventId Meeting)
{
    public const int Days = 14;

    public static HomeReference? Find(WorldState world, OrganizationId group, CharacterId person,
        CharacterId sponsor, DateOnly asOf, EventId? recordedMeeting = null)
    {
        if (world.Career is not { } career || career.CharacterId != person || sponsor == person) return null;
        var talk = career.Commitments.FindLast(c => c.Kind == CareerCommitmentKind.MeetSupporter &&
            c.OrganizationId == group && c.Counterpart == sponsor && c.Subject == null &&
            (recordedMeeting == null || c.RecordId == recordedMeeting) &&
            c.Hours == 2 && c.On <= asOf && asOf.DayNumber - c.On.DayNumber < Days);
        if (talk == null) return null;
        var entrance = SharedGate(world, group, career, sponsor, asOf, talk.On);
        return entrance == null ? null : new(entrance.Mine.HistoryId, entrance.Theirs.HistoryId, talk.RecordId);
    }

    public static HomeEncounter? SharedGate(WorldState world, OrganizationId group, PersonalCareer career,
        CharacterId sponsor, DateOnly asOf, DateOnly before)
    {
        var tickets = world.PassportStamps.Where(s => s.CharacterId == career.CharacterId &&
            s.PersonalTripId != null && s.Venue == MatchdayVenue.Home && s.Date >= career.StartedOn &&
            s.Date < before && asOf.DayNumber - s.Date.DayNumber is >= 1 and <= Days).ToArray();
        if (tickets.Length == 0) return null;
        var hosts = world.PassportStamps.Where(s => s.OrganizationId == group && s.CharacterId == sponsor &&
            s.PlanId != null && s.Venue == MatchdayVenue.Home && s.Date < before &&
            asOf.DayNumber - s.Date.DayNumber is >= 1 and <= Days);
        return tickets.Join(hosts, t => (t.FixtureId, t.Date), h => (h.FixtureId, h.Date),
            (mine, host) => new HomeEncounter(mine, host)).MaxBy(pair => pair.Mine.Date);
    }
}

public sealed record HomeEncounter(PassportStamp Mine, PassportStamp Theirs);
