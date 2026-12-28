using Terrace.Core;

namespace Terrace.Simulation;

public sealed record StandReopening(DateOnly Since, EventId Rule, EventId Protest, DateOnly LastProtest,
    int Returning, int Waiting, bool MissingContact, DateOnly? Planned, EveningDraft? Offer);

public sealed partial class CampaignSimulator
{
    private sealed record ReturnWindow(AccessDecision Opening, Dictionary<FixtureId, DateOnly> Protests,
        SupporterBoycott[] Votes);

    // Every count is derived from dated records. Old saves need no synthetic memories or new format.
    private ReturnWindow? ReopeningWindow(Organization group, DateOnly on)
    {
        if (_world.ClubTransitions.Count == 0 || DomesticInstitutionOf(group.Id) is not { } policy ||
            policy.ClubId != group.ClubId || policy.Boycotts.Count < 2 || policy.AccessReviews == null)
            return null;
        static bool Open(AccessScope scope) => scope is AccessScope.Repealed or AccessScope.Suspended;
        if (WorldState.AdoptedAccessOn(policy,on) is not {} ruling || !Open(ruling.After)) return null;
        // Retaining a suspension or converting it into repeal does not reset progress.
        var opening = policy.AccessReviews.LastOrDefault(h => h.Decision is {} d && d.EffectiveOn <= on &&
            Open(d.After) && !Open(d.Before))?.Decision;
        if (opening == null || on.DayNumber - opening.EffectiveOn.DayNumber >= 365) return null;
        var earlier = policy.AccessReviews.LastOrDefault(h => h.Decision is {} d && d.EffectiveOn < opening.EffectiveOn &&
            Open(d.Before) && !Open(d.After))?.Decision?.EffectiveOn ?? policy.TransferOn;
        var votes = policy.Boycotts.Where(v => v.OrganizationId == group.Id && v.Result is {Participation.Count: > 0}
            && v.On < opening.EffectiveOn).ToArray();
        if (votes.Length < 2) return null;
        var ids = votes.Select(v => v.FixtureId).ToHashSet();
        var dates = _world.Fixtures.Where(f => ids.Contains(f.Id) && f.Date >= earlier && f.Date < opening.EffectiveOn)
            .ToDictionary(f => f.Id, f => f.Date);
        return dates.Count < 2 ? null : new(opening,dates,votes.Where(v => dates.ContainsKey(v.FixtureId)).ToArray());
    }

    private bool WaitingForReturn(Organization group, Fixture game, CharacterId member) =>
        game.HomeClubId == group.ClubId && game.Kind == FootballFixtureKind.Club &&
        _world.Career?.CharacterId != member && ReopeningWindow(group,game.Date) is {} period &&
        ReturnStatus(group,member,period,game.Date).Waiting;

