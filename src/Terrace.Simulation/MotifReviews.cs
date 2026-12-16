using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public const string LocalReview="Submit the signed motif for a stand vote or remove the signature.";
    public const string LocalVenue="Signed local motifs are reserved for the club's own ground in the domestic programme.";
    public const string LocalDeadline="The programme needs one extra preparation day.";
    public const string LocalRefusal="The stand voted against this print. Use a new revision or an unsigned motif.";

    private MotifPosition PositionFor(CharacterId id,bool club)
    {
        // Only volunteered views and public reasons for this particular proposal.
        if (_world.Career is { } career && career.CharacterId==id)
        {
            if (career.CurrentDescription is {SharePolitics:true,Politics:PoliticalLife.AgainstCampaigning})
                return MotifPosition.Remove;
            if (career.PersonalView(CivicTopic.Traditionalism) is { Audience:Disclosure.Open,Salience:Importance.High } opinion
                && opinion.Value!=0) return opinion.Value>0 ? MotifPosition.Back : MotifPosition.Remove;
        }
        var declared=_world.CharacterBeliefs.Where(b=>b.CharacterId==id && b.IsDeclared).ToArray();
        if (club && declared.Any(b=>b.Dimension==BeliefDimension.SupporterIndependence && b.Value>40))
            return MotifPosition.Remove;
        if (declared.Any(b=>b.Dimension==BeliefDimension.Traditionalism && b.Value>40)) return MotifPosition.Back;
        var skills=_world.Characters[id].Skills;
        if (club && skills.Contains(CharacterSkill.Finance)) return MotifPosition.Remove;
        return skills.Overlaps([CharacterSkill.CulturalWork,CharacterSkill.Strategy,CharacterSkill.Logistics])
            ? MotifPosition.Back : MotifPosition.Explain;
    }

    public MotifReview? ProposeMotif(StandDesignId id,int revision,FixtureId match,MotifMotion motion)
    {
        var design=GetStandDesign(id);
        var owner=design.OwnerId;
        var fixture=GetFixture(match);
        if (!IsPlayerControlled(owner) || fixture.Date<=_world.CurrentDate || fixture.Result!=null ||
            design.Revisions.SingleOrDefault(r=>r.Number==revision) is not { } cut || cut.SavedOn>_world.CurrentDate)
            return null;
        var marks=MotifReview.Visible(cut);
        if (!MotifReview.NeedsVote(marks) || !MotifReview.Host(_world,owner,fixture,marks)) return null;
        // Old paid designs are immutable, including pre-review campaigns.
        var paid=ChoreographyFor(owner,match);
        if (paid!=null && (paid.Cancellation!=null || paid.SecondSector!=null || paid.OrganizationId!=owner ||
            paid.Design?.DesignId==id && paid.Design.Revision==revision)) return null;
        var previous=_world.LastReview(owner,match,cut.HistoryId);
        if (!MotifReview.Allows(previous?.Verdict,motion,_world.RequiresProgramme(owner))) return null;
        var org=GetOrganization(owner);
        var (panel,threshold)=ConsentRule(Politics(org));
        if (panel.Count==0 || threshold<=0) return null;
        var stamped=marks.Any(p=>p.Kind==SymbolKind.Club);
        MotifVoice[] votes=motion==MotifMotion.Submit ? [] :
            panel.OrderBy(d=>d.Id.Value).Select(d=>new MotifVoice(d.Id,d.Weight,PositionFor(d.Id,stamped))).ToArray();
        return new(owner,match,_world.GroundIdOf(fixture)!.Value,id,revision,cut.HistoryId,_world.CurrentDate,
            motion,previous?.Entry().Id,org.Governance,threshold,votes);
    }

    public void HoldMotifVote(MotifReview offer)
    {
        var expected=ProposeMotif(offer.Design,offer.Revision,offer.Fixture,offer.Motion);
        if (expected==null || expected.Entry().Id!=offer.Entry().Id)
            throw new InvalidOperationException("Recheck this motion and voting members.");
        _world.MotifReviews.Add(expected);
        _world.History.Add(expected.Entry());
    }

    private string? MotifLimit(OrganizationId owner,Fixture fixture,StandDesignRevision cut,int days)
    {
        var marks=MotifReview.Visible(cut);
        if (!MotifReview.NeedsVote(marks)) return null;
        if (!MotifReview.Host(_world,owner,fixture,marks)) return LocalVenue;
        var vote=_world.LastReview(owner,fixture.Id,cut.HistoryId);
        if (vote?.Verdict==MotifVerdict.Rejected) return LocalRefusal;
        if (vote?.Verdict!=MotifVerdict.Accepted || _world.GroundIdOf(fixture)!=vote.Ground) return LocalReview;
        if (vote.Caption && fixture.Date.DayNumber-_world.CurrentDate.DayNumber<days+1) return LocalDeadline;
        return null;
    }
}
