using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateInterestSessions(WorldState world,int version)
    {
        var career=world.Career;
        var entries=world.History.Where(h=>h.Type=="CareerCommitment" &&
            h.Description?.StartsWith(InterestSession.Prefix,StringComparison.Ordinal)==true).ToArray();
        var rows=career?.InterestSessions;
        var required=rows!=null || career?.Aims?.Any(a=>a.Aim>CareerAim.Return)==true;
        if (version<InterestVersion && required || version==InterestVersion && !required ||
            rows is {Count:0} || entries.Length!=(rows?.Count??0))
            throw new InvalidDataException("A private interest needs its original goal and meeting.");
        if (career==null || rows==null) return;
        var order=world.History.Select((h,i)=>(h.Id,i)).ToLookup(a=>a.Id,a=>a.i);
        int At(EventId id)=>order[id].Count()==1 ? order[id].First() : -1;
        var examples=career.InterestExamples().ToArray();
        var commitments=career.Commitments.ToLookup(c=>c.RecordId);
        var previous=new List<InterestSession>();
        foreach (var (session,entry) in rows.Zip(entries))
        {
            if (session?.Work is not {First:not null,Latest:not null} || !InterestSession.Related(session.Field) ||
                session.Day>world.CurrentDate || session.Day<career.StartedOn || previous.LastOrDefault()?.Day>=session.Day ||
                session.Meeting!=entry.Id || entry.Date!=session.Day || At(entry.Id)<0 ||
                entry.Provenance!=DataProvenance.Simulated || entry.RestrictedTo is not {Count:0} ||
                !world.Characters.TryGetValue(session.Contact,out var contact) || contact.Age(session.Day)<18 ||
                !InterestSession.Interested(contact,session.Field) || world.Characters[career.CharacterId].Age(session.Day)<18 ||
                commitments[entry.Id].ToArray() is not [var meeting] ||
                meeting!=new CareerCommitment(CareerCommitmentKind.MeetSupporter,session.Day,InterestSession.Hours,
                    session.Meeting,session.Circle,session.Contact,null))
                throw new InvalidDataException("Invalid private interest meeting or contact.");
            var proof=session.Entry(career);
            var active=career.Aims?.LastOrDefault(a=>At(a.Record)>=0 && At(a.Record)<At(entry.Id));
            if (proof.Id!=entry.Id || proof.Description!=entry.Description ||
                !entry.RelatedEntityIds.SequenceEqual(proof.RelatedEntityIds) ||
                active==null || active.Record!=session.Plan || active.Aim!=session.Field || active.On>session.Day ||
                previous.Any(s=>s.Plan==session.Plan || s.Field==session.Field &&
                    session.Day.DayNumber-s.Day.DayNumber<InterestSession.DaysBetween) ||
                PersonalCareer.PairFor(session.Field,session.Day,examples,previous)!=session.Work ||
                At(session.Work.First.Source)<0 || At(session.Work.Latest.Source)<0 ||
                At(session.Work.First.Source)>=At(entry.Id) || At(session.Work.Latest.Source)>=At(entry.Id))
                throw new InvalidDataException("A private meeting requires two distinct earlier works and a current direction.");
            previous.Add(session);
        }
    }
}
