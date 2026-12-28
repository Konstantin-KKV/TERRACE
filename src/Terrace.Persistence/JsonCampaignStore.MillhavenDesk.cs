using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void LoadDesk(CampaignSnapshot save,WorldState world)
    {
        var papers=world.History.Where(h=>h.Type is MillhavenDesk.Evidence or MillhavenDesk.Reply).ToArray();
        var payments=world.Transactions.Where(t=>t.Category==MillhavenDesk.Account).ToArray();
        int readers=world.Characters.Keys.Count(k=>k==MillhavenDesk.Artist || k==MillhavenDesk.Steward);
        if (save.ReadingDesk is not {} desk)
        {
            if (readers!=0 || papers.Length!=0 || payments.Length!=0 || save.FormatVersion==DeskVersion)
                throw new InvalidDataException("A Millhaven edition is missing.");
            return;
        }
        if (save.FormatVersion<DeskVersion || desk.Filed>world.CurrentDate || readers!=1 ||
            world.CommunityEvents.FirstOrDefault(e=>e.Id==desk.Evening) is not {} night ||
            MillhavenDesk.From(world,desk.Branch,night,desk.Column,desk.Filed)!=(desk with {Payment=default,Nomination=default}) ||
            payments is not [var charge] || charge!=desk.Charge() || charge.Id==Guid.Empty ||
            IndexFor(world).Transactions[charge.Id].Count!=1 || papers.Length!=2)
            throw new InvalidDataException("Unverified Millhaven night or print charge.");
        var applicant=MillhavenDesk.Correspondent(desk.Column);
        if (!world.Characters.TryGetValue(applicant.Id,out var who) || who.BirthDate!=applicant.BirthDate ||
            who.Name!=applicant.Name || who.Provenance!=applicant.Provenance || who.ClubAffinity!=applicant.ClubAffinity ||
            who.Locality!=applicant.Locality || !applicant.Skills.IsSubsetOf(who.Skills) ||
            !world.CharacterBeliefs.Contains(MillhavenDesk.Position(who.Id)) ||
            !world.MembershipCandidacies.Any(c=>c.CharacterId==who.Id && c.OrganizationId==desk.Branch &&
                c.NominatedOn==desk.Filed && c.NominationHistoryId==desk.Nomination && !c.NominatedByNpc) ||
            IndexFor(world).History[desk.Nomination] is not [{Type:"CandidateNominated"} nomination] ||
            nomination.Date!=desk.Filed || !nomination.RelatedEntityIds.Contains(who.Id.Value) ||
            !nomination.RelatedEntityIds.Contains(desk.Branch.Value))
            throw new InvalidDataException("The published correspondent and candidate do not agree.");
        bool Match(HistoricalEvent actual,HistoricalEvent expected) =>
            actual.Id==expected.Id && IndexFor(world).History[actual.Id].Count==1 &&
            actual.Date==expected.Date && actual.Type==expected.Type && actual.Description==expected.Description &&
            actual.Provenance==expected.Provenance && actual.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds);
        int published=world.History.IndexOf(papers[0]);
        if (!Match(papers[0],desk.Paper(night)) || papers[0].RestrictedTo!=null ||
            !Match(papers[1],desk.Application()) || papers[1].RestrictedTo is not {Count:1} owners ||
            owners.Single()!=desk.Branch || world.History.IndexOf(papers[1])!=published+1 ||
            world.History.IndexOf(nomination)>=published ||
            world.History.FindIndex(h=>h.Id==night.Outcome!.HistoryId)>=world.History.IndexOf(nomination))
            throw new InvalidDataException("Wrong reader attribution, publication date or audience.");
        world.ReadingDesk=desk;
    }
}