    private (bool Affected, bool Waiting, bool CanMeet) ReturnStatus(Organization group, CharacterId member,
        ReturnWindow period, DateOnly on, IReadOnlyList<CharacterId>? invited = null)
    {
        var missed = period.Votes.Where(v => v.Result!.Participation.Contains(member))
            .Select(v => period.Protests[v.FixtureId]).Distinct().OrderDescending().Take(2).ToArray();
        if (missed.Length < 2 || missed[0].DayNumber - missed[1].DayNumber > 730) return (false,false,false);
        var since = period.Opening.EffectiveOn;
        var home = _world.MatchdayPlans.Where(p => p.OrganizationId == group.Id && p.Venue == MatchdayVenue.Home &&
            p.Outcome is {} r && r.ResolvedOn < on).ToArray();
        // An actual subsequent home appearance wins, including in an older save.
        if (home.Any(p => p.Outcome!.ResolvedOn > missed[0] && p.Outcome.Attendees.Contains(member))) return (true,false,false);
        var active = MatchdayRoster(group).ToHashSet();
        var witnesses = home.Where(p => period.Protests.ContainsKey(p.FixtureId)).SelectMany(p => p.Outcome!.Attendees)
            .Where(other => other != member && active.Contains(other) && _world.TakesGroupPlace(group.Id,other))
            .ToHashSet();
        var familiar = home.Any(p => p.Outcome!.ResolvedOn < missed[1] && p.Outcome.Attendees.Contains(member)
            && p.Outcome.Attendees.Any(witnesses.Contains));
        var elapsed = on.DayNumber - since.DayNumber;
        if (elapsed >= (familiar ? 90 : SupportsBoycott(member) ? 365 : 180)) return (true,false,false);

        // A later intake can bring people together even after the old contacts leave.
        var arrivals=ArrivalsSince(group.ClubId,missed[0],on);
        // A public announcement alone cannot repair a link. One preparatory
        // evening can count only for a pair that actually shared the room.
        var reading=arrivals.Count==0 ? null : ReadingNotice(group.Id,period.Opening.Record);
        bool read=reading!=null && _world.CommunityEvents.Any(e=>e.Id.Value==reading.RelatedEntityIds.ElementAt(2) &&
            e.EventDate<on && e.Outcome is {Result:CommunityEventResult.Completed} room &&
            room.Participants.Contains(member) && room.Participants.Any(other=>other!=member && arrivals.Contains(other)));
        var nights = _world.CommunityEvents.Where(e => e.OrganizationId == group.Id && e.Kind == CommunityEventKind.Culture &&
            e.EventDate >= since && e.EventDate < on && e.Outcome is {Result:CommunityEventResult.Completed} outcome &&
            outcome.Participants.Contains(member) && outcome.Participants.Any(other => other != member &&
                (witnesses.Contains(other) || arrivals.Contains(other))))
            .Select(e => e.EventDate).Distinct().Count();
        var together = invited != null && invited.Contains(member) && invited.Any(p => p != member &&
            (witnesses.Contains(p) || arrivals.Contains(p)));
        return (true, nights + (read ? 1 : 0) < (familiar ? 1 : 2), together);
    }

    public StandReopening? StandReturnAfterVote(OrganizationId owner)
    {
        var group = GetOrganization(owner);
        if (!IsPlayerControlled(owner) || ReopeningWindow(group,_world.CurrentDate) is not {} period) return null;
        var tomorrow = _world.CurrentDate == DateOnly.MaxValue ? _world.CurrentDate : _world.CurrentDate.AddDays(1);
        var people = MatchdayRoster(group).Where(p => p != _world.Career?.CharacterId && _world.TakesGroupPlace(owner,p))
            .Select(p => ReturnStatus(group,p,period,tomorrow)).Where(r => r.Affected).ToArray();
        if (people.Length == 0) return null;
        var waiting = people.Count(r => r.Waiting);
        var latest = period.Votes.MaxBy(v => period.Protests[v.FixtureId])!;
        var pending = _world.CommunityEvents.FirstOrDefault(e => e.OrganizationId == owner &&
            e.Kind == CommunityEventKind.Culture && e.Outcome == null);
        var draft = waiting > 0 && pending == null ? NextStoryEvening(owner) : null;
        var missing = false;
        if (draft != null)
        {
            var invited = CommunityVenueRoster(group,CommunityEventKind.Culture,draft.Preview.Date,
                draft.Scale,_world.CurrentDate,out _).Roster;
            missing = !invited.Any(p => p != _world.Career?.CharacterId && _world.TakesGroupPlace(owner,p) &&
                ReturnStatus(group,p,period,tomorrow,invited) is {Waiting:true, CanMeet:true});
        }
        return new(period.Opening.EffectiveOn, period.Opening.Record, latest.Result!.RecordId,
            period.Protests[latest.FixtureId], people.Length-waiting, waiting, missing, pending?.EventDate,
            missing ? null : draft);
    }

    public void ArrangeReturnEvening(EveningDraft draft)
    {
        if (StandReturnAfterVote(draft.Owner)?.Offer is not {} current ||
            current.Preview.Date != draft.Preview.Date || current.Preview.Cost != draft.Preview.Cost ||
            current.Funding.FundId != draft.Funding.FundId || current.Scale != draft.Scale)
            throw new InvalidOperationException("The date or funding for this meeting has changed.");
        ScheduleCommunityEvent(current.Owner,CommunityEventKind.Culture,current.Scale,current.Preview.Date,current.Funding.FundId);
    }
}
