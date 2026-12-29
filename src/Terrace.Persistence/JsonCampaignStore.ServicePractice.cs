using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateServicePractice(WorldState world)
    {
        var index = IndexFor(world);
        var lessons = world.History.Where(h => h.Type == ServiceRecord.Lesson).ToArray();
        // A private witness appointment has its own letter and separate receipt.
        var readers=(world.Career?.Responses??[]).Where(r=>r?.Meeting!=null).Select(r=>r.Meeting!.Value).ToHashSet();
        // A meeting around two pieces of work is checked against its own dated source pair.
        readers.UnionWith((world.Career?.InterestSessions??[]).Where(s=>s!=null).Select(s=>s.Meeting));
        // The private meeting between different football circles belongs to its
        // paid section ticket. The hall and both parties are checked after circuit binding.
        if (world.Career is {SectionFriends:not null} fan)
            foreach (var visit in fan.SectionFriends)
                if (visit is {Introduction:null} && world.Organizations.TryGetValue(visit.Circle,out var circle)
                    && world.Characters[fan.CharacterId].ClubAffinity!=circle.ClubId && !readers.Add(visit.Action))
                    throw new InvalidDataException("A hall exchange cannot reuse a private appointment.");
        if(world.Career is {Folios:not null} holder)
            readers.UnionWith(holder.Folios.Where(f=>f!=null).Select(f=>f.Entry(holder).Id));
        // Each private conversation has exactly one purpose. A comparison of
        // two match programmes is validated against both grounds and the original meeting.
        foreach (var swap in world.Career?.CityExchanges ?? [])
            if (swap == null || !readers.Add(swap.Action))
                throw new InvalidDataException("A city exchange cannot reuse a private appointment.");
        // A signed copy is checked against its own editor, stock and day.
        foreach (var visit in world.Career?.Commitments ?? [])
            if (visit?.Copy != null && !readers.Add(visit.RecordId))
                throw new InvalidDataException("A reader cannot reuse another private appointment.");
        foreach (var visit in world.Career?.Commitments ?? [])
            if (visit?.Reunion != null && !readers.Add(visit.RecordId))
                throw new InvalidDataException("A reunion cannot reuse a private appointment.");
        var meetings = (world.Career?.Commitments ?? []).Where(c => c.Kind == CareerCommitmentKind.MeetSupporter
            && c.Subject == null && !readers.Contains(c.RecordId) && index.History[c.RecordId] is [{ RestrictedTo.Count: 0 }]).ToArray();
        if (meetings.Length != lessons.Length)
            throw new InvalidDataException("A private service meeting needs one practice record.");
        var teachers = new HashSet<CharacterId>();
        var subjects = new HashSet<CharacterSkill>();
        foreach (var lesson in lessons)
        {
            if (world.Career is not { } career || lesson.RestrictedTo is not { Count: 0 }
                || lesson.Id.Value == Guid.Empty || index.History[lesson.Id].Count != 1 || lesson.Date == DateOnly.MinValue
                || lesson.RelatedEntityIds.ToArray() is not [var who,var team,var teacher,var source,var first,var last]
                || career.CharacterId.Value != who || !teachers.Add(new(teacher))
                || meetings.SingleOrDefault(m => m.RecordId.Value == source) is not { Hours: 2 } meeting
                || meeting.On != lesson.Date || meeting.OrganizationId?.Value != team || meeting.Counterpart?.Value != teacher
                || !index.History[meeting.RecordId].Single().RelatedEntityIds.SequenceEqual([who,team,teacher])
                || !ServiceRecord.HadMeeting(career,new(team),new(teacher),lesson.Date)
                || ServiceRecord.ForTeam(world,new(team),lesson.Date.AddDays(-1)).FirstOrDefault(t => t.Member.Value == teacher
                    && t.Days[0].Source.Value == first && t.Days[^1].Source.Value == last) is not { } record
                || !record.WorkedTogether(career.CharacterId) || !subjects.Add(record.Skill)
                || !world.Characters[career.CharacterId].Skills.Contains(record.Skill)
                || !world.Characters[record.Member].Skills.Contains(record.Skill))
                throw new InvalidDataException("Unproven service practice or duplicate skill.");
            var memories = world.Memories.Where(m => m.HistoricalEventId == lesson.Id).ToArray();
            if (memories.Length != 2 || !memories.Select(m => m.CharacterId.Value).ToHashSet().SetEquals([who,teacher])
                || memories.Any(m => m.Date != lesson.Date || !m.IsKnown || m.Significance != 4))
                throw new InvalidDataException("A service practice needs both participants' memories.");
        }
    }
}
