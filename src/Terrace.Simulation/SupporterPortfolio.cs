using Terrace.Core;

namespace Terrace.Simulation;

public sealed record PortfolioLesson(OrganizationId Group,CharacterId Pupil,WorkSample Work,DateOnly Day);

public sealed partial class CampaignSimulator
{
    // One session takes the place of ordinary mentorship, including its
    // real hours and shared-event requirement for a subsequent lesson.
    public IReadOnlyList<PortfolioLesson> PortfolioLessons(OrganizationId group)
    {
        var career=ActiveCareer();
        var org=GetOrganization(group);
        var day=_world.CurrentDate;
        var me=career.CharacterId;
        if(career.CurrentRetirement()?.OrganizationId!=group || _world.IsDissolved(group) ||
            !SameCareerClub(career,org) || org.Members.GetValueOrDefault(me)!=MembershipStatus.Veteran ||
            PersonalFreeHours(day)<CareerCommitmentHours(CareerCommitmentKind.Mentor)) return [];
        var used=career.Commitments.Where(c=>c.Kind==CareerCommitmentKind.Mentor && c.Subject.HasValue)
            .Select(c=>c.Subject!.Value).ToHashSet();
        var samples=career.PracticeSamples().Where(x=>x.Day<day && (!x.Client.HasValue || x.Client==group)).ToArray();
        int shifts=samples.Count(s=>s.Field==PracticeField.Volunteer);
        var works=samples.Where(x=>!used.Contains(x.Source.Value) &&
                (x.Field!=PracticeField.TicketArchive || GetCharacter(me).Skills.Contains(CharacterSkill.Logistics)) &&
                (x.Field!=PracticeField.Volunteer || shifts>=2))
            .OrderByDescending(x=>x.Day).ThenBy(x=>x.Source.Value).DistinctBy(x=>x.Field).ToArray();
        if(works.Length==0) return [];
        var lessons=new List<PortfolioLesson>();
        foreach(var (id,role) in org.Members.OrderBy(e=>e.Key.Value))
        {
            if(role is not (MembershipStatus.NewMember or MembershipStatus.RegularMember) || id==me) continue;
            var pupil=GetCharacter(id);
            if(pupil.SteppedBackOn!=null || pupil.Age(day)<18 || pupil.ClubAffinity!=org.ClubId ||
                TieOf(id,me) is not {Known:true,Trust:>=0} || TieOf(me,id) is {Trust:<0} ||
                CareerChoiceBlockedReason(career,CareerCommitmentKind.Mentor,org,id,null)!=null) continue;
            // Do not shortcut a newcomer's own, still active two-match apprenticeship.
            if(IndependentRole.Find(_world,group,id) is { } own && day<=own.End && !pupil.Skills.Contains(own.Interest)) continue;
            foreach(var work in works)
                if(!pupil.Skills.Contains(work.Skill)) lessons.Add(new(group,id,work,day));
        }
        return lessons;
    }

    public CareerCommitment TeachFromPortfolio(PortfolioLesson expected)
    {
        if(!PortfolioLessons(expected.Group).Contains(expected))
            throw new InvalidOperationException("Recheck this example and the learner's availability.");
        var career=ActiveCareer();
        var note=expected.Work.Lesson(career,career.CurrentRetirement()!.RecordId,expected.Group,expected.Pupil,expected.Day);
        const CareerCommitmentKind kind=CareerCommitmentKind.Mentor;
        var session=new CareerCommitment(kind,expected.Day,CareerCommitmentHours(kind),note.Id,expected.Group,
            expected.Pupil,expected.Work.Source.Value);
        _world.History.Add(note);
        career.Commitments.Add(session);
        GetCharacter(expected.Pupil).Skills.Add(expected.Work.Skill);
        MentorCareerSupporter(GetOrganization(expected.Group),career.CharacterId,expected.Pupil);
        UpdateRecognition(career);
        return session;
    }
}
