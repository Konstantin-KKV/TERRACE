using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args.Length != 2 || !File.Exists(args[0]) || Path.Exists(args[1]))
    throw new ArgumentException("Supply an existing mature organization save and a fresh output directory.");

var store = new JsonCampaignStore();
var dir = Directory.CreateDirectory(args[1]).FullName;
var created = new HashSet<string>();
Console.WriteLine($"Source {Hash(args[0])}");
Find(CampaignFactory.CreateNewCampaign(), young:true);
Find(store.Load(args[0]), young:false);
if (created.Count != 4) throw new InvalidDataException("Incomplete ground matrix: " + string.Join(", ",created));

void Find(WorldState source, bool young)
{
    var group = source.SelectedOrganizationId!.Value;
    var run = CampaignSimulator.ForLivePilot(source);
    // Inspect the table *after* playing the preceding rounds. Each chosen
    // branch starts with its actual group finances, rota and booking options.
    for (int step=0; step<18; ++step)
    {
        if (young ? created.Contains("04-sparse") : created.Count == 4) return;
        var game = run.UpcomingMatchdays(group).FirstOrDefault();
        if (game == null)
        {
            run.AdvanceTo(source.CurrentDate.AddMonths(3));
            continue;
        }
        if (game.Date.AddDays(-3) > source.CurrentDate) run.AdvanceTo(game.Date.AddDays(-3));
        var story = run.StandSequence(group, game.Id);
        Console.WriteLine($"{game.Date} {story.Tradition.Key} away={story.Away} {story.Pressure} public={story.PublicStudy:F4} cash={source.Organizations[group].Cash}");
        string? key = (young,story.Away) switch
        {
            (true,true) when story.Tradition.Key == "meadow" && story.PublicStudy <= .30f => "04-sparse",
            (false,true) => "03-away",
            (false,false) when story.PublicStudy >= .80f && story.Pressure == FixturePressure.Title => "05-high",
            (false,false) when story.Pressure is not (FixturePressure.League or FixturePressure.Boycott) => "02-important",
            _ => null
        };
        if (key != null && !created.Contains(key))
        {
            string option = story.Away ? MatchdayPlanCatalog.AwayRail : MatchdayPlanCatalog.HomeBanner;
            if (run.MatchdayPlanUnavailableReason(group,game.Id,option) == null)
            {
                string branch = Path.Combine(dir,key+".source.json");
                store.Save(source,branch);
                Prepare(store.Load(branch),key,group,game,option);
                created.Add(key);
            }
        }
        run.AdvanceTo(game.Date);
    }
}

void Prepare(WorldState world,string key, OrganizationId group, Fixture fixture, string option)
{
    var run = CampaignSimulator.ForLivePilot(world);
    run.ConfirmMatchdayPlan(group,fixture.Id,option);
    if (key is "02-important" or "05-high")
    {
        run.ConfirmChoreography(group,fixture.Id,ChoreographyCatalog.CoordinatedFlags);
        var edition = key=="05-high" ? StandProgramme.Panorama : StandProgramme.Paper;
        if (run.EditionPermission(group,fixture.Id,edition) == StandPermission.Approved)
            run.OrderStandEdition(group,fixture.Id,edition);
    }
    var file = Path.Combine(dir,key+".json");
    store.Save(world,file);
    var restored = store.Load(file);
    string copy = Path.Combine(dir,key+".reload.json");
    store.Save(restored,copy);
    if (Hash(file) != Hash(copy)) throw new InvalidDataException($"Save/reload mismatch at {file}");
    var game = CampaignSimulator.ForLivePilot(restored);
    if (game.UpcomingMatchdays(group).First().Id != fixture.Id)
        throw new InvalidDataException("The selected game is not next.");
    var projected = game.StandSequence(group,fixture.Id);
    int eligible = game.ProjectedMatchdayMembers(group,fixture.Id).Count;
    game.AdvanceTo(fixture.Date);
    var actual = game.StandSequence(group,fixture.Id);
    var attended = game.MatchdayPlanFor(group, fixture.Id)?.Outcome ?? throw new InvalidDataException("No attendance record");
    var show = game.ChoreographyFor(group,fixture.Id);
    if (attended.Attendance < 1 || projected.Pressure != actual.Pressure || projected.PublicStudy != actual.PublicStudy)
        throw new InvalidDataException("No attending members or unexpected occasion change");
    var record = new {
        key, date = fixture.Date, fixture = fixture.Id.Value.ToString("N"), group = group.Value.ToString("N"),
        pressure=actual.Pressure.ToString(), away=actual.Away, density=actual.PublicStudy,
        site=actual.Tradition.Key, projectedRoster=eligible, attendees=attended.Attendance,
        omitted=attended.LeftBehind.Count, home=actual.Away?actual.TheirGoals:actual.OurGoals,
        awayGoals=actual.Away?actual.OurGoals:actual.TheirGoals, edition=show?.Edition?.Result?.ToString() ?? "",
        preview=projected.Beats.Select(b => b.Moment.ToString()), played=actual.Beats.Select(b => b.Moment.ToString()),
        sha256=Hash(file)
    };
    string details=JsonSerializer.Serialize(record);
    Console.WriteLine(details);
    File.WriteAllText(Path.Combine(dir,key+".expected.json"),details+"\n");
}

static string Hash(string file) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));
