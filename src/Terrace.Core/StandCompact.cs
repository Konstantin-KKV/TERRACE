using System.Security.Cryptography;
using System.Text;

namespace Terrace.Core;

public enum StandPosition { Active, Boycotting, Dormant, Recovering, New, Divided, DiasporaBased, Dissolved, Merged }
public enum StandMotion { Opening, Archive, Volunteers, JointCall }
public enum StandVoice { Hold, Document, Return }

/// <summary>Fictional opening declarations. The four letters are public positions at the
/// founding meeting, indexed by authored member ID. They never come from a demographic.</summary>
public sealed record StandCompact(int Slot,DateOnly Since,StandPosition Position,string Voices)
{
    public const string Circuit="terrace-berezina";
    public const string Blocked="The council has no mandate for organized attendance. Personal tickets are separate.";
    public static readonly DateOnly Epoch=new(2026,7,1);
    public OrganizationId Group => new(Guid.Parse($"20000000-0000-0005-0000-{Slot:x12}"));
    public CharacterId Founder(int i) => new(Guid.Parse($"30000000-0000-0005-0000-{Slot*100+i:x12}"));
    public static IReadOnlyDictionary<OrganizationId,StandCompact> Charters => StandOrigins.Charters;

    public StandVoice Voice(CharacterId id)
    {
        for(int i=0;i<4;i++)
            if(id==Founder(i)) return Voices[i] switch { 'H'=>StandVoice.Hold,'D'=>StandVoice.Document,_=>StandVoice.Return };
        return StandVoice.Document;
    }

    public StandMinute Opening() => new(Group,Epoch,StandMotion.Opening,Position,null,0,0,false);
}

public sealed partial record StandMinute(OrganizationId Group,DateOnly On,StandMotion Motion,StandPosition Result,
    CommunityEventId? Source,int For,int Against,bool Restricted)
{
    public const string Record="StandCompactMinute";
    public bool Permits() => Result is StandPosition.Active or StandPosition.New;

    // All contributors speak for themselves. A recorder joins a second, voluntary call
    // only after a recovery period. Ties leave the original decision in force.
    public StandMinute Review(CommunityEvent meeting,DateOnly on,StandMotion motion,bool restricted,
        StandBallot? reply=null)
    {
        var charter=StandCompact.Charters[Group];
        var present = meeting.Outcome!.Participants;
        if (reply != null && (reply.Group != Group || reply.Meeting != meeting.Id ||
            !present.Contains(reply.Member) || reply.Signed > on || !Enum.IsDefined(reply.Answer)))
            throw new InvalidOperationException("The response belongs to a different hearing.");
        var voices=present.Where(member => member != reply?.Member).Select(charter.Voice).ToList();
        var yes=voices.Count(v=>v==StandVoice.Return ||
            v==StandVoice.Document && Result==StandPosition.Recovering && !restricted);
        var no=voices.Count(v=>v==StandVoice.Hold);
        if (reply?.Answer == StandOpinion.Reopen) yes++;
        if (reply?.Answer == StandOpinion.Wait) no++;
        var agreed=motion==StandMotion.Volunteers && yes>no && yes>=(restricted ? 3 : 2);
        var result=agreed ? Result==StandPosition.Recovering ? StandPosition.Active : StandPosition.Recovering : Result;
        return new(Group,on,motion,result,meeting.Id,yes,no,restricted) { Reply = reply?.Evidence().Id };
    }

    public bool MatchesRecord(HistoricalEvent paper)
    {
        if (paper.Type != Record || paper.Date != On || paper.Provenance != DataProvenance.Simulated ||
            paper.RestrictedTo?.SequenceEqual([Group]) != true) return false;
        var proof = Evidence();
        return paper.Id == proof.Id && paper.Description == proof.Description &&
            paper.RelatedEntityIds.SequenceEqual(proof.RelatedEntityIds);
    }

    public HistoricalEvent Evidence()
    {
        var c=StandCompact.Charters[Group];
        var text=Motion==StandMotion.Opening
            ? FormattableString.Invariant($"Group register · {Result} since {c.Since:yyyy-MM-dd} · {c.Voices}")
            : FormattableString.Invariant($"Story evening · {Motion} · {For} willing, {Against} hold · threshold {(Restricted ? 3 : 2)} · {Result}");
        var refs=new List<Guid>{Group.Value};
        if(Source is { } source) refs.Add(source.Value);
        else refs.AddRange(Enumerable.Range(0,4).Select(i=>c.Founder(i).Value));
        if(Pair is { } pair)
        {
            refs.AddRange([pair.Founder.Value,pair.Volunteer.Value,pair.Arrival.Value,pair.Earlier.Value]);
            text+=$" · {pair.Founder.Value:N} + {pair.Volunteer.Value:N} · {pair.Arrival.Value:N} · {pair.Earlier.Value:N}";
        }
        if (Reply is { } signed)
        {
            refs.Add(signed.Value);
            text += $" · signed {signed.Value:N}";
        }
        var input=FormattableString.Invariant($"Berezina/1/{On:yyyy-MM-dd}/{Group.Value}/{Source?.Value}/{text}");
        var id=new EventId(new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(input)).AsSpan(0,16)));
        return new(id,On,Record,text,refs){RestrictedTo=[Group],Provenance=DataProvenance.Simulated};
    }
}

public sealed partial class WorldState
{
    private readonly List<StandMinute> _standMinutes=[];
    public IReadOnlyList<StandMinute> StandMinutes => _standMinutes;
    // A fictional association starts with either a pair or a three-person delegation.
    // In the latter scenario a documented local season earns next year's two-person rule.
    public bool ThirdWitness(OrganizationId id,DateOnly on) =>
        RandomSeed%3==1 && CommunityEvents.Count(e=>e.OrganizationId==id && e.Kind==CommunityEventKind.Culture &&
            e.EventDate.Year==on.Year-1 && e.Outcome?.Result==CommunityEventResult.Completed)<2;
    private readonly Dictionary<OrganizationId,StandMinute> _standDecisions=[];
    public StandMinute? Compact(OrganizationId id) => _standDecisions.GetValueOrDefault(id);
    public void FileMinute(StandMinute entry,bool restore=false)
    {
        _standMinutes.Add(entry);
        _standDecisions[entry.Group]=entry;
        if(!restore) History.Add(entry.Evidence());
    }
    public bool CollectivePaused(OrganizationId id) => Compact(id) is { } minute && !minute.Permits()
        || OverseasRoom()?.BranchOrganizationId==id;
    public bool TakesGroupPlace(OrganizationId id,CharacterId person,DateOnly? on=null)
    {
        if(Compact(id) is not { } entry) return OverseasRoom()?.BranchOrganizationId!=id;
        if(!entry.Permits()) return false;
        var voice=StandCompact.Charters[id].Voice(person);
        if(voice==StandVoice.Hold) return false;
        if(entry.Source is not { } meeting) return true;
        if (!entry.Restricted && VolunteerEvenings.Any(e => e.Group == id && e.Member == person &&
                e.Reply is { Accepted:true } reply && reply.On <= (on ?? CurrentDate))) return true;
        return (voice==StandVoice.Return || !entry.Restricted) &&
            CommunityEvents.Any(m=>m.Id==meeting && m.Outcome!.Participants.Contains(person));
    }
}
