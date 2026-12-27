using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum LeavingStance { KeepInTouch, Colleague, NeedsRepair }

/// <summary>Prior meetings belong to the old organization. The private line can
/// survive a new primary club. The public workshop credit needs separate consent.</summary>
public sealed record LeavingContact(EventId Exit,CharacterId Peer,OrganizationId Former,EventId LastMeeting,
    EventId? Service,DateOnly Day,EventId? Declaration,bool ThankGroup)
{
    public const string Evidence="PrivateLeavingContact", Thanks="WorkshopFarewell";
    public const int Window=14;
    [JsonIgnore] public int Hours=>ThankGroup?2:1;
    public HistoricalEvent Entry(PersonalCareer c,bool publicCopy=false)
    {
        if(publicCopy && (!ThankGroup || Service==null)) throw new InvalidOperationException("No group credit was agreed.");
        var ids=new List<Guid>{c.CharacterId.Value,Peer.Value,Former.Value,Exit.Value};
        if(publicCopy) ids.Add(Service!.Value.Value);
        else
        {
            ids.Add(LastMeeting.Value);
            if(Service is { } shift) ids.Add(shift.Value);
            if(Declaration is { } change) ids.Add(change.Value);
        }
        var type=publicCopy?Thanks:Evidence;
        var key=FormattableString.Invariant($"terrace/goodbye/1/{type}/{c.StartedId.Value:N}/{Day.DayNumber}/{ThankGroup}/")+
            string.Join("/",ids.Select(id=>id.ToString("N")));
        return new(new EventId(new Guid(CupPartners.Draw(key).AsSpan(0,16))),Day,type,
            publicCopy?"A supporter acknowledged the former member's workshop shift.":
                ThankGroup?"Workshop":"Private",ids) {RestrictedTo=publicCopy?[Former]:[],Provenance=DataProvenance.Simulated};
    }

    public static IEnumerable<(LeavingContact Record,bool Close)> Contacts(PersonalCareer c,CareerCommitment exit,DateOnly day)
    {
        if(exit.Kind!=CareerCommitmentKind.Resign || exit.OrganizationId is not { } group ||
            day.DayNumber-exit.On.DayNumber is <1 or >Window ||
            exit.Reason==DepartureReason.TimeAway && day.DayNumber-exit.On.DayNumber<=DepartureNote.QuietDays)
            yield break;
        var earlier=c.Commitments.TakeWhile(m=>m.RecordId!=exit.RecordId).Where(m=>m.OrganizationId==group).ToArray();
        var work=exit.Reason is DepartureReason.Independent or DepartureReason.Mandate ? null :
            earlier.LastOrDefault(m=>m.Kind==CareerCommitmentKind.HelpGroup &&
            exit.On.DayNumber-m.On.DayNumber<=90)?.RecordId;
        var change=c.Port?.Change is { } switched && switched.Day<=day && switched.Day>=exit.On ? switched.Record : (EventId?)null;
        foreach(var talks in earlier.Where(m=>m.Kind==CareerCommitmentKind.MeetSupporter && m.Counterpart!=null)
            .GroupBy(m=>m.Counterpart!.Value).OrderByDescending(g=>g.Last().On).ThenBy(g=>g.Key.Value))
        {
            var last=talks.Last();
            if(exit.On.DayNumber-last.On.DayNumber>90) continue;
            bool close=talks.Select(m=>m.On).Distinct().Take(2).Count()==2 ||
                c.WitnessPages?.Any(w=>w.Reader==talks.Key && w.Joint && w.Day<exit.On)==true;
            if(!close && exit.Reason==DepartureReason.Independent) continue;
            yield return (new(exit.RecordId,talks.Key,group,last.RecordId,work,day,change,false),close);
        }
    }
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<LeavingContact>? Farewells {get;set;}
}
