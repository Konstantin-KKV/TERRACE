using System.Security.Cryptography;
using System.Text;

namespace Terrace.Core;

public enum PracticeField { TicketArchive, Reporter, Illustrator, Volunteer }

/// <summary>Earned examples, not points. An admission and its notes represent
/// a single visit. Selling the physical stub does not transfer the memory.</summary>
public sealed record WorkSample(PracticeField Field,DateOnly Day,EventId Source,OrganizationId? Client=null)
{
    public CharacterSkill Skill => Field switch
    {
        PracticeField.TicketArchive => CharacterSkill.Logistics,
        PracticeField.Reporter => CharacterSkill.CommunityWork,
        PracticeField.Illustrator => CharacterSkill.CulturalWork,
        PracticeField.Volunteer => CharacterSkill.Mentorship,
        _ => throw new ArgumentOutOfRangeException()
    };

    // A personal lesson does not consume any world random numbers. Include
    // both the break and the evidence so it cannot migrate between careers.
    public HistoricalEvent Lesson(PersonalCareer career,EventId retirement,OrganizationId group,CharacterId pupil,DateOnly day)
    {
        var key=FormattableString.Invariant($"terrace/practice/{career.StartedId.Value:N}/{retirement.Value:N}/{group.Value:N}/{pupil.Value:N}/{day.DayNumber}/{Field}/{Source.Value:N}");
        var hash=SHA256.HashData(Encoding.UTF8.GetBytes(key));
        return new(new EventId(new Guid(hash.AsSpan(0,16))),day,"CareerCommitment",$"Personal lesson / {Field} / {Skill}",
            [career.CharacterId.Value,group.Value,pupil.Value,Source.Value])
            {RestrictedTo=[],Provenance=DataProvenance.Simulated};
    }
}

public sealed partial record PersonalCareer
{
    // One example per paid, completed admission, published report, accepted
    // drawing or distinct week of work. Never count offers, drafts or ranks.
    public IEnumerable<WorkSample> PracticeSamples()
    {
        if(Keepsakes is {Count:>0})
        {
            var paid=Trips.Where(t=>t.Cost>0 && t.Result is PersonalTripResult.Attended or PersonalTripResult.AttendedWithGroup)
                .Select(t=>t.FixtureId).ToHashSet();
            foreach(var k in Keepsakes.Where(k=>k.Kind==PassportKeepsakeKind.TicketCollection && paid.Contains(k.FixtureId)))
                yield return new(PracticeField.TicketArchive,k.FiledOn,k.HistoryId);
        }
        foreach(var report in Press?.Reports ?? [])
            if(report is {Published:{ } issue})
                yield return new(PracticeField.Reporter,issue.Day,issue.Id);
        foreach(var job in DesignCommissions ?? [])
            if(job.Closure is {Result:ArtResult.Accepted,Drawing:not null} proof)
                yield return new(PracticeField.Illustrator,proof.On,proof.Receipt);
        foreach(var shift in Commitments.Where(c=>c.Kind==CareerCommitmentKind.HelpGroup)
                    .DistinctBy(c=>(c.OrganizationId,c.On.DayNumber/7)))
            yield return new(PracticeField.Volunteer,shift.On,shift.RecordId,shift.OrganizationId);
    }
}
