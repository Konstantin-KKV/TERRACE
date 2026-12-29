using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.SimulationHarness;

internal static partial class CareerHorizon
{
    private static bool IsCityPath(string route) => route is "family-city" or "press-city" or "crew-city";
    private static string BasePath(string route) => route switch
    {
        "family-calendar" or "family-city" => "household",
        "press-city" => "press-notes",
        "crew-watch" or "crew-cover" or "crew-city" => "crew",
        _ => route
    };

    // Keep the original job, household care and fortnightly primary decisions.
    // Two optional follow-ups have real costs. Log them outside the primary
    // action count and never create a meeting for an unavailable contact.
    private static string[] NeighbourChoices(WorldState world, CampaignSimulator game, Samples samples,
        bool calendar, bool city, string[] prior, IDictionary<string,Action> options)
    {
        var career = world.Career!;
        var today = world.CurrentDate;
        var available = game.PreviewHousehold()?.Remaining ?? world.PersonalBalance(Actor);
        if (calendar && career.FamilySupport < 55 &&
            available >= CampaignSimulator.ActivityTerms(PersonalActionKind.FamilySundays).Cost &&
            game.PersonalActivityUnavailableReason(PersonalActionKind.FamilySundays) == null)
            options.Add("Sundays", () => game.DoPersonalActivity(PersonalActionKind.FamilySundays));
        if (city)
        {
            if (game.PersonalContributions(Group).FirstOrDefault(o => o.Block == null) is { } lesson)
                options.Add("ShowWork", () => game.CompleteContribution(Group, lesson));

            if (today.Month is < 7 or > 9 && career.Health >= 60 && career.FamilySupport >= 45 &&
                (career.CityVisits?.LastOrDefault() is not { } last || today.DayNumber-last.On.DayNumber >= 90))
            {
                var session = game.CareerOrganizations().Select(o => game.PreviewCitySession(o.Id,CityActivity.PrintTable,today))
                    .Where(s => s.Block == null && s.Host.HasValue && s.Cost <= available)
                    .OrderBy(s => career.CityVisits?.Count(v => v.Host == s.Host) ?? 0)
                    .ThenBy(s => s.Group.Value).FirstOrDefault();
                if (session != null) options.Add("PrintTable", () =>
                {
                    game.AttendCitySession(session);
                    if (game.CurrentCityInvitation() is not { } invitation) return;
                    bool stay = invitation.Blocked == null && career.Health - invitation.Fatigue >= 55 &&
                        available >= session.Cost + invitation.Cost;
                    game.AnswerCityInvitation(invitation,stay);
                    samples.Actions.Add(stay ? "Stayed" : "Left");
                });
            }
        }
        return ["Sundays","ShowWork","PrintTable", .. prior];
    }

    private static void ReturnToHost(WorldState world, CampaignSimulator game, Samples samples)
    {
        var career = world.Career!;
        var today = world.CurrentDate;
        if (career.CityVisits?.LastOrDefault() is not { } prior || today.DayNumber-prior.On.DayNumber != 7 ||
            game.AvailableWorkmate(prior.Group,prior.Activity,today)?.Visit.Receipt != prior.Receipt) return;
        var again = game.PreviewCitySession(prior.Group,prior.Activity,today,prior.Host);
        if (again.Block != null || (game.PreviewHousehold()?.Remaining ?? world.PersonalBalance(Actor)) < again.Cost) return;
        var visit = game.AttendCitySession(again);
        if (visit.Host != prior.Host || game.PreviousWorkWithHost(visit.Meeting)?.Visit.Receipt != prior.Receipt)
            throw new InvalidDataException("A city follow-up lost its original host.");
        samples.Actions.Add("ReturnHost");
        if (game.CurrentCityInvitation() is { } invitation) game.AnswerCityInvitation(invitation,false);
    }
}
