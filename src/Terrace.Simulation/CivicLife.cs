using Terrace.Core;

namespace Terrace.Simulation;

public sealed record CivicPeriod(EventId Edition,OrganizationId Observer,DateOnly? From,
    NationalInstitutionalProfile? PreviousCabinet, NationalInstitutionalProfile? NextCabinet,
    CommunityEvent? Meeting, FanzineIssue? Issue, MatchdayPlan? Match, EveningDraft? Offer);

public sealed partial class CampaignSimulator
{
    // Trace an aggregate back to the reader's own receipts. A foreign desk can
    // show its public totals but never becomes a window on another club's books.
    public CivicPeriod? ReadCivicPeriod(OrganizationId observer, EventId edition)
    {
        if (!_world.Organizations.TryGetValue(observer,out var group) ||
            _world.CivicLife.FirstOrDefault(e=>e.Record==edition && e.On<=_world.CurrentDate) is not {} paper)
            return null;
        var series=_world.CivicLife.Where(c=>c.Country==paper.Country && c.On<=_world.CurrentDate).ToArray();
        var prior=series.LastOrDefault(c=>c.Record==paper.Previous);
        var before=series.LastOrDefault(c=>c.On<paper.Since);
        var after=series.FirstOrDefault(c=>c.On>paper.On && c.Cabinet!=paper.Cabinet);
        var local=_world.CountryOf(group.ClubId)?.Id==paper.Country;
        var active=IsPlayerControlled(observer);
        CommunityEvent? room=null;
        FanzineIssue? press=null;
        MatchdayPlan? match=null;
        if(active && prior!=null)
        {
            bool Included(DateOnly day)=>day>=prior.On && day<paper.On;
            if(local)
            {
                room=_world.CommunityEvents.Where(e=>e.OrganizationId==observer && e.Outcome is {} r &&
                    Included(r.Date)).MaxBy(e=>e.EventDate);
                press=_world.FanzineIssues.Where(i=>i.OrganizationId==observer && Included(i.PublishedOn))
                    .MaxBy(i=>i.PublishedOn);
            }
            // Admission is attributed to the country of the fixture, including
            // when the observer supported the visiting team.
            var played=_world.Fixtures.Where(f=>f.Kind==FootballFixtureKind.Club && f.Result!=null &&
                Included(f.Date) && _world.CountryOf(f)?.Id==paper.Country).Select(f=>f.Id).ToHashSet();
            match=_world.MatchdayPlans.Where(p=>p.OrganizationId==observer && p.Outcome!=null &&
                played.Contains(p.FixtureId)).MaxBy(p=>p.Outcome!.ResolvedOn);
        }
        EveningDraft? offer=null;
        if(active && local && series[^1].Record==edition && _world.CurrentDate.Month==9 &&
            GateReaders(observer)?.Offer==null && NextStoryEvening(observer) is {} draft &&
            draft.Preview.Date<new DateOnly(_world.CurrentDate.Year,10,1))
            offer=draft;
        return new(edition,observer,prior?.On,before,after,room,press,match,offer);
    }

    public CommunityEvent BookCivicEvening(CivicPeriod quote)
    {
        if(quote.Offer is not {} previous || ReadCivicPeriod(quote.Observer,quote.Edition)?.Offer is not {} offer ||
            offer.Owner!=previous.Owner || offer.Scale!=previous.Scale || offer.Preview.Date!=previous.Preview.Date ||
            offer.Preview.Cost!=previous.Preview.Cost || offer.Funding.FundId!=previous.Funding.FundId ||
            offer.Preview.ExpectedParticipants!=previous.Preview.ExpectedParticipants)
            throw new InvalidOperationException("The evening is no longer available on those terms.");
        return ScheduleCommunityEvent(offer.Owner,CommunityEventKind.Culture,offer.Scale,offer.Preview.Date,offer.Funding.FundId);
    }

    private void AdvanceCivicLife(DateOnly day)
    {
        if (_world.CivicLife.Count == 0 || !NationalInstitutionalProfile.Due(day)) return;
        foreach (var country in _world.Countries.Keys.OrderBy(id => id.Value))
        {
            if (_world.CivicOn(country,day) is not { } last || last.On >= day) continue;
            var evidence = _world.PublicEvidence(country,last.On,day);
            _world.PublishCivicReview(last.Review(_world.RandomSeed,day,evidence));
        }
        if (_world.CoastAgreements.LastOrDefault() is { } pair && pair.Issued < day)
            _world.PublishCoastAgreement(pair.Review(_world.RandomSeed,_world.CivicOn(pair.Origin,day)!,
                _world.CivicOn(pair.Partner,day)!,_world.CoastVisits(pair.Issued,day)));
    }
}
