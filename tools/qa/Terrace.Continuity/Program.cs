using System.Security.Cryptography;
using Terrace.Persistence;
using Terrace.Simulation;

// Replay the 7.1 control set. Compare the entire next day against its
// reference digest, then isolate exactly which fields a legacy career gains.
// The rollback below is *only* on an in-memory copy, after both real replays.
if (args is ["--grid", var root, var directory]) return CheckpointGrid.Replay(root, directory);if (args.Length != 3 || Directory.Exists(args[2])) return 1;
Directory.CreateDirectory(args[2]);
var store = new JsonCampaignStore();
int migrated = 0, unchanged = 0;
foreach (var line in File.ReadLines(args[1]).Where(l => l.Contains(" SAVE REPLAY PASS ")))
{
    var parts = line.Split(' ');
    var relative = parts[0];
    var source = Path.Combine(args[0], relative);
    var world = store.Load(source);
    var old = world.Career?.Reputation;
    var legacy = world.Career is { StandingVersion: null };
    CampaignSimulator.ForLivePilot(world).AdvanceTo(world.CurrentDate.AddDays(1));
    string Digest()
    {
        // Only our own isolated workspace is writable.
        var tmp = Path.Combine(args[2], "snapshot.json");
        store.Save(world, tmp);
        using var stream = File.OpenRead(tmp);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
    var digest = Digest();
    if (digest == parts[^1]) unchanged++;
    else if (legacy && world.Career is { StandingVersion: 1 } person && old is { } points)
    {
        var before = person.Reputation;
        person.Reputation = points;
        person.StandingVersion = null;
        if (Digest() != parts[^1]) throw new InvalidDataException($"Other fields changed in {relative}");
        migrated++;
        Console.WriteLine($"MIGRATION {relative} recognition {points} -> {before} other fields identical");
    }
    else throw new InvalidDataException($"Unexpected replay difference in {relative}");
}
Console.WriteLine($"COMPATIBILITY PASS unchanged={unchanged} recognition={migrated}");
return unchanged > 0 && migrated > 0 ? 0 : 1;
