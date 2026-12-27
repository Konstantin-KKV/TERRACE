using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateStandInterviews(WorldState world)
    {
        int charges=world.Transactions.Count(t=>t.Category==StandInterview.Fee);
        if(charges==0 && !world.History.Any(e=>e.Type==StandInterview.FiledKind)) return;
        var index=IndexFor(world);
        var memories=world.Memories.ToLookup(m=>m.Id);
        var plans=world.MatchdayPlans.Where(p=>p.Outcome!=null).ToLookup(p=>p.Outcome!.HistoryId);
        var previous=new Dictionary<EventId,HistoricalEvent>();
        var interviewed=new HashSet<(EventId,CharacterId)>();
        var last=new Dictionary<(OrganizationId,CharacterId),DateOnly>();
        var retired=new Dictionary<(OrganizationId,CharacterId),EventId>();
        foreach(var page in world.History)
        {
            if(page.Type==SeasonOffice.Retired && page.RelatedEntityIds.Count>=2)
                retired[(new(page.RelatedEntityIds.First()),new(page.RelatedEntityIds.ElementAt(1)))]=page.Id;
            if(page.Type!=StandInterview.FiledKind) continue;
            if(StandInterview.Decode(page) is not { } entry || page.Provenance!=DataProvenance.Simulated ||
                page.Date>world.CurrentDate || page.RestrictedTo is not { Count:1 } || !page.RestrictedTo.Contains(entry.Group) ||
                !world.Characters.ContainsKey(entry.Editor) || !world.Characters.ContainsKey(entry.Speaker) ||
                memories[entry.Memory].Take(2).ToArray() is not [{ IsKnown:true } memory] ||
                memory.CharacterId!=entry.Speaker || memory.HistoricalEventId!=entry.Fact ||
                index.History[entry.Fact] is not [{ Type:"MatchdayOutcome" } report] || memory.Date!=report.Date ||
                report.Date.DayNumber+StandInterview.Gap>page.Date.DayNumber ||
                plans[entry.Fact].Take(2).ToArray() is not [{ Outcome:{ } outcome } plan] ||
                plan.OrganizationId!=entry.Group || outcome.ResolvedOn!=memory.Date || !StandInterview.Possible(entry.Focus,plan) ||
                !outcome.Attendees.Contains(entry.Speaker) && !outcome.LeftBehind.Contains(entry.Speaker) ||
                !interviewed.Add((entry.Fact,entry.Speaker)) ||
                (retired.TryGetValue((entry.Group,entry.Speaker),out var date)?date:(EventId?)null)!=entry.Retirement ||
                previous.GetValueOrDefault(entry.Fact)?.Id!=entry.Previous ||
                previous.TryGetValue(entry.Fact,out var earlier) && earlier.Date>=page.Date ||
                last.TryGetValue((entry.Group,entry.Speaker),out var contact) && page.Date.DayNumber-contact.DayNumber<StandInterview.Gap)
                throw new InvalidDataException("A private transcript no longer matches the original witness, date or source.");
            var proof=entry.Paper(memory);
            var paid=entry.Charge(memory);
            if(proof.Id!=page.Id || proof.Description!=page.Description || !proof.RelatedEntityIds.SequenceEqual(page.RelatedEntityIds) ||
                index.Transactions[paid.Id] is not [{ } bill] || paid!=bill)
                throw new InvalidDataException("A private transcript was changed or lost its payment.");
            previous[entry.Fact]=page;
            last[(entry.Group,entry.Speaker)]=page.Date;
            charges--;
        }
        if(charges!=0) throw new InvalidDataException("Unattached transcription fee.");
    }
}
