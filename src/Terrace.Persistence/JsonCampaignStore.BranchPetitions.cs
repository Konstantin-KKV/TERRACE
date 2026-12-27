using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateBranchPetitions(WorldState world,int version)
    {
        var payments=world.Transactions.Where(t=>t.Category=="Personal: "+BranchPetition.Fee).ToList();
        var proofs=world.History.Where(h=>h.Type=="CareerCommitment" && h.Description==BranchPetition.Caption).ToList();
        if(world.Career is not { } c || !c.Commitments.Any(a=>a.Petition!=null || a.Kind==CareerCommitmentKind.FoundBranch))
        {
            if(version==PetitionVersion || payments.Count+proofs.Count!=0)
                throw new InvalidDataException("A founding meeting lost its applicant.");
            return;
        }
        if(version<PetitionVersion) throw new InvalidDataException("Unsupported founding meeting.");
        var days=new HashSet<DateOnly>();
        foreach(var item in c.Commitments.Where(a=>a.Petition!=null || a.Kind==CareerCommitmentKind.FoundBranch))
        {
            if(item.Kind!=CareerCommitmentKind.FoundBranch || item.Petition is not { } filing ||
               item.OrganizationId is not { } parent || item.Subject is not { } decision || !days.Add(item.On) ||
               item.Hours!=BranchPetition.Hours || !Enum.IsDefined(filing.Terms) ||
               !c.Commitments.Any(s=>s.RecordId==filing.Service && s.Kind==CareerCommitmentKind.HelpGroup &&
                    s.OrganizationId==parent && s.On<item.On && item.On.DayNumber-s.On.DayNumber<=BranchPetition.ServiceDays) ||
               payments.RemoveAll(t=>t.Id==filing.Payment && t.Date==item.On && t.Amount==-BranchPetition.Cost &&
                    t.Source==c.CharacterId.Value.ToString() && t.Destination==BranchPetition.Fee)!=1)
                throw new InvalidDataException("A founding meeting needs the applicant's prior shift, time and payment.");
            if(filing.Branch is { } id)
            {
                if(!world.RegionalBranches.Any(b=>b.BranchOrganizationId==id && b.ParentId==parent &&
                    b.SiteId==filing.Site && b.FoundedOn==item.On && b.FoundingHistoryId.Value==decision &&
                    (b.AutonomyChanges.FirstOrDefault()?.From??b.Autonomy)==filing.Terms) ||
                   !InstitutionRecord(world,new EventId(decision),"BranchFounded",item.On,parent.Value,id.Value,c.CharacterId.Value) ||
                   !world.History.Any(h=>h.Type=="LeadershipSuccession" && h.Date==item.On &&
                       h.RelatedEntityIds.Contains(c.CharacterId.Value) && h.RelatedEntityIds.Contains(id.Value)))
                    throw new InvalidDataException("The successful petition lost its founding meeting or appointment.");
            }
            else if(!world.BranchFoundingAttempts.Any(f=>f.ParentId==parent && f.SiteId==filing.Site &&
                f.Autonomy==filing.Terms && f.LocalLeaderId==c.CharacterId && f.On==item.On &&
                f.HistoryId.Value==decision && (f.Founders<f.FoundersRequired || f.Consent<f.Required)) ||
                !InstitutionRecord(world,new EventId(decision),"BranchFoundingFailed",item.On,parent.Value,c.CharacterId.Value))
                throw new InvalidDataException("The rejected petition lost its decision.");
            var proof=filing.Entry(c,parent,item.On,decision);
            if(proof.Id!=item.RecordId || proofs.RemoveAll(h=>h.Id==proof.Id && h.Date==item.On &&
                h.RestrictedTo is {Count:0} && h.Provenance==proof.Provenance &&
                h.RelatedEntityIds.SequenceEqual(proof.RelatedEntityIds))!=1)
                throw new InvalidDataException("The private meeting record was changed.");
        }
        if(payments.Count+proofs.Count!=0) throw new InvalidDataException("Unlinked branch payment or receipt.");
    }
}
