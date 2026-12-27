using Terrace.Core;

namespace Terrace.Simulation;

public enum TimelineDomain { Person, Group, Club, City }
public sealed record TimelineSubject(TimelineDomain Domain,Guid Id,string Name);

/// <summary>Observer-specific references into the existing archive. No duplicate
/// descriptions or chronology. Unnamed participants and current home addresses
/// do not become historical facts by inference.</summary>
public sealed partial class ArchiveTimeline
{
    private readonly Dictionary<TimelineSubject,HashSet<EventId>> _subjects=new();
    private readonly Dictionary<EventId,HashSet<TimelineSubject>> _contexts=new();
    public IEnumerable<TimelineSubject> Subjects=>_subjects.Keys;
    public IEnumerable<TimelineSubject> Context(EventId id)=>_contexts.TryGetValue(id,out var set) ? set : [];
    public bool Matches(EventId id,TimelineSubject subject)=>_subjects.TryGetValue(subject,out var set) && set.Contains(id);

    private void Link(EventId id,TimelineSubject subject)
    {
        if(!_subjects.TryGetValue(subject,out var events)) _subjects[subject]=events=[];
        if(!_contexts.TryGetValue(id,out var context)) _contexts[id]=context=[];
        if(events.Add(id)) context.Add(subject);
    }

    internal ArchiveTimeline(WorldState world,OrganizationId viewer,Func<HistoricalEvent,OrganizationId,bool> visible)
    {
        var fixtures=world.Fixtures.ToDictionary(f=>f.Id.Value);
        var cities=world.Cities.Values.ToLookup(c=>c.Name,StringComparer.Ordinal);
        var editors=world.FanzineIssues.Where(i=>i.EditorId!=null).ToDictionary(i=>i.HistoryId,i=>i.EditorId!.Value);
        var venues=world.CommunityEvents.ToDictionary(e=>e.Id.Value);
        var branches=world.RegionalBranches.ToDictionary(b=>b.FoundingHistoryId);
        void City(EventId id,CityId city)
        {
            if(world.Cities.TryGetValue(city,out var town)) Link(id,new(TimelineDomain.City,city.Value,town.Name));
        }
        void Local(EventId id,string name)
        {
            if(cities[name].Take(2).ToArray() is [{ } known]) City(id,known.Id);
            else if(!cities.Contains(name)) Link(id,new(TimelineDomain.City,Guid.Empty,name));
        }
        void Club(EventId id,ClubId key)
        {
            if(world.Clubs.TryGetValue(key,out var club)) Link(id,new(TimelineDomain.Club,key.Value,club.Name));
        }

        foreach(var e in world.History)
        {
            if(!visible(e,viewer)) continue;
            if(e.Type=="OrganizationRelationshipChanged") continue;
            if(branches.TryGetValue(e.Id,out var branch)) Local(e.Id,branch.Locality);
            foreach(var key in e.RelatedEntityIds)
            {
                if(key==Guid.Empty) continue;
                if(world.Organizations.TryGetValue(new(key),out var group))
                {
                    Link(e.Id,new(TimelineDomain.Group,key,group.Name));
                    Club(e.Id,group.ClubId);
                }
                else if(world.Characters.TryGetValue(new(key),out var person))
                {
                    // A private vote may refer to a participant without disclosing their identity.
                    if(e.Description.Contains(person.Name,StringComparison.Ordinal) ||
                         e.Type==StandInterview.FiledKind && e.RelatedEntityIds.Skip(3).Take(2).Contains(key) ||
                         editors.TryGetValue(e.Id,out var editor) && editor==person.Id ||
                         e.Type is AnniversaryEdition.Shown or AnniversaryEdition.Missed && e.RelatedEntityIds.ElementAtOrDefault(3)==key)
                        Link(e.Id,new(TimelineDomain.Person,key,person.Name));
                }
                else if(world.Clubs.ContainsKey(new(key))) Club(e.Id,new(key));
                else if(world.Cities.ContainsKey(new(key))) City(e.Id,new(key));
                else if(world.Venues.TryGetValue(new(key),out var ground)) City(e.Id,ground.CityId);
                else if(fixtures.TryGetValue(key,out var match))
                {
                    Club(e.Id,match.HomeClubId);
                    Club(e.Id,match.AwayClubId);
                    if(world.GroundIdOf(match) is { } site && world.Venues.TryGetValue(site,out var venue))
                        City(e.Id,venue.CityId);
                }
                else if(venues.TryGetValue(key,out var session)) Local(e.Id,session.Locality);
            }
        }
    }
}

public sealed record TimelineFilter(TimelineSubject? Subject=null,string? Type=null,bool Oldest=false)
{
    public bool Active=>Subject!=null || Type!=null || Oldest;
    public bool Includes(VisibleHistoryEntry item,ArchiveTimeline? timeline) =>
        (Type==null || item.Type==Type) && (Subject==null || timeline?.Matches(item.Id,Subject)==true);

    public static (DateOnly Start,DateOnly End)? Interval(string text)
    {
        if(text.Length!=22 || text[10..12]!="..") return null;
        static bool Date(string part,out DateOnly date)=>DateOnly.TryParseExact(part,"yyyy-MM-dd",
            System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out date);
        return Date(text[..10],out var first) && Date(text[12..],out var last) ? (first,last) : null;
    }
}

public sealed partial class CampaignSimulator
{
    public ArchiveTimeline Timeline(OrganizationId observer)
    {
        GetOrganization(observer);
        return new(_world,observer,IsHistoryVisibleTo);
    }
}
