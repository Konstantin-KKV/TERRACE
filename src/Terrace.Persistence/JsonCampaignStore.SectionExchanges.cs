using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateSectionContacts(WorldState world,int version)
    {
        var signals=world.History.Where(h=>h.Type==SectionExchange.Evidence).ToArray();
        if (world.Career is not { SectionFriends:{ } friends } career)
        {
            if (version==SectionContactVersion || signals.Length!=0)
                throw new InvalidDataException("A section exchange lost its ticket holder.");
            return;
        }
        if (version<SectionContactVersion || career.SectionPasses==null || friends.Count==0 || friends.Count!=signals.Length)
            throw new InvalidDataException("Invalid section exchange records.");
        var passes=career.SectionPasses.ToDictionary(t=>t.Match);
        var guests=new Dictionary<CharacterId,SectionExchange>();
        var actions=new HashSet<EventId>((career.CityVisits??[]).Select(v=>v.Meeting));
        var on=career.StartedOn;
        var actor=world.Characters[career.CharacterId];
        var meetings=career.Commitments.ToLookup(c=>c.RecordId);
        var shifts=career.Activities.ToLookup(c=>c.RecordId);
        for (int i=0;i<friends.Count;i++)
        {
            var f=friends[i];
            var note=signals[i];
            if (f==null || !passes.Remove(f.Match,out var p) || p.Result?.Entry!=SectionEntry.Present ||
                p.Game!=f.Game || f.Day.DayNumber-p.Day.DayNumber is <0 or >SectionExchange.Days ||
                f.Day<on || f.Day>world.CurrentDate || f.Contact==actor.Id ||
                !world.Characters.TryGetValue(f.Contact,out var other) || other.Age(f.Day)<18 ||
                !world.Organizations.TryGetValue(f.Circle,out var group) ||
                !SectionExchange.SharesHall(world,actor.ClubAffinity,group.ClubId,p) ||
                (group.ClubId!=actor.ClubAffinity && (other.ClubAffinity!=group.ClubId ||
                    !group.Members.ContainsKey(f.Contact) || world.FootballOn(group.ClubId,f.Day) ||
                    !SectionExchange.Hosts(other,SportingSociety.For(world,group.ClubId)!.Sections.Single(s=>s.Game==p.Game)))) ||
                !actions.Add(f.Action) || note.Date!=f.Day || note.Id!=f.Receipt || note.RestrictedTo is not {Count:0} ||
                note.Description!=SectionExchange.Describe(p,f.Introduction) ||
                !note.RelatedEntityIds.SequenceEqual(SectionExchange.Links(p,actor.Id,f.Contact,f.Circle,f.Action,f.Introduction)))
                throw new InvalidDataException("Invalid dating or parties for a section exchange.");
            on=f.Day;
            guests.TryGetValue(f.Contact,out var last);
            if (last!=null && f.Day.DayNumber-last.Day.DayNumber>=SectionExchange.SeasonDays) last=null;
            if (last==null)
            {
                if (f.Introduction!=null || meetings[f.Action].ToArray() is not [{Kind:CareerCommitmentKind.MeetSupporter,Subject:null,Hours:2} action] ||
                    action.On!=f.Day || action.Counterpart!=f.Contact || action.OrganizationId!=f.Circle)
                    throw new InvalidDataException("Missing the original meeting.");
                if (group.ClubId!=actor.ClubAffinity &&
                    (IndexFor(world).History[f.Action] is not [{ RestrictedTo.Count:0 } meeting] ||
                        !meeting.RelatedEntityIds.SequenceEqual(new[]{actor.Id.Value,group.Id.Value,f.Contact.Value})))
                    throw new InvalidDataException("Cross-club contact must stay in the private diary.");
            }
            else if (last.Receipt!=f.Introduction || last.Introduction!=null || last.Game==p.Game ||
                last.Circle!=f.Circle || last.Day>=p.Day ||
                shifts[f.Action].ToArray() is not [{Kind:PersonalActionKind.Volunteer,Hours:3} shift] || shift.On!=f.Day)
                throw new InvalidDataException("A joint workshop needs an earlier different section and a worked shift.");
            guests[f.Contact]=f;
        }
    }
}
