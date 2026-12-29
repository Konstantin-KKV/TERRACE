using Terrace.Core;

namespace Terrace.Simulation;

public enum CityPlaceKind { Informal, Workshop, Renovating, Fitted, Court, Gallery, SupportersPub, ClubShop, Square }

public sealed record CityPlaceFile(CitySession Session, CityPlaceKind Kind, DateOnly? ReadyOn,
    IReadOnlyList<CityVisit> Visits, IReadOnlyList<CitySession> Dates)
{
    public DateOnly? Since { get; init; }
}

public enum CityBlock { Closed, WrongCity, MembersOnly, NoExhibition, Fixture, Reserved, Renovation,
    Full, NoHost, Hours, Funds, AlreadyVisited, AlreadyMet, Dissolved, Stocktake, Recovery, SportsBooking, Travelling, Contact }

public sealed record CitySession(DateOnly Day,CityActivity Activity,OrganizationId Group,string City,string Place,
    int Capacity,HeadquartersDecisionId? Tenancy,Guid? Venue,decimal Rate,IReadOnlyList<CharacterId> Crew,CityBlock? Block)
{
    public FixtureId? SaturdayFixture { get; init; }
    public CharacterId? PreferredHost { get; init; }
    public decimal Cost => CityVisit.Quote(Activity,Rate);
    public CharacterId? Host => Crew.Count > 0 ? Crew[0] : null;
}

public sealed partial class CampaignSimulator
{
    /// <summary>The atlas may list hosts without opening the personal journal.
    /// No access to meetings, receipts or private plans is granted in group mode.</summary>
    public IReadOnlyList<Organization> LocalHosts(string town)
    {
        if (_world.Career is not { } career || LocalityOf(GetCharacter(career.CharacterId)) != town) return [];
        var hosts=OrganizationsOf(career).Where(group => LocalityOf(group) == town && !_world.IsDissolved(group.Id)).ToList();
        if (HouseholdMove.PrintGuest(career,PrintResidency.Assembly,CityActivity.PrintTable,_world.CurrentDate) &&
            _world.Organizations.TryGetValue(PrintResidency.Assembly,out var assembly) &&
            LocalityOf(assembly)==town && !_world.IsDissolved(assembly.Id) && hosts.All(o=>o.Id!=assembly.Id)) hosts.Add(assembly);
        return hosts;
    }

    // A group journey spans real dates. Spare hours on a coach or between
    // fixtures cannot be spent at the home ground. Keep the fixture's own
    // closure reason on matchday and release legs when a trip falls through.
    private bool InTransit(PersonalCareer career, DateOnly day) =>
        career.AwayDays?.Any(d => d.Choice == AwayDayChoice.WithGroup && d.Day != day && d.ReservedOn(day) > 0) == true ||
        JourneyHomeHours(day) > 0 || StopoverHours(day) > 0 ||
        career.Trips.Exists(t=>t.Stay?.Match==day && !PersonalRefund.Closed(t));

    private static bool SportingCommitment(PersonalCareer career, DateOnly day) =>
        career.Sport?.Any(s => s.Day == day && s.Result is null or CourtResult.Completed) == true;

    /// <summary>A dated preview, never a reservation. The door rechecks the whole offer.</summary>
    public IReadOnlyList<CitySession> CityCalendar(OrganizationId group,int days = 7,bool includePublic = false)
    {
        var from = _world.CurrentDate;
        var sessions = new List<CitySession>();
        bool visiting = _world.Career is {} guest && HouseholdMove.PrintGuest(guest,group,CityActivity.PrintTable,from)
            && !SameCareerClub(guest,GetOrganization(group));
        bool publicPlaces = includePublic && CivicPlace.Covers(_world,group,LocalityOf(GetOrganization(group)));
        for (int n = 0; n < Math.Clamp(days,1,14) && from.DayNumber + n <= DateOnly.MaxValue.DayNumber; ++n)
        {
            var day = from.AddDays(n);
            foreach (var kind in Enum.GetValues<CityActivity>())
                if ((!visiting || kind==CityActivity.PrintTable) &&
                    (publicPlaces || CivicPlace.For(kind) == null) &&
                    (CityVisit.Scheduled(kind,day) || CityVisit.MovedFor(_world,group,kind,day)!=null ||
                        OralLeaf.PassingOffer(_world,group,kind,day)!=null))
                    sessions.Add(PreviewCitySession(group,kind,day));
        }
        return sessions;
    }

