using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>Lower bounds from dated records. A footprint and a capacity have
/// different meanings. There is no whole-stadium gate counter in the save.</summary>
public sealed record StandRegister(int Home, int Away, bool Neutral, bool Visiting, int? GroundSeats,
    int? EndSeats, int? Eligible, int? OwnHolders, int? PartnerHolders, int? SecondHolders, int HeldEmpty)
{
    public int Others { get; init; }
    public int Recorded => Home + Away;
    public int OnSide => Visiting ? Away : Home;

    // Exact foreground roles and the private ticket already have their own
    // positions. Sample remaining registered visitors at full weight and
    // only apply walk-up demand to places without any entry or no-show.
    public float Background(float demand, int represented)
    {
        if (EndSeats is not > 0) return demand;
        int capacity = EndSeats.Value;
        int foreground = Math.Clamp(represented, 0, OnSide);
        int pool = capacity - foreground;
        if (pool <= 0) return 0;
        int available = Math.Max(0, capacity - OnSide - HeldEmpty);
        return Math.Clamp(((OnSide - foreground) + demand * available) / pool, 0, 1);
    }

    internal static StandRegister Read(WorldState world, Fixture game, OrganizationId selected,
        bool visiting, MatchdayOutcome? attendance, Choreography? display, StandGate gate)
    {
        var home = new HashSet<CharacterId>();
        var away = new HashSet<CharacterId>();
        foreach (var stamp in world.PassportStamps)
            if (stamp.FixtureId == game.Id)
                (stamp.Venue == MatchdayVenue.Home ? home : away).Add(stamp.CharacterId);
        // Accept an older filed plan even if a separate stamp is unavailable.
        foreach (var plan in world.MatchdayPlans)
            if (plan.FixtureId == game.Id && plan.Cancellation == null && plan.Outcome is { } visit)
                foreach (var person in visit.Attendees)
                    if (!home.Contains(person) && !away.Contains(person))
                        (plan.Venue == MatchdayVenue.Home ? home : away).Add(person);
        // A deployment can be recorded even without a party booking.
        // Include each person only once. An existing stamp fixes the side.
        foreach (var job in world.Choreographies)
        {
            if (job.FixtureId != game.Id || job.Cancellation != null || job.Outcome is not { } work) continue;
            Include(work.OrganizerParticipants);
            Include(work.PartnerParticipants);
            if (job.SecondSector?.Deployment is { } second) Include(second.Holders);
        }
        void Include(IEnumerable<CharacterId> hands)
        {
            foreach (var person in hands)
                if (!away.Contains(person)) home.Add(person);
        }

        bool neutral = LeagueCalendar.IsTurnaFinal(game);
        var stadium = StadiumPlan.At(world, world.GroundIdOf(game));
        var result = display?.Outcome;
        bool partner = display?.Partner?.OrganizationId == selected;
        var selectedPeople = new HashSet<CharacterId>(attendance?.Attendees ?? []);
        if (result != null)
            selectedPeople.UnionWith(partner ? result.PartnerParticipants : result.OrganizerParticipants);
        if (!partner && display?.SecondSector?.Deployment is { } deployed)
            selectedPeople.UnionWith(deployed.Holders);
        if (gate.Independent > 0 && world.Career != null) selectedPeople.Add(world.Career.CharacterId);
        return new(home.Count, away.Count, neutral, visiting, stadium?.Capacity,
            neutral ? null : visiting ? stadium?.Visiting.Seats : stadium?.HomeSeats, attendance?.EligibleRoster,
            partner ? result?.PartnerParticipants.Count : result?.OrganizerParticipants.Count,
            display?.Partner == null ? null : partner ? result?.OrganizerParticipants.Count : result?.PartnerParticipants.Count,
            display?.SecondSector?.Deployment?.Holders.Count, gate.Unused)
        {
            Others = (visiting ? away : home).Count(person => !selectedPeople.Contains(person))
        };
    }
}
