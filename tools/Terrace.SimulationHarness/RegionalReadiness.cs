using System.Globalization;
using System.Reflection;
using System.Text.Json;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.SimulationHarness;

internal static partial class CareerHorizon
{
    // One census per standalone start pack. Run the existing weekly strategy twice,
    // with a single council visit on the chair path. No forced office or budget.
    public static int RegionalReadiness(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        string[] installed=typeof(CircuitStarts).GetFields(BindingFlags.Public|BindingFlags.Static)
            .Where(f=>f.IsLiteral && f.FieldType==typeof(string))
            .Select(f=>(string)f.GetRawConstantValue()!).Order(StringComparer.Ordinal).ToArray();
        if (args.Length<4 || !int.TryParse(args[1],out var years) || years is not (1 or 5 or 10) ||
            !int.TryParse(args[2],out var seed) || Path.Exists(args[3]) ||
            args.Skip(4).Except(installed).Any() || args.Skip(4).Distinct().Count()!=args.Length-4)
        {
            Console.Error.WriteLine("--regional-readiness 1|5|10 seed new-directory [installed pack keys]");
            return 2;
        }
        int failures=0;
        foreach (var key in args.Length>4 ? args[4..] : installed)
        {
            try
            {
                string directory=Path.Combine(args[3],key);
                Directory.CreateDirectory(directory);
                var starts=CircuitStarts.CountryOptions(key);
                var opening=starts.First();
                var world=CircuitStarts.CreateCountry(key,seed,opening.Group);
                var game=CampaignSimulator.ForLivePilot(world);
                var valid=game.CareerChoices().Select(c=>c.Id).ToHashSet();
                var register=CircuitRegister.For(key);
                var rows=new List<object>();
                foreach (var e in starts)
                {
                    var team=world.Organizations[e.Group];
                    var trip=e.Departure ?? throw new InvalidDataException("Missing first away journey.");
                    var match=world.Fixtures.Single(f=>f.Id==trip.Match);
                    var chair=team.LeaderId ?? throw new InvalidDataException("Missing chair.");
                    var members=team.Members.Keys.Where(m=>valid.Contains(m) && m!=chair).ToArray();
                    var reading=game.ReadStand(e.Group) ?? throw new InvalidDataException("No stand register.");
                    if (team.ClubId!=e.Club.Id || e.City.Id!=e.Ground.CityId ||
                        register.AssociationOn(e.Club.Id,world.CurrentDate)?.Id!=e.Association.Id ||
                        !valid.Contains(chair) || members.Length==0 || match.Date!=trip.Day ||
                        match.AwayClubId!=e.Club.Id || game.RegionalJourneyFor(e.Group,trip.Match)!=trip.Route ||
                        !CircuitStarts.FindStarts(starts,e.City.Name).Contains(e) ||
                        !CircuitStarts.FindStarts(starts,e.Region.Cities[e.City.Id.Value]).Contains(e))
                        throw new InvalidDataException($"Start record mismatch for {e.Group}.");
                    bool local=reading.Example==e.Group;
                    rows.Add(new {
                        group=e.Group.Value, club=e.Club.Id.Value, city=e.City.Id.Value, ground=e.Ground.Id.Value,
                        country=e.Country.Id.Value, region=e.Region.Id, union=e.Association.Id,
                        name=e.Country.Name, ru=e.Region.CountryRu, association=e.Association.Name, division=e.Division,
                        aliases=CircuitNames.OtherNames(e.City.Id), source=e.Ground.Provenance.ToString(),
                        first=e.FirstMatch, games=e.Matches, departure=trip.Day, close=trip.BookingDate, hold=trip.Paused,
                        km=trip.Route.Kilometres, minutes=trip.Route.Minutes, members=e.Members,
                        leader=chair.Value, regular=members.Select(id=>id.Value), languages=reading.Languages,
                        local, oral=local && reading.Table!=null,
                        history=local ? reading.Reference?.Sources.Count ?? reading.Editorial?.History.Count ?? 0 : 0,
                        retrospective=local && reading.Reference?.Retrospective==true
                    });
                }
                var slot=Convert.ToInt32(opening.Group.Value.ToString("N")[20..],16);
                if (EditorialRegister.Group(slot)!=opening.Group) throw new InvalidDataException("Unrecognised group namespace.");
                var census=new {key,seed,slot,years,epoch=register.Epoch,revision=register.Revision,
                    digest=register.Digest,packs=register.Packs,rows};
                File.WriteAllText(Path.Combine(directory,"starts.json"),JsonSerializer.Serialize(census));
                foreach (bool chair in new[]{false,true})
                    SampleRegion(years,slot,seed,"road",Path.Combine(directory,chair?"chair":"member"),key,chair);
            }
            catch(Exception error)
            {
                failures++;
                Console.Error.WriteLine($"{key} {error}");
            }
        }
        return failures==0 ? 0 : 1;
    }
}