    public CitySession PreviewCitySession(OrganizationId group,CityActivity activity,DateOnly day,CharacterId? preferred = null) =>
        LocalSession(group,activity,day,null,preferred);

    /// <summary>Place history follows the specific tenancy, court or exhibition.
    /// Two rentals of the same address are not the same room in the journal.</summary>
    public CityPlaceFile CityPlace(OrganizationId group, CityActivity activity, DateOnly day)
    {
        var career = ActiveCareer();
        var session = PreviewCitySession(group,activity,day);
        if (session.Block == CityBlock.WrongCity || !LocalHosts(session.City).Any(host => host.Id == group))
            throw new InvalidOperationException("This place is not in the local calendar.");
        var rent = session.Tenancy == null ? null : _world.HeadquartersDecisions.Single(d => d.Id == session.Tenancy);
        var refit = rent == null ? null : _world.HeadquartersImprovementOf(rent.Id);
        var kind = activity switch
        {
            CityActivity.SupportersPub => CityPlaceKind.SupportersPub,
            CityActivity.ClubShop => CityPlaceKind.ClubShop,
            CityActivity.Square => CityPlaceKind.Square,
            CityActivity.Training => CityPlaceKind.Court,
            CityActivity.Exhibition => CityPlaceKind.Gallery,
            _ when rent == null => CityPlaceKind.Informal,
            _ when refit == null || refit.StartedOn > day => CityPlaceKind.Workshop,
            _ when refit.ReadyOn > day => CityPlaceKind.Renovating,
            _ => CityPlaceKind.Fitted
        };
        bool Same(Guid? venue, HeadquartersDecisionId? lease, string city, string place) =>
            lease == session.Tenancy && venue == session.Venue && city == session.City && place == session.Place;
        var past = (career.CityVisits ?? []).Where(v => v.Group == group && v.Activity == activity &&
            Same(v.Venue,v.Tenancy,v.City,v.Place)).OrderByDescending(v => v.On).ToArray();
        var dates = CityCalendar(group,14,CivicPlace.For(activity) != null).Where(s => s.Activity == activity &&
            Same(s.Venue,s.Tenancy,s.City,s.Place)).ToArray();
        return new(session,kind,refit?.ReadyOn,past,dates) { Since = rent?.EffectiveOn };
    }

