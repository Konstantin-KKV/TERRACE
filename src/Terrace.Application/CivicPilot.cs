using Terrace.Core;

namespace Terrace.Application;

public static class CivicPilot
{
    // Opt-in comparison world. Existing pilots and historical test seeds
    // continue to use their original institutional model and save format.
    public static WorldState Create(int seed,AccessClimate pace = AccessClimate.Standard,
        CoastStart coast = CoastStart.None,CivicRate reviews=CivicRate.Preset,CivicRate swings=CivicRate.Preset)
    {
        var world = CampaignFactory.CreateNewCampaign(seed);
        foreach (var country in world.Countries.Keys.OrderBy(id => id.Value))
            world.PublishCivicReview(NationalInstitutionalProfile.Opening(country,world.CurrentDate,seed,pace,reviews,swings));
        if (coast != CoastStart.None)
            world.PublishCoastAgreement(CoastAgreement.Start(coast,world.CivicLife[0],world.CivicLife[1]));
        if (coast == CoastStart.Interrupted)
            Terrace.Simulation.CampaignSimulator.OpenInterruptedSeason(world);
        return world;
    }
}
