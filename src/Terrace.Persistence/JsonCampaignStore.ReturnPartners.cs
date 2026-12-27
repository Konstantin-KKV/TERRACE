using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // Current membership and trust may have changed. Verify the actual ordered
    // lesson, return and first shift instead of replaying today's eligibility.
    private static void ValidateReturnPartners(WorldState world,int version)
    {
        var entries=world.History.Where(r=>r.Type==ReturnPartner.Evidence).ToList();
        if(world.Career is not { } career || !career.Commitments.Any(a=>a.Partner!=null))
        {
            if(version==ReturnPartnerVersion || entries.Count!=0)
                throw new InvalidDataException("The joint shift has lost its workshop record.");
            return;
        }
        if(version<ReturnPartnerVersion) throw new InvalidDataException("Unsupported joint shift.");
        CareerCommitment? back=null;
        var lessons=new Dictionary<EventId,CareerCommitment>();
        foreach(var work in career.Commitments)
        {
            if(work.Partner is { } partner)
            {
                if(work.Kind!=CareerCommitmentKind.HelpGroup || work.Hours!=3 || partner.Cost is not (1 or 2) ||
                    back==null || back.RecordId!=partner.Return || work.OrganizationId!=back.OrganizationId ||
                    work.On.DayNumber-back.On.DayNumber>=ReturnPartner.Window ||
                    !lessons.TryGetValue(partner.Lesson,out var lesson) || lesson.OrganizationId!=work.OrganizationId ||
                    lesson.Counterpart!=partner.Pupil || lesson.On>=work.On ||
                    career.Commitments.TakeWhile(a=>a.RecordId!=work.RecordId).Any(a=>a.On==work.On && a.Counterpart==partner.Pupil))
                    throw new InvalidDataException("The shared shift needs a prior lesson during this break.");
                var proof=partner.Entry(career,work);
                if(entries.RemoveAll(r=>r.Id==proof.Id && r.Date==work.On && r.Description==proof.Description &&
                    r.RestrictedTo is {Count:0} && r.Provenance==proof.Provenance &&
                    r.RelatedEntityIds.SequenceEqual(proof.RelatedEntityIds))!=1)
                    throw new InvalidDataException("Missing or altered joint shift.");
            }
            if(work.Kind==CareerCommitmentKind.Retire) { back=null; lessons.Clear(); }
            if(work.Kind==CareerCommitmentKind.Mentor && work.Subject!=null && back==null)
                lessons[work.RecordId]=work;
            if(work.Kind==CareerCommitmentKind.ReturnToActivity) back=work;
            if(work.Kind==CareerCommitmentKind.HelpGroup) back=null;
        }
        if(entries.Count!=0) throw new InvalidDataException("Orphan joint shift.");
    }
}
