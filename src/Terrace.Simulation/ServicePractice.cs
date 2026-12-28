using Terrace.Core;

namespace Terrace.Simulation;

// Only dates and the teacher may leave the simulation. A shared result gives
// no right to inspect the rest of the crew or the group's private business.
public sealed record ServicePractice(OrganizationId Group,CharacterId Teacher,CharacterSkill Skill,
    DateOnly On,DateOnly First,DateOnly Latest,int Days,EventId Opening,EventId Source,bool HasTime)
{
    public CrewTask? Task { get; init; }
}

public sealed partial class CampaignSimulator
{
    public IReadOnlyList<ServicePractice> ServicePractices()
    {
        var career = ActiveCareer();
        var actor = GetCharacter(career.CharacterId);
        var day = _world.CurrentDate;
        if (day == DateOnly.MinValue || HasSteppedBack(career) || actor.Age(day) < 18
            || !career.Commitments.Any(c => c.Kind == CareerCommitmentKind.MeetSupporter)) return [];
        var used = _world.History.Where(h => h.Type == ServiceRecord.Lesson)
            .Select(h => h.RelatedEntityIds.ElementAt(2)).ToHashSet();
        var opportunities = new List<ServicePractice>();
        foreach (var group in CareerOrganizations())
        {
            if (_world.IsDissolved(group.Id) || LocalityOf(actor) != LocalityOf(group)) continue;
            var voters = VotingMembers(group).ToHashSet();
            if (!voters.Contains(actor.Id)) continue;
            var meetings = GuestInvitations(career,group);
            foreach (var record in ServiceRecord.ForTeam(_world,group.Id,day.AddDays(-1)))
            {
                var id = record.Member;
                if (actor.Skills.Contains(record.Skill) || id == actor.Id || used.Contains(id.Value)
                    || meetings.TryGetValue(id,out var invite) && invite.Block is null or GuestInvitation.Later or GuestInvitation.Declined
                    || !voters.Contains(id) || !record.WorkedTogether(actor.Id)
                    || !ServiceRecord.HadMeeting(career,group.Id,id,day)
                    || TieOf(id,actor.Id) is not { Known: true, Trust: > 0 }
                    || TieOf(actor.Id,id) is not { Known: true, Trust: > 0 }) continue;
                var teacher = GetCharacter(id);
                if (teacher.Age(day) < 18 || teacher.SteppedBackOn != null || !teacher.Skills.Contains(record.Skill)
                    || teacher.ClubAffinity != actor.ClubAffinity || LocalityOf(teacher) != LocalityOf(group)
                    || career.Commitments.Any(c => c.On == day && c.Counterpart == id)) continue;
                var first = record.Days[0];
                var last = record.Days[^1];
                opportunities.Add(new(group.Id,id,record.Skill,day,first.Day,last.Day,record.Days.Count,
                    first.Source,last.Source,PersonalFreeHours(day) >= CareerCommitmentHours(CareerCommitmentKind.MeetSupporter))
                    { Task=record.SharedTask(actor.Id) });
            }
        }
        return opportunities;
    }

    public void AttendServicePractice(ServicePractice expected)
    {
        if (!expected.HasTime || !ServicePractices().Contains(expected))
            throw new InvalidOperationException("Recheck this invitation.");
        var career = ActiveCareer();
        var actor = career.CharacterId;
        var teacher = expected.Teacher;
        var group = expected.Group;
        const CareerCommitmentKind kind = CareerCommitmentKind.MeetSupporter;
        if (CareerChoiceBlockedReason(career,kind,GetOrganization(group),teacher,null) is { } problem)
            throw new InvalidOperationException(problem);

        var text = $"{Name(teacher)} taught {Name(actor)} {expected.Skill} using their joint work.";
        var meeting = AddPersonalHistory("CareerCommitment",text,actor.Value,group.Value,teacher.Value);
        career.Commitments.Add(new(kind,expected.On,CareerCommitmentHours(kind),meeting.Id,group,teacher,null));
        var receipt = AddPersonalHistory(ServiceRecord.Lesson,text,actor.Value,group.Value,teacher.Value,
            meeting.Id.Value,expected.Opening.Value,expected.Source.Value);
        GetCharacter(actor).Skills.Add(expected.Skill);
        ShiftPersonalTie(actor,teacher,4,2,true);
        ShiftPersonalTie(teacher,actor,3,2,true);
        AddMemories([actor,teacher],receipt,text,4,true);
    }
}