    /// <summary>Another open door today, otherwise the first available date in
    /// the same fortnight. This is a new quote, not a transfer or a reservation.</summary>
    public IReadOnlyList<CitySession> CityAlternatives(CitySession closed)
    {
        if (closed == null || !Enum.IsDefined(closed.Activity) || !_world.Organizations.ContainsKey(closed.Group) ||
            closed.Day < _world.CurrentDate || closed.Day.DayNumber - _world.CurrentDate.DayNumber > 13) return [];
        var session = PreviewCitySession(closed.Group,closed.Activity,closed.Day);
        if (session.Block is not (CityBlock.Full or CityBlock.Reserved or CityBlock.Renovation or
            CityBlock.Fixture or CityBlock.NoHost or CityBlock.Stocktake or CityBlock.Recovery or
            CityBlock.SportsBooking or CityBlock.Travelling)) return [];

        var hosts = LocalHosts(session.City).Where(o => session.Activity != CityActivity.Exhibition || o.Id == session.Group)
            .OrderByDescending(o => o.Id == session.Group).ToArray();
        // A passing lesson requires the actual two speakers and their handout.
        // Ordinary Saturday training is never a substitute for that commitment.
        bool lesson = OralLeaf.Thursday(session.Activity,session.Day);
        int last = Math.Min(DateOnly.MaxValue.DayNumber,_world.CurrentDate.DayNumber+13);
        for (int n=session.Day.DayNumber; n<=last; ++n)
        {
            var day = DateOnly.FromDayNumber(n);
            if (lesson != OralLeaf.Thursday(session.Activity,day)) continue;
            bool regular = lesson || CityVisit.Scheduled(session.Activity,day);
            var options = new List<CitySession>();
            foreach (var host in hosts)
            {
                if (lesson && host.Id != session.Group || day == session.Day && host.Id == session.Group) continue;
                if (!regular && CityVisit.MovedFor(_world,host.Id,session.Activity,day)==null) continue;
                var candidate = PreviewCitySession(host.Id,session.Activity,day);
                if (candidate.Block != null || candidate.City != session.City || candidate.Host == null) continue;
                if (session.Activity == CityActivity.Exhibition && candidate.Venue != session.Venue) continue;
                if (day == session.Day && (candidate.Place == session.Place ||
                    session.Venue != null && candidate.Venue == session.Venue)) continue;
                options.Add(candidate);
            }
            if (options.Count != 0) return options;
        }
        return [];
    }

