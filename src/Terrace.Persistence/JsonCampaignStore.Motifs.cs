using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void RestoreMotifReviews(WorldState world,CampaignSnapshot snapshot)
    {
        var list=snapshot.MotifReviews;
        var credited = list?.Any(m => m?.Reprint != null) == true;
        if (credited ? snapshot.FormatVersion < ReprintVersion : snapshot.FormatVersion == ReprintVersion)
            throw new InvalidDataException("A repeated print needs both earlier performances.");
        var receipts=world.History.Where(h=>h.Type==MotifReview.Evidence).ToArray();
        if ((list?.Count??0)!=receipts.Length || (receipts.Length>0
                ? snapshot.FormatVersion<MotifVersion : snapshot.FormatVersion==MotifVersion))
            throw new InvalidDataException("A motif decision and its receipts disagree.");
        var issues=world.History.Where(h=>h.Type==MotifReview.Issued).ToDictionary(h=>h.Id);
        if (list==null && issues.Count==0) return;
        if (list==null) throw new InvalidDataException("A signed print has no hearing.");
        var history=world.History.Select((h,i)=>(h.Id,i)).ToLookup(t=>t.Id,t=>t.i);
        for (int i=0;i<list.Count;++i)
        {
            var r=list[i];
            var note=receipts[i];
            if (r==null || r.Voices==null || !Enum.IsDefined(r.Motion) || !Enum.IsDefined(r.Rule) ||
                r.Required<=0 || r.Day>world.CurrentDate || i>0 && r.Day<list[i-1].Day ||
                !world.Organizations.ContainsKey(r.Owner) ||
                world.Fixtures.FirstOrDefault(f=>f.Id==r.Fixture) is not { } fixture ||
                fixture.Date<=r.Day || world.GroundIdOf(fixture)!=r.Ground ||
                world.StandDesigns.FirstOrDefault(d=>d.Id==r.Design && d.OwnerId==r.Owner)?.Revisions
                    .FirstOrDefault(c=>c.Number==r.Revision && c.HistoryId==r.Artwork) is not { } cut || cut.SavedOn>r.Day ||
                history[r.Artwork].Count()!=1 || history[note.Id].Count()!=1 ||
                history[r.Artwork].Single()>=history[note.Id].Single())
                throw new InvalidDataException("Unknown source of the motif vote.");
            var last=world.LastReview(r.Owner,r.Fixture,r.Artwork);
            var marks=MotifReview.Visible(cut);
            if (!MotifReview.NeedsVote(marks) || !MotifReview.Host(world,r.Owner,fixture,marks) ||
                r.Motion==MotifMotion.Civic && (!TerraceMandate.Signed(marks) ||
                    !AllowsCivicPrint(world,r.Owner,history[note.Id].Single(),r.Day,history)) ||
                !MotifReview.Allows(last,r.Motion,world.RequiresProgramme(r.Owner)) ||
                last?.Entry().Id!=r.Previous || r.Day<last?.Day ||
                (r.Motion==MotifMotion.Submit)!=(r.Voices.Length==0) ||
                r.Voices.Any(v=>v==null || !Enum.IsDefined(v.Position) || !world.Characters.ContainsKey(v.Voter) ||
                    v.Weight is <1 or >10000 || r.Rule!=GovernanceKind.SingleLeader && v.Weight!=1) ||
                r.Voices.Select(v=>v.Voter).Distinct().Count()!=r.Voices.Length ||
                !r.Voices.SequenceEqual(r.Voices.OrderBy(v=>v.Voter.Value)))
                throw new InvalidDataException("Invalid motif review or panel.");
            if (r.Reprint is { } credit)
            {
                if (credit.Returning is not { Length: > 0 } ||
                    credit.Returning.Any(id => !r.Voices.Any(v => v.Voter == id && v.Position == MotifPosition.Back)) ||
                    ReprintExperience.From(world, r, marks, credit.Returning.ToHashSet()) is not { } actual ||
                    actual.Earlier != credit.Earlier || actual.Explained != credit.Explained ||
                    !actual.Returning.SequenceEqual(credit.Returning))
                    throw new InvalidDataException("A returning carrier or the earlier programme cannot be verified.");
            }
            if (r.Voices.Length>0)
            {
                var total=r.Voices.Sum(v=>(long)v.Weight);
                var threshold=r.Rule switch
                {
                    GovernanceKind.Democratic=>total/2+1,
                    GovernanceKind.CollectiveCouncil=>(total*2+2)/3,
                    _=>(total+1)/2
                };
                if (r.Required!=threshold) throw new InvalidDataException("Invalid motif majority.");
            }
            var expected=r.Entry();
            if (expected.Id!=note.Id || note.Date!=r.Day || note.Description!=expected.Description ||
                note.Provenance!=DataProvenance.Simulated || note.RestrictedTo is not {Count:1} || note.RestrictedTo.Single()!=r.Owner ||
                !note.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds))
                throw new InvalidDataException("Invalid or exposed motif minutes.");
            world.MotifReviews.Add(r);
        }
        foreach (var order in world.Choreographies)
        {
            void Check(StandDesignId design,int revision,EventId receipt,Guid payment,DateOnly day)
            {
                var vote=list.LastOrDefault(r=>r.Fixture==order.FixtureId && r.Owner==order.OrganizationId &&
                    r.Design==design && r.Revision==revision);
                if (vote==null) return; // A legacy order may legitimately predate all hearings.
                var expected=vote.Issuance(receipt,payment,day);
                if (vote.Verdict!=MotifVerdict.Accepted || vote.Day>day ||
                    history[receipt].Count()!=1 || history[vote.Entry().Id].Single()>=history[receipt].Single() ||
                    vote.Motion==MotifMotion.Civic && !AllowsCivicPrint(world,vote.Owner,history[receipt].Single(),day,history) ||
                    !issues.Remove(expected.Id,out var record) || record.Date!=day ||
                    history[expected.Id].Count()!=1 || history[expected.Id].Single()<=history[receipt].Single() ||
                    record.Description!=expected.Description || record.Provenance!=DataProvenance.Simulated ||
                    record.RestrictedTo is not {Count:1} || record.RestrictedTo.Single()!=vote.Owner ||
                    !record.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds))
                    throw new InvalidDataException("No valid motif approval for this order.");
            }
            if (order.Design is { } primary)
                Check(primary.DesignId,primary.Revision,order.ConfirmationHistoryId,order.TransactionId,order.ConfirmedOn);
            if (order.SecondSector is { } second)
                Check(second.Assignment.DesignId,second.Assignment.Revision,second.Receipt,second.Payment,second.OrderedOn);
        }
        if (issues.Count>0) throw new InvalidDataException("An issued print has no receipt.");
    }
}
