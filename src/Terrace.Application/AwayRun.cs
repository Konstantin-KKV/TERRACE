using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Application;

public enum AwayRunStatus { Quote, Booked, Cancelled, Unavailable }

/// <summary>One current away rehearsal. A seat on transport and admission to the visitors' end are distinct.</summary>
public sealed record AwayRun(FixtureId Fixture, AwayRunStatus Status, string? Option, int? Seats,
    decimal Travel, decimal PrintBudget, int Hands, GuestAvailability? Gate, MatchdayPlanId? Booking = null)
{
    public int? Admission => Status == AwayRunStatus.Booked ? Gate?.Allocated : Gate?.ForGroups;

    public static IReadOnlyList<AwayRun> Options(CampaignSimulator simulation, Organization group, Fixture fixture)
    {
        if (fixture.Kind != FootballFixtureKind.Club || fixture.Result != null || fixture.AwayClubId != group.ClubId ||
            simulation.MatchdayVenueFor(group.Id,fixture.Id) != MatchdayVenue.Away) return [];
        var gate = simulation.GuestTickets(fixture.Id,group.Id);
        if (simulation.MatchdayPlanFor(group.Id,fixture.Id) is { } paid)
        {
            // The fare has already left the account. The guest pool may subsequently release extra tickets.
            var people = Math.Min(simulation.TravelCapacity(group.Id,fixture.Id),
                simulation.ProjectedMatchdayMembers(group.Id,fixture.Id).Count);
            var hands = Math.Min(people,Math.Min(paid.Capacity ?? people,gate?.Allocated ?? people));
            return [new(fixture.Id,AwayRunStatus.Booked,paid.OptionId,paid.Capacity,paid.Cost,group.Cash,hands,gate,paid.Id)];
        }
        if (simulation.CancelledMatchdayPlanFor(group.Id,fixture.Id) != null)
            return [new(fixture.Id,AwayRunStatus.Cancelled,null,null,0,group.Cash,0,gate)];

        var offers = simulation.PreviewMatchdayOptions(group.Id,fixture.Id)
            .Where(item=>item.UnavailableReason == null && item.Option.Venue == MatchdayVenue.Away)
            .OrderBy(item=>item.Option.Cost).ThenBy(item=>item.Option.Id,StringComparer.Ordinal)
            .Select(item=>new AwayRun(fixture.Id,AwayRunStatus.Quote,item.Option.Id,item.Option.Capacity,
                item.Option.Cost,item.BalanceAfter,item.ProjectedAttendance,gate)).ToArray();
        return offers.Length>0 ? offers : [new(fixture.Id,AwayRunStatus.Unavailable,null,null,0,group.Cash,0,gate)];
    }

    /// <summary>Retain the physical cut sizes. Try a rigid translation to move the active print away from
    /// the edges. This never relocates an individual piece relative to any other or changes an overlap.</summary>
    public IReadOnlyList<WorkshopRun> Rehearse(CampaignSimulator simulation, Organization group, StandSector sector,
        IReadOnlyList<DesignElement> layers, IReadOnlySet<Guid> locked, int days)
    {
        var budget = group with { Cash = PrintBudget };
        var options = WorkshopRun.Compare(simulation,budget,sector,layers,locked,Hands,days);
        if (Hands==0 || options.Count==0) return options.Take(1).ToArray();
        var candidate = options.FirstOrDefault(r=>r.Complete);
        if (candidate == null) return options;
        var active = candidate.Layers.Where(c=>!c.Hidden).ToArray();
        if (active.Length==0 || active.Any(c=>c.LayerId is Guid id && locked.Contains(id))) return options;
        int left = active.Min(c=>c.Column);
        int right = sector.Columns-active.Max(c=>c.Column+c.Width);
        int top = active.Min(c=>c.Row);
        int bottom = sector.Rows-active.Max(c=>c.Row+c.Height);
        int across = (right-left)/2, down = (bottom-top)/2;
        if (across==0 && down==0) return options;
        var centred = candidate.Layers.Select(c=>c.Hidden ? c : c with { Column=c.Column+across, Row=c.Row+down }).ToArray();
        var placed = WorkshopRun.Compare(simulation,budget,sector,centred,locked,Hands,days).FirstOrDefault();
        if (placed is not { Complete:true } || placed.Cost!=candidate.Cost || placed.Minimum!=candidate.Minimum)
            return options;
        return [..options,placed with { Option=RunOption.Centred }];
    }
}
