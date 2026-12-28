using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public HarbourCharter? PortApplication(OrganizationId owner,EventId artwork)
    {
        if (_world.Harbour != null || _world.CircuitOrigin?.Key != SymbolRegistry.Pilot || !IsPlayerControlled(owner) ||
            _world.IsDissolved(owner) || _world.Career?.IsPersonalMode == true ||
            !_world.MotifReviews.Any(m => m.Owner == owner && m.Artwork == artwork && m.Caption &&
                m.Verdict == MotifVerdict.Accepted)) return null;
        foreach (var order in _world.Choreographies.Where(c => c.OrganizationId == owner && c.Outcome != null)
            .OrderByDescending(c => c.Outcome!.ResolvedOn))
        {
            if (HarbourCharter.From(_world,order,_world.CurrentDate) is not { } file || file.Artwork != artwork) continue;
            // A previous appeal is not permission to file it again after a reversal.
            if (file.SupporterSeat && _world.Decision(owner)?.SettledPosition != PolicyPosition.Against) continue;
            return file;
        }
        return null;
    }

    public void FilePortApplication(HarbourCharter offer)
    {
        if (PortApplication(offer.Owner,offer.Artwork) != offer)
            throw new InvalidOperationException("The proposed city registration has changed.");
        var evidence = offer.Paper(_world,offer.Filed);
        _world.Harbour = offer;
        _world.History.Add(evidence);
    }

    private void AdvanceHarbour(DateOnly day)
    {
        if (_world.Harbour is { } file && (day == file.MunicipalDay() || day == file.FootballDay() ||
            day == file.ReviewDay())) _world.History.Add(file.Paper(_world,day));
        if (_world.Harbour is { } charter && PortDistrict.Review(_world,charter,day) is { } review)
        {
            _world.PortDistricts.Add(review);
            _world.History.Add(review.Paper(charter));
        }
    }
}
