using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateSociety(WorldState world,int version)
    {
        const string category="Personal: "+SectionPass.Charge;
        var evidence=world.History.Where(h=>h.Type is SectionPass.Ordered or SectionPass.Played).ToArray();
        var purchases=world.Transactions.Where(t=>t.Category==category).ToArray();
        if (world.Career is not {SectionPasses:{ } passes} career)
        {
            if (version==SocietyVersion || evidence.Length+purchases.Length!=0)
                throw new InvalidDataException("A sporting society ticket lost its owner.");
            return;
        }
        var who=career.CharacterId;
        if (version<SocietyVersion || passes.Count==0 || purchases.Length!=passes.Count ||
            SportingSociety.For(world,world.Characters[who].ClubAffinity) is not { } society)
            throw new InvalidDataException("Invalid section or account.");
        var index=IndexFor(world);
        var dates=new HashSet<DateOnly>();
        var memory=world.Memories.Where(m=>m.CharacterId==who).ToLookup(m=>m.HistoricalEventId);
        var when=world.Fixtures.ToDictionary(f=>f.Id,f=>f.Date);
        var football=career.Trips.Where(t=>!PersonalRefund.Closed(t)).Select(t=>when[t.FixtureId]).ToHashSet();
        var stamped=world.PassportStamps.Where(s=>s.CharacterId==who).Select(s=>when[s.FixtureId]).ToHashSet();
        var receipts=new HashSet<EventId>();
        bool Signed(EventId id,DateOnly date,string type,string summary,params Guid[] links) =>
            receipts.Add(id) && index.History[id] is [{ RestrictedTo.Count:0 } h] && h.Date==date && h.Type==type &&
            h.Description==summary && h.RelatedEntityIds.SequenceEqual(links);
        var on=career.StartedOn;
        for (int i=0; i<passes.Count; i++)
        {
            var p=passes[i];
            if (p==null || p.Bought<on || p.Bought>world.CurrentDate ||
                p.Day.DayNumber-p.Bought.DayNumber is <1 or >SportingSociety.Window ||
                !dates.Add(p.Day) || football.Contains(p.Day) || career.AwayDays?.Any(d=>d.Day==p.Day)==true ||
                career.CourtHours(p.Day)>0 || !society.Sections.Any(s=>s.Game==p.Game && s.Plays(p.Day)))
                throw new InvalidDataException("Invalid section booking date.");
            on=p.Bought;
            var game=society.Fixture(world.RandomSeed,p.Game,p.Day);
            var section=game.Section;
            if (p.Society!=game.Society || p.Match!=game.Id || p.Section!=section.Code ||
                p.Hours!=section.Hours || p.Cost!=section.Price || game.Gate>=section.Capacity ||
                purchases[i]!=new FinancialTransaction(p.Payment,on,-p.Cost,who.Value.ToString(),SectionPass.Charge,category)
                || index.Transactions[p.Payment].Count!=1 ||
                !Signed(p.Receipt,on,SectionPass.Ordered,game.Booking,who.Value,p.Match,p.Payment) ||
                (p.Result!=null)!=(p.Day<=world.CurrentDate))
                throw new InvalidDataException("Invalid sporting society ticket, source or payment.");
            if (p.Result is not { } r) continue;
            var attended=r.Entry==SectionEntry.Present;
            var description=game.Report(r.Entry);
            if (!Enum.IsDefined(r.Entry) || r.Home!=game.Home || r.Away!=game.Away || r.Gate!=game.Gate ||
                (r.Entry==SectionEntry.Football)!=stamped.Contains(p.Day) ||
                !Signed(r.Record,p.Day,SectionPass.Played,description,who.Value,p.Match,p.Receipt.Value) ||
                memory[r.Record].Count()!=(attended ? 1 : 0) ||
                memory[r.Record].Any(m=>m.Date!=p.Day || m.Summary!=description || m.Significance!=(r.Home>r.Away ? 3 : 2)))
                throw new InvalidDataException("Conflicting section attendance, score or memory.");
        }
        if (receipts.Count!=evidence.Length)
            throw new InvalidDataException("Orphan section record.");
    }
}
