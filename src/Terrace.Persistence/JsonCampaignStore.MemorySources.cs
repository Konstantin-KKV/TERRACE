using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateMatchMemorySources(WorldState w, int version)
    {
        var career=w.Career;
        var pages=career?.Keepsakes?.Where(k=>k.Source!=null).ToArray() ?? [];
        if (pages.Any(k=>k.Source!.Kind==MatchMemoryKind.ReturnVisit)
                ? version<ReturnVisitVersion : version==ReturnVisitVersion)
            throw new InvalidDataException("A linked return visit needs both dated stamps.");
        if (pages.Length==0 && version==MemorySourceVersion || pages.Length>0 && version<MemorySourceVersion ||
            w.History.Count(e=>e.Type==MatchMemorySource.Evidence)!=pages.Length)
            throw new InvalidDataException("Incomplete annotated match memory.");
        if (pages.Length==0) return;
        var owner=career!.CharacterId;
        var valid=MatchMemorySource.AvailableForPages(w,owner,pages.Select(k=>k.FixtureId).ToHashSet()).ToHashSet();
        var needed=pages.SelectMany(k=>new[] {k.HistoryId,k.Source!.Stamp,k.Source.Score,k.Source.Record}).ToHashSet();
        var rows=new Dictionary<EventId,int>();
        for (int i=0;i<w.History.Count;i++)
        {
            var e=w.History[i];
            if ((e.Type==MatchMemorySource.Evidence || needed.Contains(e.Id)) && !rows.TryAdd(e.Id,i))
                throw new InvalidDataException("Duplicate passport source.");
        }
        foreach (var note in pages)
        {
            var source=note.Source!;
            if (note.Kind!=PassportKeepsakeKind.MatchMemory || note.FixtureId!=source.Fixture ||
                !valid.Contains(source) || !rows.TryGetValue(note.HistoryId,out int filed) ||
                new[] {source.Stamp,source.Score,source.Record}.Any(id=>!rows.TryGetValue(id,out int at) || at>=filed) ||
                w.History[filed].RestrictedTo is not {Count:0})
                throw new InvalidDataException("The personal page does not match an earlier verified event.");
            var proof=source.Filing(owner,note);
            if (!rows.TryGetValue(proof.Id,out int pos) || pos!=filed+1 ||
                w.History[pos] is not { RestrictedTo.Count:0 } mark ||
                mark.Date!=proof.Date || mark.Description!=proof.Description || mark.Type!=proof.Type ||
                mark.Provenance!=proof.Provenance || !mark.RelatedEntityIds.SequenceEqual(proof.RelatedEntityIds))
                throw new InvalidDataException("Private match note attribution was altered.");
        }
    }
}
