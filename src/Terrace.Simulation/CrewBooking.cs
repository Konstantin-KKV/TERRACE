using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>One actionable group fare for a personally reserved match date.
/// A seat is only projected, even after the fare has been paid.</summary>
public sealed record CrewBooking(OrganizationId Group, FixtureId Fixture, DateOnly LastDay,
    string Option, decimal Fare, decimal Remaining, int Hours, int Projected, int Eligible);

public sealed record CrewQuote(OrganizationId Group, FixtureId Fixture, DateOnly Offered, int Hours,
    MatchdayPlanPreview Terms);

public sealed partial class CampaignSimulator
{
    public bool SignedTravelShortfall(OrganizationId group, FixtureId match)
    {
        if (_world.Career is not { IsPersonalMode: true, AwayDays: { } days } career ||
            days.Find(d => d.Fixture == match && d.Group == group) is not
                { Result: null, Choice: AwayDayChoice.WithGroup } plan ||
            plan.Day <= _world.CurrentDate || MatchdayPlanFor(group, match) != null ||
            CancelledMatchdayPlanFor(group, match) != null || _world.IsDissolved(group) ||
            !VotingMembers(GetOrganization(group)).Contains(career.CharacterId)) return false;
        return GroupTravelShortfall(group, GetFixture(match));
    }

    public CrewBooking? SignedDeparture(OrganizationId group, FixtureId match)
    {
        if (_world.Career is not { IsPersonalMode: true, AwayDays: { } days } career ||
            days.Find(d => d.Fixture == match && d.Group == group) is not
                { Result: null, Choice: AwayDayChoice.WithGroup } plan ||
            plan.Day <= _world.CurrentDate || MatchdayPlanFor(group, match) != null ||
            CancelledMatchdayPlanFor(group, match) != null ||
            PersonalDutyBlock(group, CareerDutyKind.ArrangeTravel) != null)
            return null;

        var fare = PersonalGroupTravelOffers(group, match).Where(o => o.UnavailableReason == null &&
            o.ProjectedAttendance > 0).OrderBy(o => o.Option.Cost).ThenBy(o => o.BookingDays)
            .ThenBy(o => o.Option.Id, StringComparer.Ordinal).FirstOrDefault();
        if (fare == null) return null;
        return new(group, match, plan.Day.AddDays(-fare.BookingDays), fare.Option.Id,
            fare.Option.Cost, fare.BalanceAfter, career.DutyHours(_world,group,CareerDutyKind.ArrangeTravel,
                _world.CurrentDate), fare.ProjectedAttendance, fare.EligibleRoster);
    }

    // Reject a changed balance, price, seat forecast or duty hours. Never
    // let opening the deadline select a group payment on the player's behalf.
    public MatchdayPlan ArrangeFromQuote(CrewQuote quote)
    {
        var career = ActiveCareer();
        if (quote?.Terms == null || quote.Offered != _world.CurrentDate || quote.Terms.UnavailableReason != null ||
            career.DutyHours(_world,quote.Group,CareerDutyKind.ArrangeTravel,quote.Offered) != quote.Hours ||
            !PersonalGroupTravelOffers(quote.Group,quote.Fixture).Contains(quote.Terms))
            throw new InvalidOperationException("Recheck this group's travel terms.");
        return ArrangePersonalGroupTravel(quote.Group,quote.Fixture,quote.Terms.Option.Id);
    }
}
