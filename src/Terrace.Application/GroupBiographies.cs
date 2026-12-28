using Terrace.Core;

namespace Terrace.Application;

public enum BiographyWork { Service, Journey, Artwork, Editing, Teaching, Curation, Volunteer }
public sealed record BiographySource(EventId Record,DateOnly Day,BiographyWork Work,CharacterId? Pupil=null,CrewTask? Role=null);
public sealed record GroupBiography(CharacterId Person,IReadOnlyList<BiographySource> Evidence,DateOnly? Retired)
{
    public int Days=>Evidence.Select(p=>p.Day).Distinct().Count();

    /// <summary>For members of the group only. Annual nominations already check
    /// performances, crews, displayed versions and actual distribution. A win
    /// adds no extra day. Never project later work into a past volume.</summary>
    public static IReadOnlyList<GroupBiography> Through(WorldState world,OrganizationId owner,
        SupporterYearbook book,DateOnly through)
    {
        if(book.Personal || owner!=world.SelectedOrganizationId || world.Career?.IsPersonalMode==true ||
            !world.Organizations.TryGetValue(owner,out var group) || !Fiction(group.Provenance)) return [];
        var work=new Dictionary<CharacterId,Dictionary<EventId,BiographySource>>();
        var retired=new Dictionary<CharacterId,DateOnly>();
        static bool Fiction(DataProvenance p)=>p is DataProvenance.Fictional or DataProvenance.Simulated;
        void Note(CharacterId person,BiographySource proof)
        {
            if(proof.Day>through || !world.Characters.TryGetValue(person,out var credited) || !Fiction(credited.Provenance)) return;
            if(!work.TryGetValue(person,out var sources)) work[person]=sources=[];
            if(!sources.TryGetValue(proof.Record,out var prior) || prior.Work==BiographyWork.Service)
                sources[proof.Record]=proof;
        }
        foreach(var year in book.Years.Where(y=>y<=through.Year))
            foreach(var entry in book.Edition(year,HonoursScope.Members))
            {
                if(entry.Group!=owner || entry.Contributor is not { } member) continue;
                var kind=entry.Category switch
                {
                    Distinction.Travel=>BiographyWork.Journey,
                    Distinction.Creator=>BiographyWork.Artwork,
                    Distinction.Editor=>BiographyWork.Editing,
                    _=>BiographyWork.Service
                };
                foreach(var proof in entry.Evidence) Note(member,new(proof.Source,proof.Day,kind));
            }

        foreach(var shift in EventTeam.Credits(world,owner,through))
        {
            var id=shift.Job.Worker;
            if(work.TryGetValue(id,out var sources) && sources.TryGetValue(shift.Project,out var original) &&
                original.Work==BiographyWork.Service)
            {
                sources.Remove(shift.Project);
                Note(id,new(shift.Report,shift.Day,BiographyWork.Volunteer,Role:shift.Job.Task));
            }
        }

        foreach(var e in world.History)
        {
            if(e.Date>through || e.Provenance!=DataProvenance.Simulated || e.RestrictedTo is not { Count:1 } ||
                !e.RestrictedTo.Contains(owner)) continue;
            var refs=e.RelatedEntityIds;
            if(e.Type==SeasonOffice.Retired && refs.Count>=2 && refs.First()==owner.Value)
                retired[new(refs.ElementAt(1))]=e.Date;
            else if(e.Type==StandHandover.Taught && refs.Count==5 && refs.ElementAt(1)==owner.Value)
                Note(new(refs.ElementAt(3)),new(e.Id,e.Date,BiographyWork.Teaching,new(refs.ElementAt(4))));
            else if(e.Type==CommunityHosting.Learned && refs.Count==6 && refs.First()==owner.Value)
                Note(new(refs.ElementAt(5)),new(e.Id,e.Date,BiographyWork.Teaching,new(refs.ElementAt(4))));
            else if(e.Type==AnniversaryEdition.Shown && refs.Count==7 && refs.ElementAt(1)==owner.Value)
                Note(new(refs.ElementAt(3)),new(e.Id,e.Date,BiographyWork.Curation));
        }

        // Use the same span and distinct-day floor as the service register.
        // Entries are alphabetical, never a ranking of people.
        var result=new List<GroupBiography>();
        foreach(var (person,receipts) in work)
        {
            var sources=receipts.Values.OrderBy(e=>e.Day).ThenBy(e=>e.Record.Value).ToArray();
            if(sources.Length<3 || sources[^1].Day.DayNumber-sources[0].Day.DayNumber<365 ||
                sources.Select(s=>s.Day).Distinct().Take(3).Count()<3 ||
                !sources.Any(s=>s.Work!=BiographyWork.Journey)) continue;
            result.Add(new(person,sources,retired.TryGetValue(person,out var on)?on:null));
        }
        return result.OrderBy(p=>world.Characters[p.Person].Name,StringComparer.Ordinal).ThenBy(p=>p.Person.Value).ToArray();
    }
}
