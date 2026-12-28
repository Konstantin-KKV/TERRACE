using System.Collections.ObjectModel;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terrace.Core;

public sealed record OpeningAccount([property:JsonRequired] int Index,string En,string Ru);

/// <summary>Fictional, dated accounts at the first assembly. A person's position
/// comes from their declaration, never their age, city, nationality or a flag.</summary>
public static class StandOrigins
{
    private sealed record Book(int Schema,string Circuit,DateOnly Epoch,string Scope,Entry[] Charters);
    private sealed record Entry(int Slot,DateOnly Since,string Position,string Voices,OpeningAccount[] Accounts);
    private sealed record Shelf(IReadOnlyDictionary<OrganizationId,StandCompact> Charters,
        IReadOnlyDictionary<OrganizationId,IReadOnlyList<OpeningAccount>> Accounts);
    private static readonly Lazy<Shelf> Index=new(Read);
    public static IReadOnlyDictionary<OrganizationId,StandCompact> Charters=>Index.Value.Charters;
    public static IReadOnlyList<OpeningAccount> For(OrganizationId id)=>
        Index.Value.Accounts.GetValueOrDefault(id) ?? Array.Empty<OpeningAccount>();

    private static Shelf Read()
    {
        using var stream=typeof(StandOrigins).Assembly.GetManifestResourceStream("Terrace.Core.Content.stand-origins-v1.json")
            ?? throw new InvalidDataException("Missing founding accounts.");
        using var json=JsonDocument.Parse(stream);
        CircuitRegister.CheckKeys(json.RootElement);
        var book=json.RootElement.Deserialize<Book>(new JsonSerializerOptions
        {
            PropertyNamingPolicy=JsonNamingPolicy.CamelCase,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow
        });
        if(book is not {Schema:1,Scope:"fictional",Circuit:StandCompact.Circuit,Charters.Length:12} ||
            book.Epoch!=StandCompact.Epoch) throw new InvalidDataException("Unknown stand register edition.");
        var charters=new Dictionary<OrganizationId,StandCompact>();
        var accounts=new Dictionary<OrganizationId,IReadOnlyList<OpeningAccount>>();
        static bool Text(string? s)=>!string.IsNullOrWhiteSpace(s) && s.Length<=220 && !s.Any(char.IsControl);
        // Keep the original order of the opening minutes, including their deterministic evidence IDs.
        foreach(var row in book.Charters)
        {
            if(row is not {Voices.Length:4,Accounts.Length:2} || row.Slot!=301+charters.Count ||
                !Enum.TryParse<StandPosition>(row.Position,out var position) || !Enum.IsDefined(position) ||
                position is StandPosition.DiasporaBased or StandPosition.Dissolved or StandPosition.Merged || position.ToString()!=row.Position ||
                row.Since==default || row.Since>book.Epoch || row.Voices.Any(c=>c is not ('H' or 'D' or 'V')) ||
                row.Accounts.Any(a=>a==null || a.Index is <0 or >3 || !Text(a.En) || !Text(a.Ru)) ||
                row.Voices[row.Accounts[0].Index]==row.Voices[row.Accounts[1].Index])
                throw new InvalidDataException("Invalid or unbound opening declaration.");
            var charter=new StandCompact(row.Slot,row.Since,position,row.Voices);
            charters.Add(charter.Group,charter);
            accounts.Add(charter.Group,Array.AsReadOnly(row.Accounts));
        }
        return new(new ReadOnlyDictionary<OrganizationId,StandCompact>(charters),
            new ReadOnlyDictionary<OrganizationId,IReadOnlyList<OpeningAccount>>(accounts));
    }
}

/// <summary>Current operations and organized attendance are distinct.
/// A branch abroad and a dissolution have their own dated evidence, never a new ballot.</summary>
public sealed record StandActivity(StandPosition Position,DateOnly Since,int Members,int Participants,
    bool AttendanceAllowed,EventId Evidence);

public sealed partial class WorldState
{
    public StandActivity? ActivityAtStand(OrganizationId id)
    {
        if(!Organizations.TryGetValue(id,out var group)) return null;
        var minute=Compact(id);
        var branch=OverseasRoom();
        var abroad=branch?.BranchOrganizationId==id;
        var life=LatestLifecycleRecord(id);
        var closed=IsDissolved(id);
        if(minute==null && !abroad && !closed) return null;
        var members=group.Members.Where(m=>IsCurrentMember(m.Value) && m.Value!=MembershipStatus.Candidate)
            .Select(m=>m.Key).ToHashSet();
        // Count distinct members, not seats sold, and never count private tickets.
        var participants=CommunityEvents.Where(e=>e.OrganizationId==id && e.Outcome?.Result==CommunityEventResult.Completed &&
                e.EventDate<=CurrentDate && CurrentDate.DayNumber-e.EventDate.DayNumber<365)
            .SelectMany(e=>e.Outcome!.Participants)
            .Concat(ArchiveVisits.Where(v=>v.Result==VisitOutcome.Shared && v.Room==id &&
                CurrentDate.DayNumber-v.Day.DayNumber is >=0 and <365).SelectMany(_=>ArchiveVisit.Visitors))
            .Where(members.Contains).Distinct().Count();
        if(closed)
            return new(life!.Type==AssociationUnion.Accepted ? StandPosition.Merged : StandPosition.Dissolved,life.Date,members.Count,participants,false,life.Id);
        StandActivity current;
        if(abroad)
            current=new(StandPosition.DiasporaBased,branch!.FoundedOn,members.Count,participants,false,branch.FoundingHistoryId);
        else
        {
            var start=StandMinutes.AsEnumerable().Reverse().Where(m=>m.Group==id)
                .TakeWhile(m=>m.Result==minute!.Result).Last();
            var since=start.Motion==StandMotion.Opening ? StandCompact.Charters[id].Since : start.On;
            current=new(start.Result,since,members.Count,participants,minute!.Permits(),start.Evidence().Id);
        }
        // A newly formed group becomes established on a second staffed match.
        // A paid reservation and an individual's ticket are neither attendance nor continuity.
        if(current.Position==StandPosition.New)
        {
            var previous=new HashSet<CharacterId>();
            foreach(var game in MatchdayPlans.Where(p=>p.OrganizationId==id && p.Outcome is {Attendees.Count:>=2} &&
                        p.Outcome.ResolvedOn>=current.Since && p.Outcome.ResolvedOn<=CurrentDate)
                    .OrderBy(p=>p.Outcome!.ResolvedOn).ThenBy(p=>p.Id.Value).GroupBy(p=>p.Outcome!.ResolvedOn))
            {
                var delivered=game.FirstOrDefault(p=>previous.Overlaps(p.Outcome!.Attendees));
                if(delivered?.Outcome is {} outcome)
                {
                    current=current with {Position=StandPosition.Active,Since=outcome.ResolvedOn,Evidence=outcome.HistoryId};
                    break;
                }
                foreach(var appearance in game) previous.UnionWith(appearance.Outcome!.Attendees);
            }
        }
        if(LifecycleRecordsOf(id).LastOrDefault(e=>e.Type==OrganizationLifecycle.RevivedHistoryType) is {} revived &&
            revived.Date>current.Since)
            current=current with {Since=revived.Date,Evidence=revived.Id};
        return current;
    }
}
