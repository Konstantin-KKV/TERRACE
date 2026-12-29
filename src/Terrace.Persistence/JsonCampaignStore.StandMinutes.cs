using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void RestoreStandMinutes(CampaignSnapshot snapshot,WorldState world)
    {
        ValidateStandBallots(snapshot, world);
        var papers=world.History.Where(h=>h.Type==StandMinute.Record).ToList();
        if(snapshot.StandMinutes is not { } entries)
        {
            if (snapshot.VolunteerEvenings != null || snapshot.FormatVersion == VolunteerEveningVersion ||
                world.History.Any(h => IsVolunteerRecord(h.Type))) throw new InvalidDataException("A later signature needs the original minute.");
            if(papers.Count!=0 || snapshot.FormatVersion==StandCompactVersion)
                throw new InvalidDataException("Council minutes are missing.");
            return; // the original country calendar predates this option
        }
        var charters=StandCompact.Charters;
        if(snapshot.FormatVersion<StandCompactVersion || world.CircuitOrigin?.Key!=StandCompact.Circuit ||
            entries.Count<charters.Count || entries.Count!=papers.Count)
            throw new InvalidDataException("The council register has no matching country edition.");
        var meetings=world.CommunityEvents.ToDictionary(e=>e.Id);
        var previous=StandCompact.Epoch;
        for(int i=0;i<entries.Count;i++)
        {
            var m=entries[i];
            if(m==null || !charters.TryGetValue(m.Group,out var charter) || m.On<previous || m.On>world.CurrentDate ||
                !world.Organizations.ContainsKey(m.Group) || !Enumerable.Range(0,4).All(j=>world.Characters.ContainsKey(charter.Founder(j))))
                throw new InvalidDataException("Invalid council or date.");
            previous=m.On;
            if(i<charters.Count)
            {
                if(m!=charter.Opening() || world.Compact(m.Group)!=null)
                    throw new InvalidDataException("Opening declaration changed.");
            }
            else if(world.Compact(m.Group) is not { } prior || prior.Permits() ||
                m.Motion is not (StandMotion.Archive or StandMotion.Volunteers or StandMotion.JointCall) ||
                m.Motion==StandMotion.JointCall && snapshot.FormatVersion<JointCallVersion || m.Source is not { } key ||
                !meetings.TryGetValue(key,out var session) || session.OrganizationId!=m.Group ||
                session.Kind!=CommunityEventKind.Culture || session.Outcome?.Result!=CommunityEventResult.Completed ||
                session.EventDate<=prior.On || m.On.DayNumber-session.EventDate.DayNumber is <14 or >42 ||
                (m.Motion==StandMotion.JointCall
                    ? prior.ReviewWithPair(world,session,m.On,world.ThirdWitness(m.Group,m.On))
                    : prior.Review(session,m.On,m.Motion,world.ThirdWitness(m.Group,m.On),world.StandBallotFor(session.Id)))!=m)
                throw new InvalidDataException("Unsubstantiated council review.");
            var proof=m.Evidence();
            var paper=papers[i];
            if(paper.Id!=proof.Id || paper.Date!=m.On || paper.Description!=proof.Description ||
                paper.Provenance!=DataProvenance.Simulated || paper.RestrictedTo?.SequenceEqual([m.Group])!=true ||
                !paper.RelatedEntityIds.SequenceEqual(proof.RelatedEntityIds))
                throw new InvalidDataException("Missing or altered council record.");
            world.FileMinute(m,true);
        }

        RestoreVolunteers(snapshot, world);
        bool Closed(OrganizationId id,DateOnly day) => charters.ContainsKey(id) &&
            entries.LastOrDefault(m=>m.Group==id && m.On<=day)?.Permits()!=true;
        if(world.MatchdayPlans.Any(p=>Closed(p.OrganizationId,p.ConfirmedOn) ||
            p.Outcome?.Attendees.Any(id=>!world.TakesGroupPlace(p.OrganizationId,id,p.Outcome.ResolvedOn))==true) ||
            world.Choreographies.Any(p=>Closed(p.OrganizationId,p.ConfirmedOn) ||
                p.Partner is { } partner && Closed(partner.OrganizationId,p.ConfirmedOn)))
            throw new InvalidDataException("An organized order contradicts the recorded mandate.");
    }
}
