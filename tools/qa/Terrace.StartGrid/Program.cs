using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

// Deliberately separate synthetic openings from the game and from official starts.
if (args.Length != 3 || !int.TryParse(args[0], out int seed) || Path.Exists(args[2])
    || args[1] is not ("founders" or "regions"))
    throw new ArgumentException("Supply an integer seed, founders or regions, and a new directory.");
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var output = Directory.CreateDirectory(args[2]).FullName;
var store = new JsonCampaignStore();
Console.WriteLine("seed,arm,year,group,controlled,registered,under30,age60plus,inactive,veterans,organizers,chair,opening,cash,indoor,hqentries,hqnet,plans,visits,missed,admitted,crises,bytes,advance_ms,sha256");
string[] arms = args[1] == "regions" ? ["pyramid"] :
    ["original","standard","younger","older","rotated","low","room","fitted"];
foreach (string arm in arms)
{
    var world = arm == "pyramid" ? RegionalCircuitCampaign.Create(seed,true) : CampaignFactory.CreateNewCampaign(seed);
    var first = world.CurrentDate;
    var team = world.SelectedOrganizationId!.Value;
    if (arm is not ("original" or "pyramid"))
    {
        // The two genuine founders retain their names, skills and birth dates. Only the ten
        // synthetic founders' ages change between the three matched age structures.
        var north = world.Organizations[team];
        for (int n=0; n<10; n++)
        {
            var id = new CharacterId(Guid.Parse($"ee720001-0000-0000-0000-{n:x12}"));
            int age = arm switch { "younger" => 18+n, "older" => 58+n, _ => 33+n };
            world.Characters.Add(id, new Character(id,$"Synthetic member {n}",new DateOnly(first.Year-age,1,1),north.ClubId)
            {
                Locality = world.Clubs[north.ClubId].City, Provenance = DataProvenance.Fictional,
                Skills = [n%2 == 0 ? CharacterSkill.Logistics : CharacterSkill.CulturalWork]
            });
            north.Members.Add(id,MembershipStatus.RegularMember);
        }
        if (arm == "rotated")
            world.Organizations[team] = north with { LeaderId = north.Members.Keys.Single(id => world.Characters[id].Name == "Aida Karimova") };
        if (arm == "low") world.Organizations[team] = north with { Cash = 90m };
    }
    var game = CampaignSimulator.ForLivePilot(world);
    var clubs = RegionalLeagueCatalog.Enrolled(world).SelectMany(r => r.Clubs).ToHashSet();
    var opening = world.Organizations.Values.Where(g => arm == "pyramid" ? clubs.Contains(g.ClubId) : g.Id == team)
        .ToDictionary(g => g.Id,g => g.Cash);
    if (arm != "pyramid")
    {
        if (arm is "room" or "fitted") game.RentHeadquartersRoom(team);
        if (arm == "fitted") game.FitOutHeadquartersRoom(team);
        world.SelectOrganization(world.Organizations.Keys.Single(id => id != team));
        game.BeginPersonalCareer(world.Characters.Values.Single(c => c.Name == "Elena Sokolova").Id);
    }
    foreach (int year in new[] {0,1,5,10,25,50})
    {
        var clock = Stopwatch.StartNew();
        if (year > 0) game.AdvanceTo(first.AddYears(year));
        clock.Stop();
        if (game.SupporterIntakeProblem != null || game.RegionalSeasonPlanningProblems.Values.Any(reason => reason != null))
            throw new InvalidDataException("Intake or regional season planning failed.");
        var file = Path.Combine(output,$"{arm}-{year}.json.gz");
        store.Save(world,file,compress:true);
        var reloaded = store.Load(file);
        var resumed = Path.Combine(output,$"{arm}-{year}-replay.json.gz");
        store.Save(reloaded,resumed,compress:true);
        string digest = Hash(file);
        if (Hash(resumed) != digest) throw new InvalidDataException($"Save/reload mismatch at {file}.");
        foreach (var (id,balance) in opening)
        {
            var group = world.Organizations[id];
            string account = id.Value.ToString();
            var transactions = world.Transactions.Where(t => t.Source == account || t.Destination == account).ToArray();
            if (balance + transactions.Sum(t => t.Amount) != group.Cash || group.Cash < 0 ||
                (arm != "pyramid" && game.IsPlayerControlled(id)))
                throw new InvalidDataException("Unbalanced or incorrectly controlled organization.");
            var roster = group.Members.Where(m => WorldState.IsCurrentMember(m.Value)).ToArray();
            int Count(MembershipStatus s) => roster.Count(m => m.Value == s);
            var ages = roster.Select(m => world.Characters[m.Key].Age(world.CurrentDate)).ToArray();
            var chair = group.LeaderId is { } leader ? world.Characters[leader].Name : "vacant";
            var plans = world.MatchdayPlans.Where(p => p.OrganizationId == id && p.Outcome != null).Select(p => p.Outcome!).ToArray();
            int History(string which) => world.History.Count(h => h.Type == which && h.RelatedEntityIds.Contains(id.Value));
            var hq = transactions.Where(t => t.Category == HeadquartersCatalog.LedgerCategory).ToArray();
            int capacity = game.IndoorEventCapacity(id,world.CurrentDate).Capacity;
            Console.WriteLine($"{seed},{arm},{year},{id.Value},{game.IsPlayerControlled(id)},{roster.Length},{ages.Count(a=>a<30)},{ages.Count(a=>a>=60)}," +
                $"{Count(MembershipStatus.InactiveMember)},{Count(MembershipStatus.Veteran)},{Count(MembershipStatus.Organizer)},{chair}," +
                $"{balance},{group.Cash},{capacity},{hq.Length},{hq.Sum(t=>t.Amount)},{plans.Length},{plans.Sum(p=>p.Attendance)},{plans.Sum(p=>p.LeftBehind.Count)}," +
                $"{History("CandidateAdmitted")},{History("LeadershipCrisisDetected")},{new FileInfo(file).Length},{clock.Elapsed.TotalMilliseconds:F2},{digest}");
        }
        // Every later checkpoint continues from an independently deserialized slot.
        world = reloaded;
        game = CampaignSimulator.ForLivePilot(world);
    }
}

static string Hash(string file)
{
    using var stream = File.OpenRead(file);
    return Convert.ToHexString(SHA256.HashData(stream));
}
