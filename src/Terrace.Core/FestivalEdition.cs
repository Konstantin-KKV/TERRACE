namespace Terrace.Core;

public enum FestivalRun { First, Repeat, Renewed, Resumed, Interrupted }

/// <summary>One calendar edition per pair and activity. A rematch can switch
/// grounds but cannot lengthen the annual run. A failed meeting still has a page.</summary>
public sealed record FestivalEdition(EventId Source,OrganizationId Host,DateOnly On,
    FestivalRun Stage,int Held,int Seasons,EventId? Previous,EventId? LastPlayed,bool Moved,int AudienceChange)
{
    public static IReadOnlyDictionary<EventId,FestivalEdition> Register(WorldState world)
    {
        var editions=new Dictionary<EventId,FestivalEdition>();
        var candidates=world.InternationalPrograms.Where(p=>p.PartnerId!=null && p.Outcome!=null &&
            p.Festival?.Result!=null && p.Outcome.On<=world.CurrentDate).ToArray();
        if (candidates.Length==0) return editions;
        var proofs=world.History.Where(h=>h.Type==SupporterFestival.Finished && h.RestrictedTo==null &&
            h.Provenance==DataProvenance.Simulated).ToLookup(h=>h.Id);
        foreach (var group in candidates.GroupBy(p=>
        {
            var a=p.OrganizerId.Value;
            var b=p.PartnerId!.Value.Value;
            return (p.Festival!.Kind,Pair:a.CompareTo(b)<0 ? (a,b) : (b,a));
        }))
        {
            int held=0,streak=0,attendance=0;
            FestivalEdition? previous=null,played=null;
            DateOnly anchor=default;
            foreach (var trip in group.OrderBy(p=>p.Outcome!.On).ThenBy(p=>p.Id.Value))
            {
                var result=trip.Festival!.Result!;
                var day=trip.Outcome!.On;
                if (proofs[result.Record].ToArray() is not [var report] || report.Date!=day ||
                    !report.RelatedEntityIds.SequenceEqual(trip.Festival.Report(trip,result).RelatedEntityIds)) continue;
                var host=trip.Kind==InternationalProgramKind.VisitAbroad ? trip.PartnerId!.Value : trip.OrganizerId;
                bool served=result.State==FestivalState.Held && result.Hosts.Length!=0 && result.Guests.Length!=0;
                var audience=result.Hosts.Length+result.Guests.Length;
                FestivalRun stage;
                if (!served)
                {
                    stage=FestivalRun.Interrupted;
                    streak=0;
                }
                else
                {
                    held++;
                    if (played==null) stage=FestivalRun.First;
                    else if (streak==0 || day.Year>played.On.Year+1 || day.DayNumber-played.On.DayNumber>550)
                        stage=FestivalRun.Resumed;
                    else stage=day.Year==anchor.Year || day.DayNumber-anchor.DayNumber<180
                        ? FestivalRun.Repeat : FestivalRun.Renewed;
                    if (stage!=FestivalRun.Repeat) anchor=day;
                    if (stage is FestivalRun.Resumed or FestivalRun.First) streak=1;
                    else if (stage==FestivalRun.Renewed) streak++;
                }
                var entry=new FestivalEdition(result.Record,host,day,stage,held,streak,previous?.Source,played?.Source,
                    served && played!=null && played.Host!=host,served && played!=null ? audience-attendance : 0);
                editions.Add(entry.Source,entry);
                previous=entry;
                if (served) { played=entry; attendance=audience; }
            }
        }
        return editions;
    }
}
