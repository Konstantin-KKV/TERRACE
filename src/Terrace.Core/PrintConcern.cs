namespace Terrace.Core;

/// <summary>Only the public display and collective response go into the two-desk receipt.</summary>
public sealed record PrintConcern(EventId Display,int Readers,EventId? Neutrality)
{
    // One day for news of a full public edition to reach another desk.
    // The following edition of this work can replace the earlier impression.
    public static EventId? Report(WorldState world,OrganizationId press,DateOnly day)
    {
        if(!world.MotifReviews.Any(m=>m.Owner==press && m.Motion==MotifMotion.Civic &&
            m.Verdict==MotifVerdict.Accepted)) return null;
        var reviews=world.MotifReviews.Where(m=>m.Owner==press && m.Verdict==MotifVerdict.Accepted)
            .ToLookup(m=>(m.Fixture,m.Design,m.Revision));
        var editions=world.Choreographies.Where(c=>c.OrganizationId==press && c.Design!=null &&
            c.Outcome is {Result:ChoreographyResult.Complete,OrganizerParticipants.Count:>0} display &&
            day.DayNumber-display.ResolvedOn.DayNumber is >=1 and <=365)
            .OrderByDescending(c=>c.Outcome!.ResolvedOn).ToArray();
        foreach(var cut in editions)
        {
            var art=cut.Design!;
            var review=reviews[(cut.FixtureId,art.DesignId,art.Revision)].FirstOrDefault();
            if(review==null) continue;
            if(review.Motion==MotifMotion.Civic) return cut.Outcome!.HistoryId;
            if(editions.Any(p=>p.Design!.DesignId==art.DesignId && p.Outcome!.ResolvedOn<cut.Outcome!.ResolvedOn &&
                reviews[(p.FixtureId,art.DesignId,p.Design.Revision)].Any(m=>m.Motion==MotifMotion.Civic)))
                return null;
            if(review.Motion==MotifMotion.Programme && world.MotifReviews.Any(m=>m.Owner==press &&
                m.Fixture==cut.FixtureId && m.Design==art.DesignId && m.Revision==art.Revision &&
                m.Motion==MotifMotion.Civic && m.Verdict==MotifVerdict.Rejected)) return null;
        }
        return null;
    }
}
