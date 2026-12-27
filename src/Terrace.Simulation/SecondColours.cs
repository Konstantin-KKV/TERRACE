using Terrace.Core;

namespace Terrace.Simulation;

public sealed record ClubChoice(ClubId Team, ClubFollowing? Current, ClubFollowing? Choice, Fixture? Next,
    PersonalTripOffer? Offer, PersonalTrip? Pending, int Visits);

public sealed partial class CampaignSimulator
{
    private bool SideTicketDay(PersonalCareer career, DateOnly day) => career.Trips.Any(t =>
        t.OtherSide.HasValue && !PersonalRefund.Closed(t) && GetFixture(t.FixtureId).Date == day);

    public IReadOnlyList<ClubChoice> OtherClubChoices()
    {
        var career = ActiveCareer();
        if (!GroundTransfer.Pilot(_world)) return [];
        var who = career.CharacterId;
        var today = _world.CurrentDate;
        var primary = GetCharacter(who).ClubAffinity;
        var grounds = _world.PassportStamps.Where(s => s.CharacterId == who && s.Venue == MatchdayVenue.Away &&
                s.Date >= career.StartedOn).Select(s => s.HostClubId)
            .Concat((career.AwayDays ?? []).Where(d=>career.Origin?.Reason is ClubReason.Family or ClubReason.FormerTown &&
                d.Result==AwayDayResult.FamilyTime).Select(d=>GetFixture(d.Fixture).HomeClubId))
            .Concat((career.OtherClubs ?? []).Select(e => e.Other)).Distinct().OrderBy(id => id.Value);
        var result = new List<ClubChoice>();
        foreach (var team in grounds)
        {
            var current = career.LatestClub(team);
            var pending = career.Trips.FirstOrDefault(t => t.OtherSide != null && t.Result == null &&
                GetFixture(t.FixtureId).AwayClubId == team);
            var choice = pending == null && !career.IsRetired ? ClubFollowing.Choice(_world,career,team,today,current) : null;
            if (choice == null && current == null) continue;
            var next = current?.Active() == true ? _world.Fixtures.Where(f =>
                f.Date > today && f.Result == null && ClubFollowing.ThirdGround(_world,current,f) &&
                !career.Trips.Any(t => t.FixtureId == f.Id)).OrderBy(f => f.Date).ThenBy(f => f.Id.Value).FirstOrDefault() : null;
            var offer = current != null && next != null && pending == null && !career.IsRetired
                ? QuotePersonalTrip(career,next,PersonalTravel.AwayExpress,current) : null;
            int visits = career.Trips.Count(t => t.OtherSide != null && t.Result == PersonalTripResult.Attended &&
                GetFixture(t.FixtureId).AwayClubId == team);
            result.Add(new(team,current,choice,next,offer,pending,visits));
        }
        return result;
    }

    public ClubFollowing RecordClubChoice(ClubFollowing choice)
    {
        var career = ActiveCareer();
        if (OtherClubChoices().FirstOrDefault(c => c.Team == choice.Other)?.Choice != choice)
            throw new InvalidOperationException("Recheck both passport entries and any outstanding ticket.");
        var h = AddPersonalHistory(ClubFollowing.Evidence,choice.Caption(),choice.References(career.CharacterId));
        var entry = choice with { Record=h.Id };
        (career.OtherClubs ??= []).Add(entry);
        return entry;
    }

    public void VisitOtherClub(ClubChoice selection)
    {
        if (selection.Current == null || selection.Offer is not { UnavailableReason:null } ||
            selection.Next == null || OtherClubChoices().FirstOrDefault(c => c.Team == selection.Team) != selection)
            throw new InvalidOperationException("The selected trip is no longer available.");
        BookPersonalTrip(selection.Next.Id,PersonalTravel.AwayExpress,false,selection.Current);
    }
}
