using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void RestoreSectionPrints(WorldState world,CampaignSnapshot snapshot)
    {
        var orders=snapshot.SectionPrints;
        bool carried=orders?.Any(o=>o?.Carry!=null)==true;
        if (snapshot.FormatVersion<CarriedPrintVersion && carried || snapshot.FormatVersion==CarriedPrintVersion && !carried)
            throw new InvalidDataException("Section copies need a matching carry register.");
        var used=new HashSet<EventId>();
        var originals=new Dictionary<EventId,SectionPrint>();
        var debits=world.Transactions.Where(t=>t.Category==SectionPrint.DebitType ||
            t.Destination?.StartsWith("Section/",StringComparison.Ordinal)==true).ToArray();
        var receipts=world.History.Where(h=>h.Type is SectionPrint.OrderedType or SectionPrint.SettledType).ToArray();
        if (orders==null)
        {
            if (snapshot.FormatVersion==SectionPrintVersion || receipts.Length!=0 || debits.Length!=0)
                throw new InvalidDataException("Section order register missing.");
            return;
        }
        if (snapshot.FormatVersion<SectionPrintVersion || orders.Count==0 || orders.Count!=debits.Length)
            throw new InvalidDataException("Incompatible or unbalanced section register.");
        var index=IndexFor(world);
        var booked=receipts.Where(h=>h.Type==SectionPrint.OrderedType).ToArray();
        if (booked.Length!=orders.Count) throw new InvalidDataException("Missing section orders.");
        var seen=new HashSet<EventId>();
        var duties=new HashSet<(CharacterId,DateOnly)>();
        var workshops=new HashSet<(OrganizationId,DateOnly)>();
        bool Signed(HistoricalEvent proof,OrganizationId owner) =>
            seen.Add(proof.Id) && index.History[proof.Id] is [{ RestrictedTo.Count:1 } saved] &&
            saved.Type==proof.Type && saved.Date==proof.Date && saved.Description==proof.Description &&
            saved.Provenance==proof.Provenance && saved.RestrictedTo.Contains(owner) &&
            saved.RelatedEntityIds!=null && saved.RelatedEntityIds.SequenceEqual(proof.RelatedEntityIds);
        for (int i=0;i<orders.Count;++i)
        {
            var p=orders[i];
            if (p==null || p.Ordered>world.CurrentDate || i>0 && p.Ordered<orders[i-1].Ordered ||
                p.Day.DayNumber-p.Ordered.DayNumber is <2 or >SportingSociety.Window ||
                !world.Organizations.TryGetValue(p.Owner,out var group) ||
                SportingSociety.For(world,group.ClubId) is not { } society ||
                !society.Sections.Any(s=>s.Game==p.Game && s.Plays(p.Day) && p.Day.DayNumber-p.Ordered.DayNumber>=s.PreparationDays) ||
                !world.Characters.TryGetValue(p.Volunteer,out var person) || person.Age(p.Day)<18 ||
                !world.Characters.ContainsKey(p.Signer) || !p.Approved() || p.FootballReserve<0 ||
                !duties.Add((p.Volunteer,p.Day)))
                throw new InvalidDataException("Invalid section mandate or duty.");
            for (int delta=1-SectionPrint.Gap;delta<SectionPrint.Gap;++delta)
                if (p.Day.DayNumber+delta>=0 && p.Day.DayNumber+delta<=DateOnly.MaxValue.DayNumber &&
                    workshops.Contains((p.Owner,p.Day.AddDays(delta))))
                    throw new InvalidDataException("Section workshop already occupied.");
            workshops.Add((p.Owner,p.Day));
            var fixture=society.Fixture(world.RandomSeed,p.Game,p.Day);
            var art=world.StandDesigns.SingleOrDefault(d=>d.Id==p.Design && d.OwnerId==p.Owner)?
                .Revisions.SingleOrDefault(r=>r.Number==p.Revision);
            if (art==null || p.Artwork!=art.HistoryId || art.SavedOn>p.Ordered || !SectionPrint.Original(art) ||
                p.Cells<1 || p.Cells!=SectionPrint.Paper(art) || p.Ticket!=fixture.Section.Price ||
                p.Cost>p.Treasury || p.FootballReserve>p.Treasury-p.Cost ||
                fixture.Id!=p.Match || fixture.Gate>=fixture.Section.Capacity ||
                (p.Result!=null)!=(p.Day<=world.CurrentDate) || p.Result is { } result && !Enum.IsDefined(result))
                throw new InvalidDataException("Invalid section print, date or charge.");
            if (p.Carry is { } copy)
            {
                if (!originals.TryGetValue(copy.Original,out var first) || !used.Add(copy.Original) ||
                    !CarriedPrint.Available(first,p) || copy.Ballot==null || copy.Ballot.Count!=p.Seats ||
                    copy.Ballot.Any(b=>b==null || !world.Characters.ContainsKey(b.Voter) || b.Remake<0) ||
                    copy.Ballot.Select(b=>b.Voter).Distinct().Count()!=p.Seats ||
                    copy.Ballot.Count(b=>b.Supports(p,p.Cost))!=p.Support ||
                    p.Rule==GovernanceKind.SingleLeader && copy.Ballot[0].Voter!=p.Signer)
                    throw new InvalidDataException("Invalid section copy, custody or vote.");
            }
            var proof=p.Evidence(fixture,false);
            if (p.Carry==null && carried && !originals.TryAdd(proof.Id,p))
                throw new InvalidDataException("Duplicate section copy.");
            if (p.Payment()!=debits[i] || index.Transactions[debits[i].Id].Count!=1 || booked[i].Id!=proof.Id ||
                !Signed(proof,p.Owner) || p.Result!=null && !Signed(p.Evidence(fixture,true),p.Owner))
                throw new InvalidDataException("Missing, altered or duplicated section receipt.");
            if (p.Result==SectionDisplay.Shown && (world.FootballOn(group.ClubId,p.Day) || world.CourtDuty(p.Volunteer,p.Day) ||
                world.Career?.CharacterId==p.Volunteer && world.Career.SocietyDay(p.Day)?.Result?.Entry==SectionEntry.Present))
                throw new InvalidDataException("Two events credited the same section delegate.");
            world.SectionPrints.Add(p);
        }
        if (seen.Count!=receipts.Length) throw new InvalidDataException("Orphan section receipt.");
    }
}
