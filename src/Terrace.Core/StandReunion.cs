namespace Terrace.Core;

/// <summary>A private comparison of two visits with the same party. Each
/// event is the outing's shared receipt. Both members need their own stamps.</summary>
public sealed record StandReunion(EventId First, EventId Later, EventId Contact, DateOnly Anniversary)
{
    public const int Hours = 2;
    public const string Prefix = "Shared anniversaries / ";

    public static PassportStamp? Opening(WorldState world, PersonalCareer career) =>
        world.PassportStamps.Where(s => s.CharacterId == career.CharacterId && s.OrganizationId != null &&
            s.PlanId != null && s.Date >= career.StartedOn).MinBy(s => (s.Date, s.FixtureId.Value));

    // The following six days are available too. Use calendar years, including
    // February 29 and a December visit that can be recalled in January.
    public static DateOnly? Window(DateOnly first, DateOnly day)
    {
        int years = day.Year - first.Year;
        years -= years % 5;
        if (years < 5) return null;
        var anniversary = first.AddYears(years);
        return day.DayNumber - anniversary.DayNumber is >= 0 and < 7 ? anniversary : null;
    }

    public static StandReunion? From(WorldState world, PersonalCareer career, PassportStamp first,
        OrganizationId group, CharacterId peer, DateOnly on)
    {
        if (first.OrganizationId != group || first.PlanId == null || first.CharacterId != career.CharacterId ||
            peer == career.CharacterId || Window(first.Date, on) is not { } birthday) return null;
        var contact = career.Commitments.FindLast(c => c.Kind == CareerCommitmentKind.MeetSupporter &&
            c.Counterpart == peer && c.On < birthday && c.OrganizationId == group);
        if (contact == null || career.Commitments.Exists(c => c.On < on && c.Reunion?.Anniversary == birthday))
            return null;
        var preceding = career.Commitments.FindLast(c => c.Reunion != null && c.On < birthday);
        var since = preceding?.On ?? first.Date;
        var together = world.PassportStamps.Where(s => s.CharacterId == peer && s.OrganizationId == group &&
                s.PlanId != null && s.Date < birthday)
            .Select(s => (s.PlanId, s.HistoryId, s.FixtureId, s.Date)).ToHashSet();
        if (!together.Contains((first.PlanId, first.HistoryId, first.FixtureId, first.Date))) return null;
        var other = world.PassportStamps.Where(s => s.CharacterId == career.CharacterId && s.OrganizationId == group &&
            s.Date > since && s.Date < birthday && s.FixtureId != first.FixtureId &&
            together.Contains((s.PlanId, s.HistoryId, s.FixtureId, s.Date))).MaxBy(s => (s.Date, s.FixtureId.Value));
        return other == null ? null : new(first.HistoryId, other.HistoryId, contact.RecordId, birthday);
    }

    public HistoricalEvent Entry(PersonalCareer career, DateOnly day, OrganizationId group, CharacterId peer)
    {
        var key = FormattableString.Invariant($"terrace/reunion/1/{career.StartedId.Value:N}/{day.DayNumber}/{group.Value:N}/{peer.Value:N}/{First.Value:N}/{Later.Value:N}/{Contact.Value:N}/{Anniversary.DayNumber}");
        return new(new EventId(new Guid(CupPartners.Draw(key).AsSpan(0,16))), day, "CareerCommitment",
            Prefix + Anniversary.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            [career.CharacterId.Value, group.Value, peer.Value])
            { RestrictedTo = [], Provenance = DataProvenance.Simulated };
    }
}
