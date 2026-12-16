using System.Security.Cryptography;

namespace Terrace.Core;

/// <summary>Timur's fixed-term work placement in the fictional rail dispute. The club, beliefs
/// and skills never change with a posting. The two travel dates are separate historic facts.</summary>
public static class DepotPlacement
{
    public const string Outward = "DepotPlacementStarted", Homeward = "DepotPlacementEnded";
    public static readonly CharacterId Worker = new(Guid.Parse("30000000-0000-0000-0000-00000000000b"));
    public static readonly ClubId Club = new(Guid.Parse("10000000-0000-0000-0000-000000000001"));
    public static readonly CityId Destination = new(Guid.Parse("72000000-0000-0000-0000-000000000001"));
    public static readonly CityId Origin = new(Guid.Parse("72000000-0000-0000-0000-000000000005"));
    public static bool IsRecord(string type) => type is Outward or Homeward;

    // Four weeks after the shutdown. An accelerated timetable brings back local shifts first.
    public static DateOnly ShiftOn(EconomicCrisis crisis) => crisis.StartsOn.AddDays(28);
    public static bool Connected(WorldState world, EconomicCrisis crisis) =>
        crisis.DepotCityId == Origin && world.Cities.ContainsKey(Origin) &&
        world.Cities.TryGetValue(Destination,out var city) && city.CountryId==crisis.CountryId &&
        world.Clubs.TryGetValue(Club,out var team) && team.City==city.Name &&
        world.Characters.TryGetValue(Worker,out var person) && person.ClubAffinity==Club &&
        person.Provenance==DataProvenance.Fictional && person.Age(crisis.StartsOn) is >=18 and <65;

    public static bool SharedJourney(WorldState world, EconomicCrisis crisis) =>
        crisis.Response is { Kind:CrisisResponseKind.MutualAid, PartnerId:{ } partner } &&
        (world.Organizations[crisis.OrganizerId].ClubId==Club || world.Organizations[partner].ClubId==Club);

    public static bool Available(WorldState world, EconomicCrisis crisis) =>
        Connected(world,crisis) && world.Career?.CharacterId!=Worker &&
        world.Characters[Worker].Locality==world.Cities[Origin].Name &&
        !world.Organizations.Values.Any(o=>o.Members.TryGetValue(Worker,out var rank) && WorldState.IsCurrentMember(rank));

    public static EventId Key(EconomicCrisis crisis,bool returning)
    {
        var bytes=SHA256.HashData([..crisis.Id.Value.ToByteArray(),0x91,(byte)(returning ? 1 : 0)]);
        return new EventId(new Guid(bytes.AsSpan(0,16)));
    }

    public static HistoricalEvent Record(WorldState world,EconomicCrisis crisis,bool returning)
    {
        var from=returning ? Destination : Origin;
        var to=returning ? Origin : Destination;
        var person=world.Characters[Worker];
        var cause=returning ? crisis.StabilizationId!.Value : crisis.Hearing!.RecordId;
        var reason=returning ? "local shifts resumed" : "temporary work after four weeks without depot service";
        return new(Key(crisis,returning),returning ? crisis.EndsOn : ShiftOn(crisis),returning ? Homeward : Outward,
            $"{person.Name} moved from {world.Cities[from].Name} to {world.Cities[to].Name} for {world.Clubs[Club].Name} matchday transport. Reason: {reason}.",
            [crisis.Id.Value,Worker.Value,Club.Value,from.Value,to.Value,cause.Value,
                returning ? Key(crisis,false).Value : crisis.DisruptionId!.Value.Value]);
    }
}
