using Terrace.Core;

namespace Terrace.Simulation;

public enum RehearsalReason { SmallParty, UnisonAfterSplit, AnsweringEnd, Rotate, Tradition, ShortWindow }
public sealed record RehearsalChoice(ChantOption Terms, bool Pair, RehearsalReason Reason);

public sealed partial class CampaignSimulator
{
    /// <summary>Offer one playable version. No rehearsal is scheduled until the
    /// player confirms the quote. Another group's plans are never used.</summary>
    public RehearsalChoice? SuggestRehearsal(OrganizationId group, FixtureId match)
    {
        if (!IsPlayerControlled(group) || MatchdayPlanFor(group,match) is not { Outcome:null } ticket) return null;
        var fixture=GetFixture(match);
        if (fixture.Date<=_world.CurrentDate || fixture.Result!=null) return null;
        var pulse=PreviewChant(group,match,ChantCatalog.NorthBankPulse);
        bool Feasible(ChantOption option) => option.UnavailableReason==null && option.ProjectedVoices>=option.RequiredVoices;
        if (!Feasible(pulse)) return null;
        var last=_world.ChantPlans.Where(c=>c.OrganizationId==group && c.Outcome is { Voices.Count:>0 } song &&
            song.PerformedOn<fixture.Date && song.PerformedOn>=fixture.Date.AddYears(-2))
            .MaxBy(c=>c.Outcome!.PerformedOn);
        if (last?.Outcome?.Performance==ChantPerformance.Fragmented)
            return new(pulse,false,RehearsalReason.UnisonAfterSplit);
        var echo=PreviewChant(group,match,ChantCatalog.TwoEndsEcho);
        if (echo.Continuity==ChantContinuity.Carried && Feasible(echo))
            return new(echo,false,RehearsalReason.Tradition);
        if (pulse.Continuity==ChantContinuity.Carried)
            return new(pulse,false,RehearsalReason.Tradition);
        // Keep the familiar pattern where possible. A larger call should
        // never be recommended to a travelling group on its first outing.
        var rotate=last?.MotifId==ChantCatalog.NorthBankPulse;
        if (Feasible(echo) && (rotate || last==null && ticket.Venue==MatchdayVenue.Home))
            return new(echo,false,rotate?RehearsalReason.Rotate:RehearsalReason.AnsweringEnd);
        if (rotate && !Feasible(echo) && ticket.Venue==MatchdayVenue.Home)
        {
            var pair=PreviewChant(group,match,ChantCatalog.TwoEndsEcho,true);
            if (Feasible(pair)) return new(pair,true,RehearsalReason.Rotate);
        }
        return new(pulse,false,fixture.Date.DayNumber-_world.CurrentDate.DayNumber<echo.Motif.RehearsalDays
            ? RehearsalReason.ShortWindow : last?.MotifId==ChantCatalog.TwoEndsEcho
                ? RehearsalReason.Rotate : RehearsalReason.SmallParty);
    }
}
