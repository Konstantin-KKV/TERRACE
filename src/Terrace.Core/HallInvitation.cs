using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum MeetTier { City, Regional, National, International }

// The municipal circuit uses supervised, abstract judged scores. Only the player travels.
// A previous receipt is an actual eligibility condition, never a claim of group standing.
public sealed record HallInvitation(MeetTier Tier, CourtClass Sport, VenueId Host, EventId Certificate,
    EventId Source, int Skill, int Practice, decimal Fare, int LeadDays, EventId? Border, bool Permit)
{
    public const int ValidDays = 365;

    public static MeetTier TierOn(DateOnly saturday) => (MeetTier)(saturday.DayNumber / 7 % 4);

    public decimal Entry(decimal rate) => decimal.Round(rate * (8 + 4 * (int)Tier),2);

    public CourtSlot Slot(DateOnly day)
    {
        int week = day.DayNumber / 7;
        int site = Host.Value.ToByteArray()[15];
        var official = new CourtInstructor($"R-{(int)Tier + 2:00}", Sport, 3, (week + site) % 31 != 0);
        // Three named-by-colour entries. Some editions already have a fourth entrant.
        int placesTaken = (week + site) % 19 == 0 ? 4 : 3;
        return new CourtSlot(Host, day, Sport, official, 4, placesTaken) { Meet = this };
    }

    public string Summary() => FormattableString.Invariant(
        $"adult meet v1 · {Tier} · {Host.Value:N} · {Certificate.Value:N} · {Source.Value:N} · {Skill} · {Practice} · {Fare:G29} · {LeadDays} · {Border?.Value:N} · {Permit}");

    public bool BlockedCrossing(WorldState world, DateOnly booked, DateOnly day) =>
        Tier == MeetTier.International && world.CoastHoldAt(booked, day) != null;

    public bool ClosedOnArrival(WorldState world, DateOnly day) => BlockedCrossing(world, day, day) ||
        Tier == MeetTier.International && !Permit && world.CoastPermit(day, day);

    // Reconstruct from the already settled prefix only. A later title cannot qualify an older booking.
    public static HallInvitation? Offer(WorldState world, Character player, DateOnly on, DateOnly day,
        CourtClass sport, IReadOnlyList<CourtSession> history, int count)
    {
        if (day.DayOfWeek != DayOfWeek.Saturday || day < on ||
            sport is not (CourtClass.Boxing or CourtClass.Wrestling or CourtClass.Judo) ||
            world.Clubs[player.ClubAffinity].HomeVenueId is not { } home ||
            !world.Venues.TryGetValue(home,out var local) || world.CountryOf(home) is not { } nation)
            return null;
        var tier = TierOn(day);
        EventId? certificate = null, source = null;
        int skill = 0, practice = 0;
        for (int i = 0; i < count; ++i)
        {
            var s = history[i];
            if (s.Result != CourtResult.Completed || s.Day > on || s.Record == null) continue;
            bool valid = day.DayNumber - s.Day.DayNumber <= ValidDays;
            if (s.Hall?.Sport == sport)
            {
                skill += s.Hall.Credit;
                if (valid && s.Assessment?.Decision == AssessmentResult.Qualified) certificate = s.Record;
            }
            if (valid && s.Meet?.Tier == tier && s.Meet.Sport == sport)
                practice = Math.Min(6,practice + 2);
            if (valid && s.Meet is { } past && past.Sport == sport && (int)past.Tier + 1 == (int)tier &&
                s.Placement is { } result && (past.Tier == MeetTier.City || result.Place() <= 3))
                source = s.Record;
        }
        if (tier == MeetTier.City) source = certificate;
        if (source == null || certificate == null) return null;

        var host = local;
        int lead = 0;
        decimal journey = 0;
        var border = tier == MeetTier.International ? world.CoastOn(day, on) : null;
        var permit = tier == MeetTier.International ? world.CoastPermitSource(on,day) : null;
        if (tier != MeetTier.City)
        {
            // The partner crossing is confined to the two fictional pilot associations.
            var domestic = new CountryId(new Guid("71000000-0000-0000-0000-000000000001"));
            var foreign = nation.Id == domestic ? HarbourLease.Norhaven : domestic;
            if (tier == MeetTier.International && nation.Id != domestic && nation.Id != HarbourLease.Norhaven)
                return null;
            var target = tier == MeetTier.International ? foreign : nation.Id;
            var venues = world.Venues.Values.Where(v => v.CityId != local.CityId &&
                world.CountryOf(v.Id)?.Id == target).OrderBy(v => CityJourneyRegistry.Between(local.CityId,v.CityId)?.Minutes ?? 0)
                .ThenBy(v => v.Id.Value).ToList();
            // A transfer can add a new stadium to the domestic pilot later. The original host list stays fixed.
            if (target == domestic)
                venues = venues.Where(v => Enumerable.Range(1,4).Any(index =>
                    v.Id.Value == new Guid($"73000000-0000-0000-0000-{index:x12}"))).ToList();
            if (venues.Count == 0) return null;
            host = tier == MeetTier.National ? venues[^1] : venues[0];
            var route = CityJourneyRegistry.Between(local.CityId,host.CityId);
            lead = Math.Max((int)tier,route?.BookingDays ?? 0);
            if (permit != null) lead = Math.Max(lead,CoastAgreement.PermitDays);
            decimal distance = route is { } road ? Math.Ceiling(road.Kilometres / 50m) : 0;
            journey = decimal.Round((10m * (int)tier + distance + (permit != null ? 5m : 0m))
                * world.EconomyAt(player.ClubAffinity,on).Transport,2);
        }
        return new(tier,sport,host.Id,certificate.Value,source.Value,skill,practice,journey,lead,
            (permit ?? border)?.Record,permit != null);
    }

    public HallPlacement Judge(int seed, DateOnly day)
    {
        var draw = CupPartners.Draw(FormattableString.Invariant(
            $"terrace/hall/draw/v1/{seed}/{Host.Value:N}/{Sport}/{day.DayNumber}"));
        // The seeded draw decides tied totals. The player has no fixed tie priority.
        int Opponent(int n) => 38 + (int)Tier * 5 + draw[n] % 32;
        return new(Math.Min(99, 38 + Skill + Practice + draw[0] % 35), Opponent(1),Opponent(2),Opponent(3),draw[4]);
    }
}

public sealed record HallPlacement(int Player, int Red, int Blue, int Green, int TieBreak)
{
    public int[] Table()
    {
        int[] scores = [Player,Red,Blue,Green];
        return Enumerable.Range(0,4).OrderByDescending(i => scores[i])
            .ThenBy(i => (i + TieBreak) % 4).ToArray();
    }
    public int Place() => Array.IndexOf(Table(),0) + 1;
    public string Summary() => FormattableString.Invariant($"meet · {Player} · {Red} · {Blue} · {Green} · {TieBreak}");
}

public readonly partial record struct CourtSlot
{
    public HallInvitation? Meet { get; init; }
}

public sealed partial record CourtSession
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public HallInvitation? Meet { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public HallPlacement? Placement { get; init; }
}
