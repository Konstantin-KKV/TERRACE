namespace Terrace.Core;

/// <summary>A joint issue is available only to the original artist of that exact display.
/// The buyer of a later revision does not inherit the original collaboration.</summary>
public sealed record JointCover(EventId Brief, StandDesignId Design, EventId Performance,
    CharacterId Partner, int OpeningReach)
{
    public const decimal Fraction = .25m;
    public const string PaymentCategory = "Personal: Joint cover share";

    public static JointCover? Offer(WorldState world, PersonalCareer career, FixtureId fixture)
    {
        if (career.DesignCommissions?.SingleOrDefault(j => j.Terms.Fixture==fixture) is not
            {Closure: {Result:ArtResult.Accepted, Share: not null, Drawing: { } design} close,
             Terms: {Contributor: { } partner} terms} job || terms.Artist!=career.CharacterId ||
            partner==career.CharacterId) return null;
        var show=world.Choreographies.SingleOrDefault(c=>c.FixtureId==fixture && c.OrganizationId==terms.Client &&
            c.Design?.DesignId==design && c.Design.Revision==1 && c.Outcome?.Result==ChoreographyResult.Complete);
        if (show?.Outcome is not { } result || result.ResolvedOn < close.On ||
            !result.OrganizerParticipants.Contains(partner) ||
            !world.StandDesigns.Any(d=>d.Id==design && d.DesignerId==career.CharacterId && d.OwnerId==terms.Client))
            return null;
        // The small stall can reach the returning crew on its opening day only.
        return new(job.Brief,design,result.HistoryId,partner,Math.Min(3,result.OrganizerParticipants.Count));
    }

    public FinancialTransaction? Share(PersonalCareer owner,PrintEntry entry)
    {
        if (entry.Revenue<=0) return null;
        return new(PressBook.Key(owner.StartedId,entry.Fixture,entry.Day,"JointCover/"+entry.Action).Value,
            entry.Day,entry.Revenue*Fraction,IndependentPublication.Account(owner),
            Partner.Value.ToString(),PaymentCategory);
    }
}
