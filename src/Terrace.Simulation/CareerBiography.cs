using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>Private facts in force immediately after one recorded event. Never use
/// today's residence, work, club or signature to explain an earlier decision.</summary>
public sealed record BiographyMoment(EventId Source,DateOnly Day,int Order,int Age,string Residence,
    ClubId Club,PersonalEmployment Employment,string Nickname,bool PublicName,bool Retired,
    CareerAim Goal,string Birthplace,int Portrait,PersonalNames? Names)
{
    // An event-order boundary distinguishes multiple revisions on the same day.
    public int ProfileCount {get;init;}
}

public sealed record DatedProfile(SelfRecord? Legal,SelfRecord? Description,IReadOnlyList<SelfRecord> PublicStatements);

public sealed partial class CampaignSimulator
{
    public void RecordCareerPortrait(int number)
    {
        var career=ActiveCareer();
        var next=new CareerPortrait(career.Portraits?.Count??0,_world.CurrentDate,number);
        if (!CareerPortrait.Available(GetCharacter(career.CharacterId)) ||
            !next.Follows(career,_world.CurrentDate,career.Portraits?.LastOrDefault()))
            throw new InvalidOperationException("Choose a different illustration from the portrait register.");
        var proof=next.Entry(career);
        if (_world.History.Any(h=>h.Id==proof.Id)) throw new InvalidOperationException("Portrait already filed.");
        (career.Portraits??=[]).Add(next);
        _world.History.Add(proof);
    }

    public DatedProfile? PrivateProfileAt(CharacterId reader,BiographyMoment moment)
    {
        if (_world.Career is not { } career || reader!=career.CharacterId || moment.ProfileCount<=0 ||
            career.Descriptions is not { } entries || entries.Count<moment.ProfileCount) return null;
        SelfRecord? legal=null, self=null;
        var seen=new HashSet<CivicTopic>();
        var positions=new List<SelfRecord>();
        for(int i=moment.ProfileCount-1;i>=0;--i)
        {
            var item=entries[i];
            if (item.Day>moment.Day) return null;
            if (item.Particulars!=null) legal??=item;
            if (item.Description!=null) self??=item;
            if (item.View is { } view && seen.Add(view.Topic) && view.Audience==Disclosure.Open)
                positions.Add(item);
        }
        // A pause is a boundary. Never fill gaps from a newer personal card.
        return new(legal?.Particulars?.Closed==true ? null : legal,self,positions);
    }

    // One forward pass through the holder's records. An attendance stamp
    // permits dating the visit, never reading a group's attendance ledger.
    public IReadOnlyDictionary<EventId,BiographyMoment> BiographyOf(CharacterId reader)
    {
        if (_world.Career is not { } career || reader!=career.CharacterId)
            return new Dictionary<EventId,BiographyMoment>();
        var person=GetCharacter(reader);
        var visible=PersonalHistory(reader).Select(h=>h.Id).ToHashSet();
        visible.UnionWith(_world.PassportStamps.Where(s=>s.CharacterId==reader && s.Date>=career.StartedOn)
            .Select(s=>s.HistoryId));
        var changes=career.WorkChanges?.ToDictionary(c=>c.RecordId);
        var signatures=career.Names?.ToDictionary(n=>n.Entry(career).Id);
        var decisions=career.Commitments.Where(c=>c.Kind is CareerCommitmentKind.Retire or CareerCommitmentKind.ReturnToActivity)
            .ToDictionary(c=>c.RecordId);
        var places=career.Moves?.ToDictionary(m=>m.Record);
        var aims=career.Aims?.ToDictionary(a=>a.Record);
        var details=career.Descriptions?.ToDictionary(d=>d.Entry(career).Id);
        int profileCount=0;
        var home=career.Moves?.FirstOrDefault() is { } first ? _world.Cities[first.From].Name : LocalityOf(person);
        var club=person.ClubAffinity;
        var job=career.WorkChanges?.FirstOrDefault()?.Before??career.Employment;
        var portraits=career.Portraits?.ToDictionary(p=>p.Entry(career).Id);
        var portrait=0;
        var goal=CareerAim.None;
        var retired=false;
        var birthplace="";
        PersonalNames? personal=null;
        Nameplate? name=null;
        var record=new Dictionary<EventId,BiographyMoment>();
        var active=false;
        foreach (var e in _world.History.Where(h=>visible.Contains(h.Id)).OrderBy(h=>h.Date))
        {
            if (e.Id==career.StartedId) active=true;
            if (!active || e.Date>_world.CurrentDate) continue;
            if (places?.GetValueOrDefault(e.Id) is { } move) home=_world.Cities[move.To].Name;
            if (changes?.GetValueOrDefault(e.Id) is { } change) job=change.After;
            if (career.Port?.Change is { } side && e.Id==side.Record) club=side.Next;
            if (portraits?.GetValueOrDefault(e.Id) is { } plate) portrait=plate.Number;
            if (signatures?.GetValueOrDefault(e.Id) is { } sign) name=sign;
            if (decisions.GetValueOrDefault(e.Id) is { } decision) retired=decision.Kind==CareerCommitmentKind.Retire;
            if (aims?.GetValueOrDefault(e.Id) is { } aim) goal=aim.Aim;
            if (details?.GetValueOrDefault(e.Id) is { } revision)
            {
                profileCount=revision.Sequence+1;
                if (revision.Description is { } self)
                {
                    birthplace=self.Birthplace;
                    personal=self.PrivateNames;
                }
            }
            record[e.Id]=new(e.Id,e.Date,record.Count,person.Age(e.Date),home,club,job,
                name?.Nickname??"",name?.Public??false,retired,goal,birthplace,portrait,personal){ProfileCount=profileCount};
        }
        return record;
    }
}
