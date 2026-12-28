using Terrace.Core;

namespace Terrace.Simulation;

public sealed record OpenPrintEvening(CommunityEventPreview Preview, CharacterId Teacher, CharacterId Pupil,
    bool Captions);

public sealed partial class CampaignSimulator
{
    private bool AvailableAtPress(Character person, DateOnly date, OrganizationId host)
    {
        if (person.Id == _world.Career?.CharacterId || person.Age(date) is <18 or >=65 ||
            person.SteppedBackOn <= date ||
            (person.Locality ?? _world.Clubs[person.ClubAffinity].City) != _world.Cities[DepotPlacement.Destination].Name ||
            _world.MembershipCandidacies.Any(b => b.CharacterId == person.Id && b.IsOpen)) return false;
        foreach (var other in _world.Organizations.Values)
        {
            if (!other.Members.TryGetValue(person.Id,out var role)) continue;
            if (role is MembershipStatus.InactiveMember or MembershipStatus.Candidate or MembershipStatus.ExpelledMember)
                return false;
            if (other.Id == host || !WorldState.IsCurrentMember(role)) continue;
            if (other.ClubId != DepotPlacement.Club ||
                _world.CommunityEvents.Any(e => e.OrganizationId == other.Id && e.EventDate == date) ||
                _world.OrganizationRelationships.Any(r => (r.From == host && r.To == other.Id || r.To == host && r.From == other.Id) &&
                    (r.Trust < 0 || r.Affinity < 0))) return false;
        }
        return !_world.CommunityEvents.Any(e => e.OrganizationId != host && e.EventDate == date &&
            e.Outcome?.Participants.Contains(person.Id) == true);
    }

    // One return per year. Even without the older printer, a former pupil can run a local
    // session or teach a cohort born since their own credit. Membership uses the normal roster.
    private bool CanReturnToPress(PrintLesson lesson, PrintResidency stay, DateOnly on)
    {
        if (on.DayNumber - lesson.On.DayNumber < 7 ||
            !AvailableAtPress(GetCharacter(lesson.Pupil),on,stay.Host) ||
            lesson.AdditionalClub() is { } club &&
            _world.Fixtures.Any(f => f.Date == on && (f.HomeClubId == club || f.AwayClubId == club))) return false;
        return !_world.CommunityEvents.Any(e => e.OrganizationId == stay.Host && e.Kind == CommunityEventKind.Culture &&
            e.EventDate > lesson.On && e.EventDate.Year == on.Year &&
            e.Outcome is {Result:CommunityEventResult.Completed} done && done.Participants.Contains(lesson.Pupil));
    }

    private PrintLesson? NewPrintPair(PrintResidency stay, DateOnly on, DateOnly booked)
    {
        if (!stay.Settled || stay.ReviewOn() > booked) return null;
        var last = _world.PrintLessons.LastOrDefault();
        if (last != null && on.Year - last.On.Year < 18) return null;
        var mentor = last?.Pupil ?? PrintResidency.Guest;
        foreach (var entry in _world.History.AsEnumerable().Reverse())
        {
            if (entry.Type != SupporterIntake.HistoryType || !entry.RelatedEntityIds.Contains(DepotPlacement.Club.Value) ||
                !TryReadArrival(entry,out var id) || !_world.Characters.TryGetValue(id,out var pupil) ||
                !PrintLesson.FromIntake(_world,entry,pupil,booked,on,last?.On) ||
                !AvailableAtPress(pupil,on,stay.Host) || !CanStudy(GetOrganization(stay.Host),mentor,pupil)) continue;
            return new PrintLesson(mentor,id,entry.Id,default,on,PrintLesson.WantsCaptions(_world.RandomSeed,id),default);
        }
        return null;
    }

    private IReadOnlyList<CharacterId> PrintRoster(PrintResidency stay, IReadOnlyList<CharacterId> crew,
        int capacity, DateOnly date, CommunityEventScale scale, DateOnly booked, out PrintLesson? pair)
    {
        pair = null;
        if (crew.Count == 0 || crew.Count >= capacity || _world.IsDissolved(stay.Host)) return crew;
        var last = _world.PrintLessons.LastOrDefault();
        bool seated = last != null && crew.Contains(last.Pupil);
        bool original = stay.CanHelp(_world,date,crew);
        bool returner = last != null && (seated || !GetOrganization(stay.Host).Members.ContainsKey(last.Pupil)) &&
            CanReturnToPress(last,stay,date);
        // A previous pupil recruited by this host already has a seat. Count that person once.
        int needed = seated ? 1 : 2;
        if (scale == CommunityEventScale.Open && crew.Count + needed >= 4 && capacity - crew.Count >= needed &&
            (last == null ? original : returner))
        {
            pair = NewPrintPair(stay,date,booked);
            if (pair != null)
            {
                var teacher = pair.Teacher;
                return [..crew.Where(id => id != teacher), pair.Pupil, teacher];
            }
        }
        if (original) return [..crew, PrintResidency.Guest];
        return returner && !seated ? [..crew, last!.Pupil] : crew;
    }

    public OpenPrintEvening? NextOpenPrintEvening(OrganizationId host)
    {
        if (_world.PrintStay is not {Settled:true} stay || stay.Host != host || !IsPlayerControlled(host)) return null;
        var group = GetOrganization(host);
        var lead=CommunityLeadDays(host,CommunityEventKind.Culture,CommunityEventScale.Open);
        for (int d=lead; d<=CommunityEventCatalog.MaximumPlanningDays && _world.CurrentDate.DayNumber<=DateOnly.MaxValue.DayNumber-d; d++)
        {
            var on = _world.CurrentDate.AddDays(d);
            if (CommunityCalendarReason(group,CommunityEventKind.Culture,on,lead) != null) continue;
            CommunityVenueRoster(group,CommunityEventKind.Culture,on,CommunityEventScale.Open,_world.CurrentDate,out var pair);
            if (pair != null)
                return new(PreviewCommunityEvent(host,CommunityEventKind.Culture,CommunityEventScale.Open,on),
                    pair.Teacher,pair.Pupil,pair.Captions);
        }
        return null;
    }

    private void CreditPrintLesson(PrintLesson pair, CommunityEvent session)
    {
        var prior = _world.PrintLessons.LastOrDefault()?.Credit ?? _world.PrintStay!.Decision!.Value;
        var taught = pair with { Session=session.Id };
        var h = AddHistory(pair.On,PrintLesson.Type,taught.Caption(),
            taught.References(session.OrganizationId,prior,session.Outcome!.HistoryId));
        _world.PrintLessons.Add(taught with {Credit=h.Id});
        GetCharacter(pair.Pupil).Skills.Add(CharacterSkill.CulturalWork);
        ShiftPersonalTie(pair.Pupil,pair.Teacher,10,5,true);
        ShiftPersonalTie(pair.Teacher,pair.Pupil,6,4,true);
    }
}
