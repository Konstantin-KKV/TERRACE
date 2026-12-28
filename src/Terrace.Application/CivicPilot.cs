using Terrace.Core;

namespace Terrace.Application;

public static class CivicPilot
{
    // A linked world gets one edition for each installed country. Changing
    // observer or division later never reissues or rewrites those editions.
    public static void EnableRegional(WorldState world,AccessClimate pace)
    {
        if (world.CircuitOrigin == null || world.CivicLife.Count != 0 ||
            world.CurrentDate != new DateOnly(2026,7,1) || world.Countries.Count < 3)
            throw new InvalidOperationException("Choose the national chronicle at the regional start.");
        foreach (var country in world.Countries.Keys.OrderBy(id => id.Value))
            world.PublishCivicReview(NationalInstitutionalProfile.Opening(country,world.CurrentDate,world.RandomSeed,pace));
    }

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