    private CitySession LocalSession(OrganizationId group,CityActivity activity,DateOnly day,CityVisit? inside,CharacterId? preferred = null)
    {
        var career = ActiveCareer();
        var visitor = GetCharacter(career.CharacterId);
        var owner = GetOrganization(group);
        var club = _world.Clubs[owner.ClubId];
        if (!Enum.IsDefined(activity) || day < _world.CurrentDate || day.DayNumber - _world.CurrentDate.DayNumber > 13)
            throw new ArgumentOutOfRangeException(nameof(day));
        var site = CivicPlace.At(_world,activity,day);
        var indoors = activity != CityActivity.Training && site == null;
        var location = indoors ? LocalityOf(owner) : club.City;
        var room = IndoorEventCapacity(group,day);
        var tenancy = indoors ? room.TenancyId : null;
        var capacity = indoors ? room.Capacity : site?.Seats ?? CityVisit.CourtPlaces;
        var place = indoors ? room.Place : site?.Name ?? club.Ground ?? club.Name;
        Guid? source = indoors ? null : site?.Id ?? club.HomeVenueId?.Value;
        var rate = _world.EconomyAt(owner.ClubId,day).Materials;
        var saturday = CityVisit.MovedFor(_world, group, activity, day);
        var crew = new List<CharacterId>();
        CitySession Return(CityBlock? blocked) =>
            new(day,activity,group,location,place,capacity,tenancy,source,rate,crew,blocked) { PreferredHost = preferred, SaturdayFixture = saturday };
        if ((!SameCareerClub(career,owner) && !HouseholdMove.PrintGuest(career,group,activity,day)) || LocalityOf(visitor) != location ||
            site != null && (!CivicPlace.Covers(_world,group,location) || LocalityOf(owner) != location))
        {
            place = "";
            source = null;
            return Return(CityBlock.WrongCity);
        }
        if (_world.IsDissolved(group)) return Return(CityBlock.Dissolved);
        if (activity == CityActivity.Exhibition)
        {
            if (!owner.Members.TryGetValue(visitor.Id,out var role) || !WorldState.IsCurrentMember(role))
                return Return(CityBlock.MembersOnly);
            source = MuseumExhibitionsOf(group).LastOrDefault(e => e.ClosedOn == null)?.Id.Value;
            if (source == null) return Return(CityBlock.NoExhibition);
        }
        var card=OralLeaf.PassingOffer(_world,group,activity,day);
        if ((!CityVisit.Scheduled(activity,day) && card==null && saturday==null) || !indoors && source == null) return Return(CityBlock.Closed);
        if (activity == CityActivity.Training && career.SportsReturn(day) != null) return Return(CityBlock.Recovery);
        if (inside == null && career.CityVisits?.Any(v => v.On == day) == true) return Return(CityBlock.AlreadyVisited);
        if (_world.Fixtures.Any(f => f.Date == day && _world.SupporterVenueOf(owner.ClubId,f) != null))
            return Return(CityBlock.Fixture);
        if (inside == null && InTransit(career,day)) return Return(CityBlock.Travelling);
        if (inside == null && activity == CityActivity.Training && SportingCommitment(career,day))
            return Return(CityBlock.SportsBooking);
        if (CivicPlace.Inventory(_world,activity,day)) return Return(CityBlock.Stocktake);
        if (tenancy is { } rent && _world.HeadquartersImprovementOf(rent) is { } work &&
            work.StartedOn <= day && day < work.ReadyOn) return Return(CityBlock.Renovation);
        if (_world.CommunityEvents.Any(e => e.OrganizationId == group && e.EventDate == day))
            return Return(CityBlock.Reserved);

        bool Interested(Character member) => activity switch
        {
            CityActivity.SupportersPub => member.Skills.Overlaps([CharacterSkill.Strategy,CharacterSkill.CommunityWork]),
            CityActivity.ClubShop => member.Skills.Overlaps([CharacterSkill.CulturalWork,CharacterSkill.Mentorship]),
            CityActivity.Square => member.Skills.Overlaps([CharacterSkill.CommunityWork,CharacterSkill.Mentorship]),
            CityActivity.Training when card!=null => member.Id==card.Host || member.Id==card.Partner,
            CityActivity.Training => member.Skills.Overlaps([CharacterSkill.Strategy,CharacterSkill.Logistics]),
            CityActivity.PrintTable => member.Skills.Overlaps([CharacterSkill.CulturalWork,CharacterSkill.Mentorship]) ||
                NeighbourhoodVoices.VolunteeredAt(_world,group,member.Id),
            _ => member.Skills.Overlaps([CharacterSkill.CommunityWork,CharacterSkill.CulturalWork,CharacterSkill.Mentorship])
        };
        bool Busy(CharacterId member) => ResidentBusy(member,day) || _world.CommunityEvents.Any(e => e.EventDate == day &&
            _world.Organizations[e.OrganizationId].Members.TryGetValue(member,out var status) && WorldState.IsCurrentMember(status));
        if (Busy(visitor.Id)) return Return(CityBlock.Reserved);
        // Keep only actual interested residents. Someone who already met the player
        // today cannot be selected as host for a second improvement to that tie.
        var meetings = career.Commitments.Where(c => c.Kind == CareerCommitmentKind.MeetSupporter && c.Counterpart != null)
            .GroupBy(c => c.Counterpart!.Value).ToDictionary(g => g.Key,g => g.Max(c => c.On));
        var residents = VotingMembers(owner).Where(id => id != visitor.Id).Select(GetCharacter)
            .Where(m => !(m.SteppedBackOn <= day) && LocalityOf(m) == location && Interested(m) && !Busy(m.Id))
            .OrderBy(m => meetings.GetValueOrDefault(m.Id)).ThenBy(m => m.Id.Value).Take(capacity).ToArray();
        crew.AddRange(residents.Select(c => c.Id));
        if (crew.Count == 0 || card!=null && crew.Count!=2) return Return(CityBlock.NoHost);
        if (crew.Count == capacity) return Return(CityBlock.Full);
        // The person who actually hosted the visit has to be present for a follow-up.
        // A more recently selected organizer cannot answer on their behalf.
        if (inside != null) return Return(crew.Contains(inside.Host) ? null : CityBlock.NoHost);
        if (preferred is { } known)
        {
            var here=Return(null);
            if (!RegularsAt(career,here).Any(r => r.Person == known) && WorkmateInCrew(here)?.Visit.Host!=known &&
                LessonOnRota(career,here,known)==null)
                return Return(CityBlock.NoHost);
            crew.Remove(known);
            crew.Insert(0,known);
        }
        if (meetings.TryGetValue(crew[0],out var lastMeeting) && lastMeeting == day) return Return(CityBlock.AlreadyMet);
        if (PersonalFreeHours(day) < CityVisit.Hours) return Return(CityBlock.Hours);
        if (_world.PersonalBalance(career.CharacterId) < CityVisit.Quote(activity,rate)) return Return(CityBlock.Funds);
        // A public roster is not consent to an introduction. A named request
        // must never silently switch people, even when a colleague can help.
        if (!CanIntroduce(career, owner, activity, day, crew[0]))
        {
            if (preferred != null) return Return(CityBlock.Contact);
            int next = crew.FindIndex(1, id => meetings.GetValueOrDefault(id) != day &&
                CanIntroduce(career, owner, activity, day, id));
            if (next < 0) return Return(CityBlock.Contact);
            var willing = crew[next];
            crew.RemoveAt(next);
            crew.Insert(0, willing);
        }
        return Return(null);
    }

