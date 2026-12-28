using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateSelfRecords(WorldState world, int version)
    {
        var career = world.Career;
        var changes = career?.Descriptions;
        bool familyRead=false;
        if (changes?.Any(r=>r?.Family!=null)==true ? version<FamilyReadingVersion : version==FamilyReadingVersion)
            throw new InvalidDataException("Incompatible family reading.");
        if (changes is { Count: 0 } || changes != null && version < SelfRecordVersion ||
            changes == null && version == SelfRecordVersion)
            throw new InvalidDataException("Incompatible personal reflection register.");
        var extended=changes?.Any(r=>r?.Description?.HasOrigins==true)==true;
        if (extended ? version<FormerHomeVersion : version==FormerHomeVersion)
            throw new InvalidDataException("Incompatible former residence register.");
        if (changes?.Any(r=>r?.Description?.PrivateNames?.HasVariants==true)==true
            ? version<NameSpellingVersion : version==NameSpellingVersion)
            throw new InvalidDataException("Incompatible personal spelling history.");
        var names=changes?.Any(r=>r?.Description?.PrivateNames!=null)==true;
        if (names ? version<PersonalNamesVersion : version==PersonalNamesVersion)
            throw new InvalidDataException("Incompatible personal names.");
        if (changes?.Any(r=>r?.View?.InstructBallot==true)==true
            ? version<BallotInstructionVersion : version==BallotInstructionVersion)
            throw new InvalidDataException("Incompatible personal ballot instructions.");
        PrivateParticulars? previousDetails=null;
        int n = 0;
        var previous = SelfDescription.Blank;
        var beliefs = new Dictionary<CivicTopic,Conviction>();
        var viewsAt=new Dictionary<CivicTopic,int>();
        var reflected=new HashSet<EventId>();
        var visited=new Dictionary<EventId,int>();
        var worked=new Dictionary<EventId,HistoricalEvent>();
        var linked=changes?.Any(c=>c?.Reflection!=null)==true;
        if(linked ? version<SharedReflectionVersion : version==SharedReflectionVersion)
            throw new InvalidDataException("Incompatible shift reflection register.");
        for(int ordinal=0;ordinal<world.History.Count;ordinal++)
        {
            var note=world.History[ordinal];
            if (linked && note.Type==CityVisit.HistoryType) visited[note.Id]=ordinal;
            if (linked && note.Type==CityVisit.FollowUp) worked[note.Id]=note;
            if (note.Type != SelfRecord.Evidence) continue;
            if (career == null || changes == null || n >= changes.Count || changes[n] is not { } entry ||
                entry.Sequence != n || entry.Day < career.StartedOn || entry.Day > world.CurrentDate ||
                n > 0 && entry.Day < changes[n-1].Day || (entry.Description==null?0:1)+(entry.View==null?0:1)+(entry.Particulars==null?0:1)!=1)
                throw new InvalidDataException("Missing, duplicate or out-of-order personal reflection.");
            ++n;
            if (entry.Family is {} family)
            {
                if (familyRead || ordinal==0 || entry.Description==null ||
                    FamilyReading.Preview(world,career!,previous,entry.Day,family.Roots,family.Follow,family.Visit)!=family ||
                    !entry.Description.Same(family.Apply(previous)) ||
                    world.History[ordinal-1] is not {Type:"PersonalActivity",RestrictedTo:{ Count:0 }} visit ||
                    visit.Id!=family.Visit || visit.Date!=entry.Day ||
                    career!.Activities.FirstOrDefault(a=>a.RecordId==visit.Id) is not
                        {Kind:PersonalActionKind.Family,TransactionId:{ } payment,Hours:PersonalCareer.VisitHours} action ||
                    action.On!=entry.Day || !visit.RelatedEntityIds.SequenceEqual(new[]{career.CharacterId.Value,payment}) ||
                    world.History.FindIndex(h=>h.Id==family.Lesson)>=ordinal-1)
                    throw new InvalidDataException("A family reading lost its programme, lesson or paid visit.");
                familyRead=true;
            }
            if (entry.Description is { } data)
            {
                if (!data.ValidFor(world.Characters[career.CharacterId],career) || data.Same(previous))
                    throw new InvalidDataException("Invalid or duplicated self-description.");
                previous = data;
            }
            if (entry.Reflection is { } source)
            {
                if (entry.View is not { } changed || source.Statement==null ||
                    !beliefs.TryGetValue(changed.Topic,out var before) ||
                    !visited.TryGetValue(source.Visit,out var seen) || viewsAt[changed.Topic]>=seen ||
                    !reflected.Add(source.Visit) || !worked.TryGetValue(source.Shift,out var paid) ||
                    paid.Date!=entry.Day || paid.RelatedEntityIds.ElementAt(2)!=source.Visit.Value ||
                    career.CityVisits?.Find(v=>v.Receipt==source.Visit) is not { } encounter ||
                    encounter.Host!=source.Host || encounter.On!=entry.Day ||
                    !SharedReflection.Relevant(encounter.Activity,changed.Topic) ||
                    OpenStatement.Read(world,source.Host,changed.Topic)!=source.Statement ||
                    SharedReflection.Change(before,source.Statement,
                        career.CityVisits.Any(v=>v.Host==source.Host && v.On<entry.Day),source.Choice)!=changed)
                    throw new InvalidDataException("The private reflection lacks a matching shift and earlier disagreement.");
            }
            if (entry.View is { } view)
            {
                if (!view.Valid() || beliefs.GetValueOrDefault(view.Topic)==view)
                    throw new InvalidDataException("Invalid or duplicated opinion.");
                viewsAt[view.Topic]=ordinal;
                beliefs[view.Topic] = view;
            }
            if (entry.Particulars is { } details)
            {
                if (version<PrivateParticularsVersion || !details.Follows(previousDetails))
                    throw new InvalidDataException("Invalid private particulars revision.");
                previousDetails=details;
            }
            var expected = entry.Entry(career);
            if (note.Id != expected.Id || note.Date != expected.Date || note.Description != expected.Description ||
                note.Provenance != expected.Provenance || note.RestrictedTo is not { Count: 0 } ||
                !note.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds))
                throw new InvalidDataException("An owner-only personal reflection receipt has changed.");
        }
        if (previousDetails==null && version==PrivateParticularsVersion ||
            previousDetails is {Closed:false} && !previousDetails.Matches(career!.Identity))
            throw new InvalidDataException("Private particulars do not match the filed record.");
        if (n != (changes?.Count ?? 0)) throw new InvalidDataException("Missing reflection receipt.");
    }
}
