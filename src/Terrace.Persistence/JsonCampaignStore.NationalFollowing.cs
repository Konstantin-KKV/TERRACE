using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateNationalFollowing(WorldState world,int version)
    {
        var trail=world.History.Where(h=>h.Type==NationalFollowing.Evidence).ToArray();
        if (world.Career is not {National:{ } choice} career)
        {
            if (version==NationalFollowingVersion || trail.Length!=0)
                throw new InvalidDataException("A private national choice is missing.");
            return;
        }
        int Position(EventId id)=>world.History.FindIndex(h=>h.Id==id);
        var fan=career.CharacterId;
        if (version<NationalFollowingVersion || choice.Day<career.StartedOn || choice.Day>world.CurrentDate ||
            world.InternationalPrograms.FirstOrDefault(p=>p.FixtureId==choice.Fixture) is not {Kind:InternationalProgramKind.NationalMatch} booking ||
            booking.AgreementHistoryId!=choice.Agreement || booking.AgreedOn>choice.Day ||
            world.Fixtures.Find(f=>f.Id==choice.Fixture) is not {Kind:FootballFixtureKind.NationalFriendly} game ||
            game.Date<=choice.Day || choice.Team is { } team && (team!=game.HomeClubId && team!=game.AwayClubId &&
                !(world.Nations?.Opening==game.Id && team==NationsCup.Veyland) || !world.Clubs.ContainsKey(team)) ||
            world.Nations is {} cup && (world.NorthernFile==null || choice.Team==NationsCup.Veyland) &&
                (choice.Day<cup.Filed || Position(cup.Record)>=Position(choice.Note)) ||
            trail is not [var record] || record.Id!=choice.Note || choice.Note.Value==Guid.Empty ||
            Position(booking.AgreementHistoryId)>=Position(record.Id) || Position(career.StartedId)>=Position(record.Id) ||
            record.Date!=choice.Day || record.RestrictedTo is not {Count:0} || record.Provenance!=DataProvenance.Simulated ||
            record.Description!=choice.Caption(world) || !record.RelatedEntityIds.SequenceEqual(choice.Sources(fan)) ||
            career.Trips.Any(t=>(t.FixtureId==game.Id || world.Nations?.Includes(t.FixtureId)==true) && (t.BookedOn<choice.Day || Position(t.BookedId)<=Position(record.Id))) ||
            world.MatchdayPlans.Any(p=>p.Outcome is { } result &&
                world.Fixtures.Find(f=>f.Id==p.FixtureId) is {} match && world.FollowingDate(choice,match) &&
                (result.Attendees.Contains(fan) || result.LeftBehind.Contains(fan)) &&
                !choice.SharesAllocation(match,world.SupporterVenueOf(world.Organizations[p.OrganizationId],match))))
            throw new InvalidDataException("Invalid national selection, fixture, private record or group attendance.");
    }
}