    private bool CanIntroduce(PersonalCareer career, Organization owner, CityActivity activity,
        DateOnly day, CharacterId host)
    {
        if (day == _world.CurrentDate)
            return CareerChoiceBlockedReason(career, CareerCommitmentKind.MeetSupporter,
                owner, host, null, cityVisit: activity) == null;
        // A future session is conditional. Never assume a repair has happened.
        return !career.IsPersonalMode || ContactAfterBreach(host) is not { Stance: not ContactStance.Reconnected };
    }

    public CityVisit AttendCitySession(CitySession offer)
    {
        ArgumentNullException.ThrowIfNull(offer);
        var career = ActiveCareer();
        var today = _world.CurrentDate;
        if (offer.Day != today || offer.Block != null) throw new InvalidOperationException("The city activity is unavailable.");
        var session = PreviewCitySession(offer.Group,offer.Activity,today,offer.PreferredHost);
        if (session.Block != null || session.Host is not { } host ||
            offer with { Crew = session.Crew } != session || !offer.Crew.SequenceEqual(session.Crew))
            throw new InvalidOperationException("Recheck the host, time, fee and venue.");
        // The established two-hour commitment supplies relationship changes, scheduling,
        // personal receipts and shift consequences. Do not book a second two-hour action.
        // This is the host of a published activity, even if both parties recently travelled.
        // Never reinterpret a city fee as a private introduction or album conversation.
        const CareerCommitmentKind kind = CareerCommitmentKind.MeetSupporter;
        if (CareerChoiceBlockedReason(career,kind,GetOrganization(session.Group),host,null,cityVisit:session.Activity) is { } problem)
            throw new InvalidOperationException(problem);
        RecordCareerCommitment(career,kind,MeetCareerSupporter(career.CharacterId,host),session.Group,host);
        var meeting = career.Commitments[^1].RecordId;
        var payment = PersonalPayment(career.CharacterId,-session.Cost,CityVisit.Fee);
        var receipt = AddPersonalHistory(CityVisit.HistoryType,
            CityVisit.Summary(session.Activity,session.City,session.Place,session.Capacity,session.Rate),
            CityVisit.Links(career.CharacterId,session.Group,host,meeting,payment,session.Tenancy,session.Venue,session.Crew,session.SaturdayFixture));
        var visit = new CityVisit(today,session.Activity,session.Group,host,session.City,session.Place,
            session.Capacity,session.Crew.ToArray(),session.Tenancy,session.Venue,session.Rate,meeting,payment,receipt.Id)
            { SaturdayFixture = session.SaturdayFixture };
        var card=OralLeaf.PassingOffer(_world,session.Group,session.Activity,today);
        (career.CityVisits ??= []).Add(visit);
        if(card!=null) _world.History.Add(card.UseReceipts(_world).Single());
        return visit;
    }
}
