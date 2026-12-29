using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public const string HeritageReview="A public historical print needs a stand vote, even without a signature.";
    public const string HeritageRefusal="The stand declined this print. Save a new revision or use a plain pattern.";
    public const string LocalReview="Submit the signed motif for a stand vote or remove the signature.";
    public const string LocalVenue="Prints requiring a vote are reserved for the club's own ground in the domestic programme.";
    public const string LocalDeadline="The programme needs one extra preparation day.";
    public const string LocalRefusal="The stand voted against this print. Use a new revision or an unsigned motif.";

    public const string LocalMandate = "This appeal no longer has a mandate. Submit a new revision without the appeal.";

    public readonly record struct StandOpinions(PolicyPosition? Rule, int OpposeCampaigning, int FavourCampaigning,
        int Undecided, int Undisclosed)
    {
        public int Members => OpposeCampaigning + FavourCampaigning + Undecided + Undisclosed;
    }

    // Public, current and deliberately independent of the historical ballots.
    // Unknowns are not counted as moderates and personal revisions can narrow disclosure.
    public StandOpinions StandOpinionOf(OrganizationId owner)
    {
        var views=MemberViews(owner,CivicTopic.PoliticalActivism);
        return new(_world.Decision(owner)?.SettledPosition,views.Against,views.For,views.Neutral,views.Unknown);
    }

    // Only the most recent full print carried by this stand is relevant. Reserving,
    // withdrawing or reverting a design cannot fabricate a shared experience.
    public ChoreographyOutcome? PreviousAppealCrew(OrganizationId owner, FixtureId target)
    {
        if (!_world.MotifReviews.Any(r => r.Owner == owner && r.Motion == MotifMotion.Civic &&
            r.Verdict == MotifVerdict.Accepted)) return null;
        var season = _world.Seasons.FirstOrDefault(s => s.FixtureIds.Contains(target));
        if (season == null) return null;
        var last = _world.Choreographies.Where(c => c.OrganizationId == owner &&
            season.FixtureIds.Contains(c.FixtureId) &&
            c.Outcome is { Result:ChoreographyResult.Complete, OrganizerParticipants.Count:>0 })
            .MaxBy(c => c.Outcome!.ResolvedOn);
        return last?.Design is { } design && _world.MotifReviews.Any(r => r.Owner == owner &&
            r.Motion == MotifMotion.Civic && r.Verdict == MotifVerdict.Accepted && r.Fixture == last.FixtureId &&
            r.Design == design.DesignId && r.Revision == design.Revision) ? last.Outcome : null;
    }

    private MotifPosition AppealResponse(CharacterId id, bool club, IReadOnlySet<CharacterId>? repeatCrew)
    {
        // A civic vote is shown only in aggregate. The group has agreed to hear
        // appeals, so a mild objection can accept a contextual note on this one.
        if (_world.Career is { } person && person.CharacterId == id &&
            person.CurrentDescription is { Politics:PoliticalLife.AgainstCampaigning })
            return MotifPosition.Remove;
        var view = BeliefOf(id, BeliefDimension.PoliticalActivism)?.Value;
        if (view <= -GovernancePolicy.StrongStance) return MotifPosition.Remove;
        if (view >= GovernancePolicy.StanceThreshold) return MotifPosition.Back;
        // A hesitant carrier will not keep repeating appeals without a trusted
        // colleague from that display still taking part in this hearing.
        if (view < 0 && repeatCrew?.Contains(id) == true && !_world.Relationships.Any(tie =>
            tie.From == id && tie.To != id && repeatCrew.Contains(tie.To) &&
            tie.Trust >= GovernancePolicy.RecommendationTrust)) return MotifPosition.Remove;
        if (view < 0) return MotifPosition.Explain;
        return PositionFor(id, club);
    }

    private MotifPosition PositionFor(CharacterId id,bool club)
    {
        // Only volunteered views and public reasons for this particular proposal.
        var profile=new CivicProfile(_world,id);
        if (profile.Description is {SharePolitics:true,Politics:PoliticalLife.AgainstCampaigning})
            return MotifPosition.Remove;
        var tradition=profile.Opinion(CivicTopic.Traditionalism);
        if (tradition is { Audience:Disclosure.Open,Salience:Importance.High,Direction:1 or -1 })
            return tradition.Direction>0 ? MotifPosition.Back : MotifPosition.Remove;
        if (club && profile.Opinion(CivicTopic.SupporterIndependence) is { Audience:Disclosure.Open,Weight:>40 })
            return MotifPosition.Remove;
        if (tradition is { Audience:Disclosure.Open,Weight:>40 }) return MotifPosition.Back;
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
        if (!MotifReview.Allows(previous,motion,_world.RequiresProgramme(owner))) return null;
        if (motion==MotifMotion.Civic && (!TerraceMandate.Signed(marks) ||
            _world.Decision(owner)?.SettledPosition!=PolicyPosition.Against)) return null;
        var org=GetOrganization(owner);
        var (panel,threshold)=ConsentRule(Politics(org));
        if (panel.Count==0 || threshold<=0) return null;
        var stamped=marks.Any(p=>p.Kind==SymbolKind.Club);
        var repeatCrew = motion == MotifMotion.Civic && PreviousAppealCrew(owner, match) is { } last
            ? last.OrganizerParticipants.Intersect(panel.Select(d => d.Id)).ToHashSet() : null;
        var historical=marks.Any(p=>p.Id==SymbolRegistry.HeritageFlag);
        var repeated=historical && RepeatedPrint(cut);
        var authors=historical && motion!=MotifMotion.Submit
            ? SharedEditors(owner,panel.Select(p=>p.Id).ToHashSet()) : null;
        MotifPosition Respond(CharacterId person)
        {
            if(motion==MotifMotion.Civic) return AppealResponse(person,stamped,repeatCrew);
            if(historical && Declaration(person) is { } view)
                return view.Respond(repeated,authors!.Contains(person));
            return PositionFor(person,stamped);
        }
        MotifVoice[] votes=motion==MotifMotion.Submit ? [] :
            panel.OrderBy(d=>d.Id.Value).Select(d=>new MotifVoice(d.Id,d.Weight,Respond(d.Id))).ToArray();
        var ballot = new MotifReview(owner,match,_world.GroundIdOf(fixture)!.Value,id,revision,cut.HistoryId,_world.CurrentDate,
            motion,previous?.Entry().Id,org.Governance,threshold,votes);
        if (motion != MotifMotion.AsDrawn) return ballot;

        // Familiarity can answer a request for context on an unaltered local
        // illustration. Never convert a refusal or choose for the career holder.
        var willing = votes.Where(v => v.Position == MotifPosition.Explain && v.Voter != _world.Career?.CharacterId)
            .Select(v => v.Voter).ToHashSet();
        if (ReprintExperience.From(_world, ballot, marks, willing) is not { } work) return ballot;
        var returning = work.Returning.ToHashSet();
        return ballot with
        {
            Reprint = work,
            Voices = votes.Select(v => returning.Contains(v.Voter) ? v with { Position = MotifPosition.Back } : v).ToArray()
        };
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
        var historical=marks.Any(p=>p.Id==SymbolRegistry.HeritageFlag);
        if (vote?.Verdict==MotifVerdict.Rejected) return historical ? HeritageRefusal : LocalRefusal;
        if (vote?.Verdict!=MotifVerdict.Accepted || _world.GroundIdOf(fixture)!=vote.Ground)
            return historical ? HeritageReview : LocalReview;
        if (vote.Motion==MotifMotion.Civic && _world.Decision(owner)?.SettledPosition!=PolicyPosition.Against)
            return LocalMandate;
        if (_world.ProgrammeDays(vote,_world.CurrentDate)>0 && fixture.Date.DayNumber-_world.CurrentDate.DayNumber<days+1) return LocalDeadline;
        return null;
    }
}
