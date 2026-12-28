using Terrace.Core;

namespace Terrace.Simulation;

public enum StandPractice { Unsettled, Neutral, IndividualHearing, Campaigning }
public enum DisplayStatement { Appeal, Compromise, Artwork }
public sealed record PublishedEdition(OrganizationId Owner,DateOnly Day,EventId Report,bool Appeal,EventId? Earlier,DateOnly? Then);
public sealed record PublicDisplay(DateOnly Day,EventId Record,DisplayStatement Kind);
public sealed record StandRecord(StandPractice Practice,bool Divided,int Appeals,int Compromises,PublicDisplay? Latest);

public sealed partial class CampaignSimulator
{
    public readonly record struct PublicBalance(int Against,int For,int Neutral,int Unknown);

    public PublicBalance MemberViews(OrganizationId owner,CivicTopic topic)
    {
        int against=0,forIt=0,neutral=0,unknown=0;
        foreach (var voter in VotingMembers(GetOrganization(owner)))
        {
            switch(new CivicProfile(_world,voter).Opinion(topic).Statement()?.Direction)
            {
                case -1: ++against; break;
                case 1: ++forIt; break;
                case 0: ++neutral; break;
                default: ++unknown; break;
            }
        }
        return new(against,forIt,neutral,unknown);
    }

    // An order, a vote, an incomplete print or a guest crew working alone cannot
    // establish what the stand itself has put before the public.
    private DisplayStatement? DisplayedPosition(Choreography display)
    {
        if (display.Outcome is not { Result:ChoreographyResult.Complete,OrganizerParticipants.Count:>0 } ||
            display.Design is not { } art) return null;
        var review=_world.MotifReviews.LastOrDefault(m=>m.Owner==display.OrganizationId &&
            m.Fixture==display.FixtureId && m.Design==art.DesignId && m.Revision==art.Revision &&
            m.Verdict==MotifVerdict.Accepted);
        if (review?.Motion==MotifMotion.Civic) return DisplayStatement.Appeal;
        if (review == null) return null;
        if (review is { Motion:MotifMotion.Programme, Previous:{ } previous } &&
            _world.MotifReviews.Any(m=>m.Owner==display.OrganizationId && m.Fixture==display.FixtureId &&
                m.Design==art.DesignId && m.Revision==art.Revision && m.Motion==MotifMotion.Civic &&
                m.Verdict==MotifVerdict.Rejected && m.Entry().Id==previous)) return DisplayStatement.Compromise;

        // A later public edition of the same work can drop its appeal without a
        // defeated vote. Unrelated flags, a private revision or a paid order
        // cannot undo what spectators saw. No compromise bonus is earned.
        if (!_world.MotifReviews.Any(m=>m.Owner==display.OrganizationId && m.Design==art.DesignId &&
            m.Motion==MotifMotion.Civic && m.Verdict==MotifVerdict.Accepted)) return null;
        return _world.Choreographies.Any(c=>c.OrganizationId==display.OrganizationId &&
            c.Design?.DesignId==art.DesignId && c.Outcome is {Result:ChoreographyResult.Complete,
                OrganizerParticipants.Count:>0} earlier && earlier.ResolvedOn < display.Outcome.ResolvedOn &&
            _world.MotifReviews.Any(m=>m.Owner==c.OrganizationId && m.Design==art.DesignId &&
                m.Revision==c.Design.Revision && m.Fixture==c.FixtureId && m.Motion==MotifMotion.Civic &&
                m.Verdict==MotifVerdict.Accepted)) ? DisplayStatement.Artwork : null;
    }

    // A public edition reports the material actually carried. A private
    // reason for a compromise, signatures on internal minutes, and subsequent
    // changes to the group's charter are not newspaper sources.
    public PublishedEdition? EditionInPaper(OrganizationId observer, EventId report)
    {
        if (_world.MotifReviews.Count==0 ||
            _world.Choreographies.FirstOrDefault(c=>c.Outcome?.HistoryId==report) is not { Design:{} art, Outcome:{} show } display ||
            DisplayedPosition(display) is not {} position ||
            PublishedNewsItem(observer,report) is not {Type:"ChoreographyOutcome"}) return null;
        var owner=display.OrganizationId;
        var old=_world.Choreographies.Where(c=>c.OrganizationId==owner && c.Design?.DesignId==art.DesignId &&
            c.Outcome is {} prior && prior.ResolvedOn<show.ResolvedOn &&
            DisplayedPosition(c)==DisplayStatement.Appeal).OrderByDescending(c=>c.Outcome!.ResolvedOn)
            .Select(c=>c.Outcome!).FirstOrDefault(p=>PublishedNewsItem(observer,p.HistoryId)!=null);
        bool appeal=position==DisplayStatement.Appeal;
        if (!appeal && old==null) return null;
        return new(owner,show.ResolvedOn,report,appeal,old?.HistoryId,old?.ResolvedOn);
    }

