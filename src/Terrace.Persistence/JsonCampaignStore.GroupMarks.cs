using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // Restore in private receipt order before validating goods. The register
    // and commission histories are independently checked later in this load.
    private static void LoadGroupMarks(CampaignSnapshot snapshot, WorldState world)
    {
        if(snapshot.FormatVersion==ClubPrintVersion && snapshot.GroupMarks?.Exists(m=>m?.ClubPrint!=null)!=true)
            throw new InvalidDataException("A club edition requires its mark.");
        if (snapshot.GroupMarks is not { Count: > 0 } marks)
        {
            if (snapshot.GroupMarks != null || snapshot.FormatVersion == GroupMarkVersion ||
                world.History.Any(h => h.Type == GroupMark.Evidence))
                throw new InvalidDataException("A group mark decision is missing.");
            return;
        }
        if (snapshot.FormatVersion < GroupMarkVersion)
            throw new InvalidDataException("This format does not support group marks.");
        var index = IndexFor(world);
        var attendance=marks.Where(m=>m?.ClubPrint!=null).Select(m=>m!.ClubPrint!.Attendance).ToHashSet();
        var positions = new Dictionary<EventId,int>();
        var decisions = new List<HistoricalEvent>();
        for (int i=0; i<world.History.Count; ++i)
        {
            var h = world.History[i];
            if (h.Type == GroupMark.Evidence) decisions.Add(h);
            if (attendance.Contains(h.Id) || h.Type is GroupMark.Evidence or GoodsRun.Paid or WorkshopEntry.HistoryType or "StandDesignCreated" or "StandDesignRevised")
                positions[h.Id] = i;
        }
        if (decisions.Count != marks.Count) throw new InvalidDataException("Unmatched group mark decision.");
        int At(EventId id) => positions.GetValueOrDefault(id,-1);
        void VerifySource(EventId? mark, EventId receipt)
        {
            if (mark is { } id && (At(id)<0 || At(id)>=At(receipt)))
                throw new InvalidDataException("A printed mark must follow its charter decision.");
        }
        foreach (var run in snapshot.GoodsRuns ?? [])
            if (run != null) VerifySource(run.Proof?.Imprint,run.Receipt);
        foreach (var entry in snapshot.WorkshopProjects ?? [])
            if (entry != null) VerifySource(entry.Proof?.Imprint,entry.Ticket);
        var seen = new HashSet<(EventId,string,DesignColour,DesignColour)>();
        for (int i=0; i<marks.Count; i++)
        {
            var note = decisions[i];
            if (marks[i] is not { Votes.Count: > 0 } m || !Enum.IsDefined(m.Rule) ||
                !GroupMark.ValidName(world,m.Owner,m.Name) || !Enum.IsDefined(m.Field) || !Enum.IsDefined(m.Ink) ||
                m.Field == m.Ink || m.On > world.CurrentDate || i>0 && m.On < marks[i-1].On ||
                m.Previous != world.LastMark(m.Owner,m.ClubPrint!=null)?.Record ||
                m.Version != (world.CurrentMark(m.Owner,m.ClubPrint!=null)?.Version ?? 0)+1 ||
                m.ClubPrint is {} club && (snapshot.FormatVersion<ClubPrintVersion ||
                    world.ClubSource(m.Owner,m.On)!=club ||
                    At(club.Attendance)<0 || At(club.Attendance)>=At(note.Id)) ||
                !seen.Add((m.Edition,m.Name.ToUpperInvariant(),m.Field,m.Ink)) ||
                world.StandDesigns.FirstOrDefault(d => d.Id == m.Design && d.OwnerId == m.Owner) is not { } art ||
                art.DesignerId is { } artist && !world.Characters.ContainsKey(artist) ||
                art.Revisions.LastOrDefault(r => At(r.HistoryId)>=0 && At(r.HistoryId)<At(note.Id)) is not { } cut ||
                cut.HistoryId != m.Edition || cut.Number != m.Revision || cut.SavedOn > m.On ||
                GroupMark.Source(art,cut) != m.Seal ||
                !world.SeparatePrint(m.Owner,m.Design,cut,m.Name,m.ClubPrint!=null) ||
                snapshot.PersonalCareer?.DesignCommissions?.Any(c =>
                    c?.Closure?.Drawing == art.Id) == true)
                throw new InvalidDataException("Unknown source, reused ballot or invalid group mark edition.");

            var first = art.Revisions[0];
            var project = (snapshot.WorkshopProjects ?? []).Where(e => e?.Project == art.Id.Value && !e.Goods).ToArray();
            if (project.Any(e => !e.Filing) ||
                project.LastOrDefault(e => At(e.Ticket)<At(note.Id))?.Action == ProjectAction.Archive ||
                index.History[first.HistoryId] is not [{ Type:"StandDesignCreated", RestrictedTo:null } issued] ||
                issued.Date != first.SavedOn || At(first.HistoryId)>At(cut.HistoryId) ||
                issued.RelatedEntityIds == null || !issued.RelatedEntityIds.SequenceEqual([art.Id.Value,m.Owner.Value,
                    .. art.DesignerId is { } author ? new[]{author.Value} : Array.Empty<Guid>()]) ||
                cut.Number>1 && (index.History[m.Edition] is not [{ Type:"StandDesignRevised", RestrictedTo:null } updated] ||
                    updated.Date!=cut.SavedOn || updated.RelatedEntityIds == null ||
                    !updated.RelatedEntityIds.SequenceEqual([art.Id.Value,m.Owner.Value])))
                throw new InvalidDataException("The emblem is not an active original drawing.");

            // As with a motif hearing, use the actual charter and panel at the
            // vote. Elections and later departures do not invalidate old ink.
            if (m.Votes.Any(v => v == null || !world.Characters.ContainsKey(v.Voter) ||
                    v.Weight is <1 or >10000 || m.Rule!=GovernanceKind.SingleLeader && v.Weight!=1 ||
                    v.Backs && !GroupMark.Contrasts(m.Field,m.Ink)) ||
                m.Votes.Select(v => v.Voter).Distinct().Count()!=m.Votes.Count ||
                !m.Votes.SequenceEqual(m.Votes.OrderBy(v => v.Voter.Value)))
                throw new InvalidDataException("Invalid group mark panel.");
            var total = m.Votes.Sum(v => (long)v.Weight);
            var required = m.Rule switch
            {
                GovernanceKind.Democratic => total/2+1,
                GovernanceKind.CollectiveCouncil => (total*2+2)/3,
                _ => (total+1)/2
            };
            if (total>int.MaxValue || m.Required != required)
                throw new InvalidDataException("Incorrect group mark majority.");
            var expected = m.Entry();
            if (index.History[note.Id].Count!=1 || note.Id!=expected.Id || note.Date!=m.On ||
                note.Description!=expected.Description || note.Provenance!=DataProvenance.Simulated ||
                note.RestrictedTo is not { Count:1 } observers || !observers.Contains(m.Owner) ||
                note.RelatedEntityIds == null || !note.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds))
                throw new InvalidDataException("Missing private authorization for this group mark.");
            world.GroupMarks.Add(m with { Votes=Array.AsReadOnly(m.Votes.ToArray()) });
        }
    }
}
