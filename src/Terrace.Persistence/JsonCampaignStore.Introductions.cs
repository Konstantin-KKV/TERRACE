using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateIntroductions(WorldState world,int version)
    {
        var proof=world.History.Where(h=>h.Type=="CareerCommitment" && h.Description==OutingLead.Caption).ToList();
        if(world.Career is not { } c || !c.Commitments.Any(a=>a.Lead!=null || a.Kind==CareerCommitmentKind.Introduction))
        {
            if(version==IntroductionVersion || proof.Count!=0)
                throw new InvalidDataException("A city introduction lost its source.");
            return;
        }
        var noticed=new HashSet<Guid>();
        foreach(var call in c.Commitments.Where(m=>m.Lead!=null || m.Kind==CareerCommitmentKind.Introduction))
        {
            if(version<IntroductionVersion || call.Kind!=CareerCommitmentKind.Introduction || call.Hours!=1 ||
                call.Lead is not { } lead || call.Subject is not { } notice || !noticed.Add(notice) ||
                call.Counterpart is not { } speaker || speaker==lead.Target || lead.Target==c.CharacterId ||
                world.History.FirstOrDefault(e=>e.Id.Value==notice && e.Type==CityOuting.Notice) is not { } row ||
                call.On.DayNumber-row.Date.DayNumber is <0 or >=7 ||
                !row.RelatedEntityIds.Skip(2).Contains(lead.Target.Value) || !row.RelatedEntityIds.Skip(2).Contains(speaker.Value))
                throw new InvalidDataException("Invalid introduction date, source or participant.");
            var earlier=c.Commitments.TakeWhile(m=>m.RecordId!=call.RecordId).ToArray();
            var encounter=earlier.LastOrDefault(m=>m.Counterpart==speaker && m.Kind==CareerCommitmentKind.MeetSupporter);
            if(encounter==null || encounter.OrganizationId!=call.OrganizationId || lead.Prior!=encounter.RecordId ||
               call.On.DayNumber-encounter.On.DayNumber is <1 or >90 ||
               earlier.Any(m=>m.Counterpart==lead.Target && m.Kind==CareerCommitmentKind.MeetSupporter))
                throw new InvalidDataException("An introduction requires a recent first-hand acquaintance.");
            var plan=CityOuting.Read(row);
            var expected=lead.Entry(c,plan,call.On,encounter);
            if(OutingLead.From(world,plan,encounter,lead.Target)!=lead || expected.Id!=call.RecordId ||
                proof.RemoveAll(e=>CityOuting.Same(e,expected))!=1)
                throw new InvalidDataException("Private introduction lost its original claim or audience.");
        }
        if(proof.Count!=0) throw new InvalidDataException("Unlinked introduction.");
    }
}
