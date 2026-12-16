using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.SimulationHarness;

/// <summary>Optional instrument on the normal fortnightly career routes.
/// An answered introduction competes with the existing first choice.</summary>
internal sealed class TeachingProbe(string folder,string route,bool play)
{
    private readonly HashSet<(CharacterId,ContributionKind,bool)> _seen = [];
    private readonly HashSet<EventId> _introduced = [];
    private int _answered;
    public static TeachingProbe? Start(string folder,string route) =>
        Environment.GetEnvironmentVariable("TERRACE_QA_REFERRALS") switch
        {
            "observe" => new(folder,route,false),
            "play" => new(folder,route,true),
            _ => null
        };

    // Optional real-career comparison. As with teaching, an answer displaces the preferred action.
    private readonly string? _archive = Environment.GetEnvironmentVariable("TERRACE_QA_WITNESS");
    public bool VisitArchive(WorldState world,CampaignSimulator game)
    {
        if (_archive is not ("observe" or "sign" or "pass") || game.PendingArchiveReturn() is not { } letter)
            return false;
        var slot = Path.Combine(folder,$"{route}-witness.json");
        if (!File.Exists(slot))
        {
            var store = new JsonCampaignStore();
            store.Save(world,slot);
            var active = CampaignSimulator.ForLivePilot(store.Load(slot));
            if (active.PendingArchiveReturn() != letter) throw new InvalidDataException("Lost the archive invitation.");
            Console.WriteLine($"WITNESS {world.CurrentDate:yyyy-MM-dd} {letter.Pupil.Value} {letter.Original.Date:yyyy-MM-dd} {letter.First.Date:yyyy-MM-dd} {letter.Second.Date:yyyy-MM-dd}");
        }
        if (_archive == "observe" || _archive == "sign" && game.PersonalFreeHours(world.CurrentDate) == 0) return false;
        var hours = game.PersonalFreeHours(world.CurrentDate);
        var cashRows = world.Transactions.Count;
        var sign = _archive == "sign";
        game.AnswerArchiveReturn(letter,sign,"In my private book, the two returns with my former pupil.");
        if (game.PendingArchiveReturn() != null || world.Transactions.Count != cashRows ||
            game.PersonalFreeHours(world.CurrentDate) != hours - (sign ? 1 : 0))
            throw new InvalidDataException("A joint archive reply changed cash, skipped time or could be repeated.");
        Console.WriteLine($"WITNESS-REPLY {world.CurrentDate:yyyy-MM-dd} {_archive} {hours} {game.PersonalFreeHours(world.CurrentDate)}");
        return sign; // A refusal consumes no time and preserves the original planning choice.
    }

    public bool Visit(WorldState world,CampaignSimulator game,OrganizationId group)
    {
        var day = world.CurrentDate;
        foreach (var task in game.PersonalContributions(group).Where(t => t.Block == null))
            if (_seen.Add((task.Guest,task.Source.Kind,task.Requested)))
                Console.WriteLine($"PITCH {day:yyyy-MM-dd} {task.Source.Kind} {task.Guest.Value} {(task.Requested ? "direct" : "volunteer")}");
        if (game.PendingTeachingInvitation() is not { } current || current.Letter.Group != group) return false;
        var issued = current.Letter;
        var id = issued.Identity(TeachingReferral.Offered,issued.On);
        if (_introduced.Add(id))
        {
            Console.WriteLine($"LETTER {day:yyyy-MM-dd} {issued.Topic} {issued.Learner.Value} {issued.Sender.Value} {issued.On:yyyy-MM-dd} {id.Value}");
            if (_introduced.Count == 1 || day >= world.Career!.StartedOn.AddYears(45))
            {
                var stage = _introduced.Count == 1 ? "first" : "late";
                var slot = Path.Combine(folder,$"{route}-letter-{stage}.json");
                if (!File.Exists(slot)) new JsonCampaignStore().Save(world,slot);
            }
        }
        if (!play || current.Lesson.Block != null) return false;
        bool teach = ++_answered % 3 != 0;
        var cash = world.PersonalBalance(issued.Mentor);
        var hours = game.PersonalFreeHours(day);
        var commitments = world.Career!.Commitments.Count;
        var balance = world.Organizations[group].Cash;
        game.AnswerTeachingInvitation(current,teach);
        if (game.PendingTeachingInvitation() != null || world.PersonalBalance(issued.Mentor) != cash ||
            world.Organizations[group].Cash != balance || game.PersonalFreeHours(day) != hours - (teach ? PersonalCareer.StoryHours : 0) ||
            world.Career.Commitments.Count != commitments + (teach ? 1 : 0))
            throw new InvalidDataException("A teaching reply changed the wrong budget, commitment or time.");
        Console.WriteLine($"REPLY {day:yyyy-MM-dd} {issued.Topic} {issued.Learner.Value} {(teach ? "taught" : "passed")} {id.Value}");
        return teach;
    }
}
