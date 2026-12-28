using System.Security.Cryptography;
using System.Text.Json;

namespace Terrace.Core;

public enum HarbourStage { Filed, Delegated, Recognized, Retained, Returned }

// A single trial for the fictional port. The city may check an unchanged programme
// locally, but only the football union can accept that check for a match.
public sealed record HarbourCharter(OrganizationId Owner, CityId City, VenueId Ground, ClubId Club,
    Guid Region, Guid Union, EventId Show, EventId Artwork, DateOnly Filed, bool SupporterSeat)
{
    public const string Evidence = "PortProgrammeTrial";
    public static readonly CityId Port = new(Guid.Parse("72000000-0000-0003-0000-000000000001"));
    public DateOnly MunicipalDay() => Filed.AddDays(7);
    public DateOnly FootballDay() => Filed.AddDays(14);
    public DateOnly ReviewDay() => FootballDay().AddYears(1);

    // Reconstruct from the actual original print, including the vote at purchase.
    // No sponsor, audience member or personal belief is ever a jurisdictional key.
    public static HarbourCharter? From(WorldState world, Choreography order, DateOnly filing)
    {
        if (world.CircuitOrigin?.Key != SymbolRegistry.Pilot || filing > DateOnly.MaxValue.AddYears(-1).AddDays(-14) ||
            order.Outcome is not { Result:ChoreographyResult.Complete, OrganizerParticipants.Count:>0 } completed ||
            completed.ResolvedOn > filing || filing.DayNumber - completed.ResolvedOn.DayNumber > 365 ||
            order.Cancellation != null || order.Design is not { } design ||
            world.Fixtures.FirstOrDefault(f => f.Id == order.FixtureId) is not { Kind:FootballFixtureKind.Club, Result:not null } game ||
            completed.ResolvedOn != game.Date || world.GroundIdOf(game) is not { } venue ||
            !world.Venues.TryGetValue(venue,out var site) || site.CityId != Port ||
            world.RegionFor(Port) is not { } district ||
            world.RegisterFor(game.HomeClubId)?.AssociationOn(game.HomeClubId,filing) is not { } association)
            return null;
        var approval = world.MotifReviews.LastOrDefault(v => v.Owner == order.OrganizationId && v.Fixture == order.FixtureId &&
            v.Design == design.DesignId && v.Revision == design.Revision);
        if (approval is not { Verdict:MotifVerdict.Accepted, Caption:true } || approval.Ground != venue ||
            world.StandDesigns.FirstOrDefault(d => d.Id == design.DesignId)?.Revisions
                .FirstOrDefault(c => c.HistoryId == approval.Artwork) is not { } cut ||
            !TerraceMandate.Signed(MotifReview.Visible(cut))) return null;
        return new(order.OrganizationId,Port,venue,game.HomeClubId,district.Id,association.Id,
            completed.HistoryId,approval.Artwork,filing,approval.Motion==MotifMotion.Civic);
    }

    private EventId? FollowUp(WorldState world)
    {
        // Only a second, completed cultural edition before the review counts.
        // The first petition and a paid but unplayed repeat are insufficient.
        var original=world.Choreographies.Single(c => c.Outcome?.HistoryId==Show);
        // A delegate can document a later, separately approved edition of the same
        // project if an original holder carried it too. Its production time is never waived.
        var project=world.StandDesigns.Single(d=>d.Id==original.Design!.DesignId);
        bool KeepsSignature(MotifReview m) => m.Artwork==Artwork ||
            SupporterSeat && m.Revision>original.Design!.Revision &&
            project.Revisions.FirstOrDefault(r=>r.HistoryId==m.Artwork) is { } amended &&
            TerraceMandate.Signed(MotifReview.Visible(amended));
        var games = world.MotifReviews.Where(m => m.Owner == Owner && m.Ground == Ground &&
            m.Design == project.Id && KeepsSignature(m) &&
            m.Verdict == MotifVerdict.Accepted && m.Motion is MotifMotion.Programme or MotifMotion.Charter)
            .Select(m => (m.Fixture,m.Design,m.Revision)).ToHashSet();
        return world.Choreographies.Where(c => c.OrganizationId == Owner && c.ConfirmedOn >= FootballDay() &&
            c.Outcome is { Result:ChoreographyResult.Complete, OrganizerParticipants.Count:>0 } done &&
            done.ResolvedOn < ReviewDay() && c.Design is { } design && games.Contains((c.FixtureId,design.DesignId,design.Revision)) &&
            (design.Revision == original.Design!.Revision ||
                done.OrganizerParticipants.Intersect(original.Outcome!.OrganizerParticipants).Any()))
            .OrderBy(c => c.Outcome!.ResolvedOn).ThenBy(c => c.Id.Value).FirstOrDefault()?.Outcome?.HistoryId;
    }

    public HarbourStage? On(WorldState world, DateOnly day)
    {
        if (day > world.CurrentDate || day < Filed) return null;
        if (day < MunicipalDay()) return HarbourStage.Filed;
        if (day < FootballDay()) return HarbourStage.Delegated;
        if (day < ReviewDay()) return HarbourStage.Recognized;
        return FollowUp(world) == null ? HarbourStage.Returned : HarbourStage.Retained;
    }

    public bool Covers(WorldState world, MotifReview motion, DateOnly day) =>
        motion.Owner == Owner && motion.Ground == Ground && (motion.Artwork == Artwork || world.DistrictEdition(motion.Artwork,day)) &&
        motion.Motion is MotifMotion.Programme or MotifMotion.Charter &&
        motion.Verdict == MotifVerdict.Accepted &&
        world.RegisterFor(Club)?.AssociationOn(Club,day)?.Id == Union &&
        On(world,day) is HarbourStage.Recognized or HarbourStage.Retained;

    public HistoricalEvent Paper(WorldState world, DateOnly day)
    {
        if (day != Filed && day != MunicipalDay() && day != FootballDay() && day != ReviewDay())
            throw new ArgumentOutOfRangeException(nameof(day));
        var step = On(world,day) ?? throw new InvalidOperationException("The city has not published this record.");
        var proof = step == HarbourStage.Retained ? FollowUp(world) : null;
        Guid[] links = [Owner.Value,City.Value,Ground.Value,Club.Value,Region,Union,Show.Value,Artwork.Value,
            ..proof is { } id ? new[]{id.Value} : []];
        var hash = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { Charter=this, Stage=step, Day=day, Links=links }));
        return new(new EventId(new Guid(hash.AsSpan(0,16))),day,Evidence,"Fictional port programme · "+step,links)
            { RestrictedTo=[Owner] };
    }
}

public sealed partial class WorldState
{
    public HarbourCharter? Harbour { get; set; }
    public int ProgrammeDays(MotifReview vote,DateOnly day) =>
        vote.Caption && Harbour?.Covers(this,vote,day) != true ? 1 : 0;
}
