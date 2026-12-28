using System.Security.Cryptography;
using System.Text.Json;

namespace Terrace.Core;

// The clubs offer one replacement date after the late, one-place opening.
// Only the assembly can surrender the weekday rail reservation for this slot.
// Its booking and charge stay on file. The public notice contains no fare or names.
public sealed record CupSlot(DateOnly Filed,DateOnly From,DateOnly To,EventId Opening,
    EventId FirstResult,MatchdayPlanId Plan,Guid Payment,EventId Confirmation)
{
    public const string Switch="HarbourCupSaturday", Ticket="FerrybankRailEndorsement";

    public static CupSlot? Terms(WorldState world,InterruptedSeason notice,DateOnly day)
    {
        if (notice is not {Share:null,Reissued:{ } issue} || notice.On.DayNumber>DateOnly.MaxValue.DayNumber-77) return null;
        var printed=notice.Printed();
        var end=printed[1].Date;
        int delay=((int)DayOfWeek.Saturday-(int)end.DayOfWeek+7)%7;
        if (day<printed[0].Date || day>end.AddDays(-5) || delay==0 ||
            end.DayNumber>DateOnly.MaxValue.DayNumber-delay) return null;
        var saturday=end.AddDays(delay);
        if (!world.Venues.TryGetValue(InterruptedSeason.Park.Id,out var park) || park!=InterruptedSeason.Park ||
            !world.Fixtures.Any(f=>f.Id==InterruptedSeason.First && f.Date==printed[0].Date && f.Result!=null) ||
            world.Fixtures.Any(f=>f.Id!=InterruptedSeason.Second && f.Date==saturday &&
                (world.GroundIdOf(f)==park.Id || f.HomeClubId==HarbourLease.Northport || f.AwayClubId==HarbourLease.Northport ||
                f.HomeClubId==InterruptedSeason.TownClub.Id || f.AwayClubId==InterruptedSeason.TownClub.Id))) return null;
        if (world.History.FirstOrDefault(e=>e.Type=="FixtureResult" && e.Date==printed[0].Date &&
                e.RelatedEntityIds.FirstOrDefault()==InterruptedSeason.First.Value) is not {} result ||
            world.MatchdayPlans.FirstOrDefault(p=>p.FixtureId==InterruptedSeason.Second &&
                p.OrganizationId==HarbourLease.Assembly) is not {Venue:MatchdayVenue.Away,OptionId:"away-rail",Cost:>0} paid ||
            paid.ConfirmedOn<notice.Release() || paid.ConfirmedOn>day || paid.Cancellation?.CancelledOn<day ||
            !world.Transactions.Any(t=>t.Id==paid.TransactionId && t.Date==paid.ConfirmedOn &&
                t.Amount== -paid.Cost && t.Source==HarbourLease.Assembly.Value.ToString() && t.Category=="Away travel"))
            return null;
        return new(day,end,saturday,issue,result.Id,paid.Id,paid.TransactionId,paid.ConfirmationHistoryId);
    }

    private EventId IdFor(string type)=>new(new Guid(SHA256.HashData(
        JsonSerializer.SerializeToUtf8Bytes(new { Type=type, Offer=this })).AsSpan(0,16)));
    public HistoricalEvent Announcement()=>new(IdFor(Switch),Filed,Switch,
        FormattableString.Invariant($"Harbour Cup · Ferrybank Park · {From:yyyy-MM-dd} moved to {To:yyyy-MM-dd}."),
        [Opening.Value,FirstResult.Value,InterruptedSeason.Cup.Value,InterruptedSeason.Edition.Value,
            InterruptedSeason.Second.Value,InterruptedSeason.Park.Id.Value]);
    public HistoricalEvent Endorsement()=>new HistoricalEvent(IdFor(Ticket),Filed,Ticket,
        FormattableString.Invariant($"Group rail booking transferred to {To:yyyy-MM-dd}. No second charge."),
        [HarbourLease.Assembly.Value,InterruptedSeason.Second.Value,Plan.Value,Confirmation.Value,Payment,IdFor(Switch).Value])
        {RestrictedTo=[HarbourLease.Assembly]};
}
