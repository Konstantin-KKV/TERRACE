using Terrace.Core;

namespace Terrace.Simulation;

public sealed record CityExchangeOffer(CityExchange Meeting, PassportStamp MyEnd, PassportStamp OtherEnd);

public sealed partial class CampaignSimulator
{
    // One joint entry, not a way to acquire the other club's stamp or a membership.
    public IReadOnlyList<CityExchangeOffer> ProgrammeSwaps()
    {
        if (_world.Career is not { IsPersonalMode: true, IsRetired: false, SectionFriends.Count: > 0 } career) return [];
        var me = career.CharacterId;
        var club = _world.PrimaryClub(me);
        var day = _world.CurrentDate;
        if (InTransit(career, day) || ItineraryAt(career, day) != null || _world.FootballOn(club, day) ||
            SportingCommitment(career, day) || _world.SectionDuty(me, day) || career.CityExchanges?.Any(e => e.On == day) == true)
            return [];
        var local = LocalityOf(GetCharacter(me));
        var spent = (career.CityExchanges ?? []).Select(e => e.Mine).ToHashSet();
        var dates = _world.PassportStamps.Where(s => s.Venue == MatchdayVenue.Home &&
            s.Date >= career.StartedOn && s.City == local && day.DayNumber - s.Date.DayNumber is >= 1 and <= CityExchange.Window)
            .ToLookup(s => s.CharacterId);
        if (!dates.Contains(me)) return [];
        var offers = new List<CityExchangeOffer>();
        foreach (var first in career.SectionFriends.Where(s => s.Introduction == null))
        {
            var friend = first.Contact;
            var group = GetOrganization(first.Circle);
            var person = GetCharacter(friend);
            if (group.ClubId == club || !dates.Contains(friend) || LocalityOf(person) != local ||
                person.SteppedBackOn <= day || _world.PrimaryClub(friend) != group.ClubId ||
                _world.FootballOn(group.ClubId, day) || _world.SectionDuty(friend, day) || ResidentBusy(friend, day) ||
                _world.PassportStamps.Any(s => s.Date == day && (s.CharacterId == friend || s.CharacterId == me)) ||
                _world.CommunityEvents.Any(e => e.EventDate == day && e.Outcome is { } result &&
                    (result.Participants.Contains(friend) || result.Participants.Contains(me))) ||
                TieOf(friend, me) is not { Known:true, Trust:>=0 } || TieOf(me, friend) is not { Known:true, Trust:>=0 })
                continue;
            var ticket = career.SectionPasses!.Single(s => s.Match == first.Match);
            if (CareerChoiceBlockedReason(career, CareerCommitmentKind.MeetSupporter, group,
                friend, null, hallVisit:ticket) != null) continue;
            foreach (var mine in dates[me].Where(s => s.HostClubId == club && !spent.Contains(s.HistoryId) && s.Date > first.Day))
            {
                var theirs = dates[friend].FirstOrDefault(s => s.OrganizationId == group.Id && s.Date == mine.Date);
                if (theirs == null || theirs.HostClubId != group.ClubId) continue;
                var home = GetFixture(mine.FixtureId);
                if (_world.GroundIdOf(home) is not { } address || !_world.Venues.TryGetValue(address, out var venue) ||
                    !CityExchange.Neighbours(_world, mine, theirs, home, GetFixture(theirs.FixtureId), venue.CityId)) continue;
                var exchange = new CityExchange(friend, group.Id, first.Receipt, mine.HistoryId, theirs.HistoryId,
                    venue.CityId, mine.Date, day, default, default);
                offers.Add(new(exchange, mine, theirs));
            }
        }
        return offers.OrderByDescending(x => x.Meeting.Played).ThenBy(x => x.Meeting.Friend.Value)
            .DistinctBy(x => (x.Meeting.Mine, x.Meeting.Friend)).ToArray();
    }

    public CityExchange SwapProgrammes(CityExchangeOffer request)
    {
        if (!ProgrammeSwaps().Contains(request))
            throw new InvalidOperationException("The two programmes can no longer be exchanged.");
        var career = ActiveCareer();
        var me = career.CharacterId;
        var m = request.Meeting;
        ShiftPersonalTie(me, m.Friend, 2, 1, true);
        ShiftPersonalTie(m.Friend, me, 2, 1, true);
        RecordCareerCommitment(career, CareerCommitmentKind.MeetSupporter,
            $"Compared the programmes from {request.MyEnd.Ground} and {request.OtherEnd.Ground} with {Name(m.Friend)}.",
            m.Circle, m.Friend, privateMeeting:true);
        m = m with { Action = career.Commitments[^1].RecordId };
        var note = AddPersonalHistory(CityExchange.Evidence, m.Summary(), m.Sources(me));
        m = m with { Receipt = note.Id };
        (career.CityExchanges ??= []).Add(m);
        return m;
    }
}
