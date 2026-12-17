using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidatePortfolioLessons(WorldState world,int version)
    {
        var records=world.History.Where(r=>r.Type=="CareerCommitment" &&
            r.Description?.StartsWith("Personal lesson / ",StringComparison.Ordinal)==true).ToList();
        if(world.Career is not { } career ||
           !career.Commitments.Any(c=>c.Kind==CareerCommitmentKind.Mentor && c.Subject!=null))
        {
            if(version==PortfolioLessonVersion || records.Count!=0)
                throw new InvalidDataException("A private lesson has lost its source.");
            return;
        }
        if(version<PortfolioLessonVersion) throw new InvalidDataException("Unsupported private lesson.");
        var used=new HashSet<Guid>();
        var skills=new HashSet<(CharacterId,CharacterSkill)>();
        var examples=career.PracticeSamples().ToLookup(x=>x.Source.Value);
        CareerCommitment? retirement=null;
        foreach(var item in career.Commitments)
        {
            if(item.Kind==CareerCommitmentKind.Retire) retirement=item;
            if(item.Kind==CareerCommitmentKind.ReturnToActivity) retirement=null;
            if(item.Kind!=CareerCommitmentKind.Mentor || item.Subject is not { } id) continue;
            if(retirement==null || item.OrganizationId is not { } group || retirement.OrganizationId!=group ||
               item.Counterpart is not { } pupil || item.Hours!=2 || !used.Add(id) ||
               examples[id].ToArray() is not [var work] || work.Day>=item.On ||
               work.Client.HasValue && work.Client!=group ||
               work.Field==PracticeField.TicketArchive && !world.Characters[career.CharacterId].Skills.Contains(CharacterSkill.Logistics) ||
               work.Field==PracticeField.Volunteer && career.PracticeSamples().Count(s=>s.Field==PracticeField.Volunteer &&
                   s.Client==group && s.Day<item.On)<2 ||
               !skills.Add((pupil,work.Skill)) || world.Characters[pupil].Age(item.On)<18 ||
               !world.Characters[pupil].Skills.Contains(work.Skill))
                throw new InvalidDataException("A lesson needs the actual earlier work, recipient and retirement.");
            var proof=work.Lesson(career,retirement.RecordId,group,pupil,item.On);
            if(proof.Id!=item.RecordId || records.RemoveAll(r=>r.Id==proof.Id && r.Description==proof.Description &&
                r.RestrictedTo is {Count:0} && r.Provenance==proof.Provenance)!=1)
                throw new InvalidDataException("Lesson receipt changed.");
        }
        if(records.Count!=0) throw new InvalidDataException("Unlinked lesson.");
    }
}