    private IEnumerable<PublicDisplay> RecentDisplays(OrganizationId owner)
    {
        if (!_world.MotifReviews.Any(r=>r.Owner==owner && r.Motion==MotifMotion.Civic)) yield break;
        foreach (var display in _world.Choreographies)
            if (display.OrganizationId==owner && display.Outcome is { } result &&
                _world.CurrentDate.DayNumber-result.ResolvedOn.DayNumber is >=0 and <365 &&
                DisplayedPosition(display) is { } kind)
                yield return new(result.ResolvedOn,result.HistoryId,kind);
    }

    // Public practice and disagreement are independent. Changing a rule right
    // after an order never converts the old receipt into a new endorsement.
    public StandRecord StandRecordOf(OrganizationId owner)
    {
        var opinions=StandOpinionOf(owner);
        var decision=_world.Decision(owner);
        var activity=RecentDisplays(owner).OrderByDescending(x=>x.Day).ToList();
        bool signed=activity.FirstOrDefault() is { Kind:DisplayStatement.Appeal } last &&
            _world.Choreographies.FirstOrDefault(c=>c.Outcome?.HistoryId==last.Record) is { } display &&
            _world.RuleAtReceipt(owner,display.ConfirmationHistoryId) is { } original &&
            decision?.SettledHistoryId==original;
        return new(opinions.Rule switch
        {
            PolicyPosition.For=>StandPractice.Neutral,
            PolicyPosition.Against=>signed ? StandPractice.Campaigning : StandPractice.IndividualHearing,
            _=>StandPractice.Unsettled
        },opinions.FavourCampaigning>0 && opinions.OpposeCampaigning>0,
            activity.Count(x=>x.Kind==DisplayStatement.Appeal),activity.Count(x=>x.Kind==DisplayStatement.Compromise),
            activity.FirstOrDefault());
    }

    // Only public differences and real work can change a named tie. One
    // response to each kind of joint work per year, not a reward per banner.
    private void ReconcileDisplayCrew(Choreography display)
    {
        if (DisplayedPosition(display) is not { } kind || kind==DisplayStatement.Artwork ||
            RecentDisplays(display.OrganizationId).Any(d=>d.Kind==kind &&
                d.Record!=display.Outcome!.HistoryId)) return;
        var members=VotingMembers(GetOrganization(display.OrganizationId)).ToHashSet();
        var crew=display.Outcome!.OrganizerParticipants.Where(members.Contains).Distinct().OrderBy(id=>id.Value)
            .Select(id=>(Id:id,View:new CivicProfile(_world,id).Opinion(CivicTopic.PoliticalActivism)))
            .Where(s=>s.View is { Audience:Disclosure.Open,Direction:1 or -1 }).ToList();
        if (!crew.Any(c=>c.View.Direction==1) || !crew.Any(c=>c.View.Direction==-1)) return;

        var together=crew.Select(c=>c.Id).ToHashSet();
        var contacts=_world.Relationships.Where(e=>together.Contains(e.From) && together.Contains(e.To))
            .ToLookup(e=>e.From);
        // Keep the response local to one existing peer, or a new working
        // contact. Do not turn a large stand into a complete social graph.
        var first=crew.GroupBy(c=>c.View.Direction!.Value).ToDictionary(g=>g.Key,g=>g.First().Id);
        var directions=crew.ToDictionary(c=>c.Id,c=>c.View.Direction!.Value);
        foreach (var (person,view) in crew)
        {
            int side=view.Direction!.Value;
            var peer=contacts[person].Where(e=>directions[e.To]==-side)
                .OrderByDescending(e=>e.Trust).ThenBy(e=>e.To.Value).FirstOrDefault();
            var other=peer?.To ?? first[-side];
            bool firm=FirmConcern(view);
            bool trusts=peer?.Trust>=GovernancePolicy.RecommendationTrust;
            // A compromise acknowledges both sides. A campaign strains an
            // objector's trust only when it matters and no close tie buffers it.
            int delta=kind==DisplayStatement.Compromise ? 2 : side<0 && firm && !trusts ? -2 : 1;
            ShiftPersonalTie(person,other,delta,0,knownIfNew:true);
        }
    }
}
