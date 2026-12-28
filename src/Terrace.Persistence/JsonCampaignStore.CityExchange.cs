using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateCityExchanges(WorldState world, int version)
    {
        var count = world.History.Count(e => e.Type == CityExchange.Evidence);
        if (world.Career?.CityExchanges == null && count == 0 && version != CityExchangeVersion) return;
        if (version < CityExchangeVersion || world.Career is not { CityExchanges.Count: > 0, SectionFriends.Count: > 0 } c ||
            count != c.CityExchanges.Count)
            throw new InvalidDataException("A city exchange is missing its original introduction or programme.");
        var papers = IndexFor(world).History;
        // A single group admission receipt backs every attendee on that plan.
        var stamps = world.PassportStamps.ToLookup(s => (s.HistoryId, s.CharacterId));
        var games = world.Fixtures.ToLookup(f => f.Id);
        var meetings = c.Commitments.ToLookup(m => m.RecordId);
        var introductions = c.SectionFriends.ToLookup(m => m.Receipt);
        var actions = c.SectionFriends.Select(e => e.Action).ToHashSet();
        var used = new HashSet<EventId>();
        DateOnly last = default;
        foreach (var m in c.CityExchanges)
        {
            if (m == null || m.On <= last || m.On > world.CurrentDate ||
                m.On.DayNumber - m.Played.DayNumber is < 1 or > CityExchange.Window ||
                !used.Add(m.Mine) || !used.Add(m.Theirs) || !actions.Add(m.Action) ||
                introductions[m.Introduction].ToArray() is not [{ Introduction: null } source] ||
                source.Contact != m.Friend || source.Circle != m.Circle || source.Day >= m.Played ||
                meetings[m.Action].ToArray() is not [{ Kind: CareerCommitmentKind.MeetSupporter, Subject: null, Hours: 2 } action] ||
                action.OrganizationId != m.Circle || action.Counterpart != m.Friend || action.On != m.On ||
                papers[m.Action] is not [{ RestrictedTo.Count: 0, Type: "CareerCommitment" }] ||
                stamps[(m.Mine, c.CharacterId)].ToArray() is not [var mine] ||
                stamps[(m.Theirs, m.Friend)].ToArray() is not [var other] ||
                mine.CharacterId != c.CharacterId || mine.Date != m.Played || other.CharacterId != m.Friend ||
                other.OrganizationId != m.Circle || world.Organizations[m.Circle].ClubId != other.HostClubId ||
                mine.HostClubId != world.ClubAtEntry(c, m.On, m.Action) ||
                games[mine.FixtureId].ToArray() is not [var first] || games[other.FixtureId].ToArray() is not [var second] ||
                !CityExchange.Neighbours(world, mine, other, first, second, m.City) ||
                papers[m.Receipt] is not [{ RestrictedTo.Count: 0, Type: CityExchange.Evidence } note] ||
                note.Date != m.On || note.Description != m.Summary() ||
                !note.RelatedEntityIds.SequenceEqual(m.Sources(c.CharacterId)))
                throw new InvalidDataException("City programmes need two distinct grounds and the original private meeting.");
            last = m.On;
        }
    }
}
