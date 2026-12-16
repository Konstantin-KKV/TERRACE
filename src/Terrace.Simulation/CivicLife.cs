using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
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
