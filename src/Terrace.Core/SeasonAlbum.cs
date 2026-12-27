namespace Terrace.Core;

public enum AlbumPageKind { Charter, Celebration, Display, Issue, Object, Witness, Gate, Attendance }
public sealed record AlbumPage(AlbumPageKind Kind,DateOnly Day,EventId Source);

/// <summary>Compact index into the group's existing evidence. Preserving an
/// edition fixes the cover and sequence. Nothing in it grants a new display right.</summary>
public sealed record SeasonAlbum(OrganizationId Owner,int Year,bool Birthday,AlbumPage[] Pages)
{
    public const string Bound="GroupAlbumBound";
    public static SeasonAlbum? Assemble(WorldState w,OrganizationId owner,int year,bool birthday)
    {
        if(year is <1 or >9999 || year>w.CurrentDate.Year || !w.Organizations.ContainsKey(owner)) return null;
        var origin=FoundingDay.For(w,owner);
        var since=new DateOnly(year,1,1);
        var end=year==w.CurrentDate.Year?w.CurrentDate:new DateOnly(year,12,31);
        var pages=new List<AlbumPage>();
        if(birthday)
        {
            if(origin==null || year<=origin.Founded.Year) return null;
            var age=year-origin.Founded.Year;
            var date=origin.Founded.AddYears(age);
            if(age!=1 && age%5!=0 || date>w.CurrentDate) return null;
            since=origin.Founded;
            end=date;
            pages.Add(new(AlbumPageKind.Charter,since,origin.Source));
        }
        bool Within(DateOnly day)=>day>=since && day<=end;
        var days=w.CommunityEvents.Where(s=>s.OrganizationId==owner && s.Outcome!=null &&
            (Within(s.EventDate) || birthday && s.EventDate.DayNumber-end.DayNumber is >=0 and <=7))
            .ToDictionary(s=>s.SchedulingHistoryId);
        foreach(var h in w.History.Where(h=>AnniversaryOffer.Tagged(h)))
        {
            if(!days.TryGetValue(h.Id,out var session) || session.Outcome!.Result!=CommunityEventResult.Completed) continue;
            if(birthday && origin!.Next(session.ScheduledOn)==end) end=session.EventDate;
            if(Within(session.EventDate))
                pages.Add(new(AlbumPageKind.Celebration,session.EventDate,session.Outcome.HistoryId));
        }
        var displays=w.Choreographies.Where(c=>c.OrganizationId==owner && c.Cancellation==null &&
                c.Outcome is {Result:not ChoreographyResult.NotDisplayed,OrganizerParticipants.Count:>0} show && Within(show.ResolvedOn))
            .Select(c=>c.Outcome!).OrderBy(c=>c.ResolvedOn).ThenBy(c=>c.HistoryId.Value).ToArray();
        if(displays.Length>0)
        {
            var best=displays.MaxBy(c=>c.Quality??0)!;
            foreach(var show in new[]{displays[0],best,displays[^1]}.DistinctBy(c=>c.HistoryId))
                pages.Add(new(AlbumPageKind.Display,show.ResolvedOn,show.HistoryId));
        }
        var items=w.Collectibles.Where(p=>p.OwnerId==owner && Within(p.AcquiredOn)).OrderBy(p=>p.AcquiredOn).ThenBy(p=>p.Id.Value);
        if(items.FirstOrDefault() is { } piece) pages.Add(new(AlbumPageKind.Object,piece.AcquiredOn,piece.HistoryId));
        var issues=w.FanzineIssues.Where(i=>i.OrganizationId==owner && Within(i.PublishedOn));
        if(issues.OrderByDescending(i=>i.Copies).ThenBy(i=>i.PublishedOn).ThenBy(i=>i.Id.Value).FirstOrDefault() is { } issue)
            pages.Add(new(AlbumPageKind.Issue,issue.PublishedOn,issue.HistoryId));
        if(w.OldEnd is {Refit:{Reopened:{ } id} gate} site && site.First.Group==owner && Within(gate.Due()))
            pages.Add(new(AlbumPageKind.Gate,gate.Due(),id));
        var voices=w.History.Where(h=>h.Type==StandInterview.FiledKind && Within(h.Date) && h.RestrictedTo?.Contains(owner)==true);
        foreach(var voice in voices.TakeLast(2)) pages.Add(new(AlbumPageKind.Witness,voice.Date,voice.Id));
        if(w.MatchdayPlans.Where(p=>p.OrganizationId==owner && p.Outcome is {Attendance:>0} visit && Within(visit.ResolvedOn))
            .Select(p=>p.Outcome!).OrderByDescending(o=>o.Attendance).ThenBy(o=>o.ResolvedOn).ThenBy(o=>o.HistoryId.Value)
            .FirstOrDefault() is { } largest)
            pages.Add(new(AlbumPageKind.Attendance,largest.ResolvedOn,largest.HistoryId));
        if(pages.Count==0) return null;
        return new(owner,year,birthday,pages.OrderBy(p=>p.Day).ThenBy(p=>p.Kind).ThenBy(p=>p.Source.Value).ToArray());
    }

    public const string CelebrationBound="AnniversaryAlbumBound";

    public bool CanBind(DateOnly on)=>Year<on.Year && (!Birthday || on.Year>Year+1 || on.DayOfYear>7);
    public HistoricalEvent Paper(DateOnly on,EventId cover)
    {
        if(!CanBind(on) || !Pages.Any(p=>p.Source==cover)) throw new InvalidOperationException("The album is still open or the cover is unavailable.");
        var title=Birthday?CelebrationBound:Bound;
        var line=FormattableString.Invariant($"{Year:0000} · {(Birthday?"Anniversary":"Season")} · {Pages.Length} sources");
        Guid[] references=[Owner.Value,cover.Value,..Pages.Select(p=>p.Source.Value)];
        var seal=ArtBrief.Seal(FormattableString.Invariant(
            $"album/1/{title}/{Year}/{on.DayNumber}/")+string.Join("/",references.Select(k=>k.ToString("N"))));
        return new(new(seal),on,title,line,references){RestrictedTo=[Owner],Provenance=DataProvenance.Simulated};
    }

    public static int FiledYear(HistoricalEvent paper)=>paper.Description is {Length:>=4} text &&
        int.TryParse(text[..4],out int year)?year:0;
    public HistoricalEvent? Binding(WorldState w)=>w.History.FirstOrDefault(e=>e.Type==(Birthday?CelebrationBound:Bound) &&
        e.RelatedEntityIds.FirstOrDefault()==Owner.Value && FiledYear(e)==Year);
}
