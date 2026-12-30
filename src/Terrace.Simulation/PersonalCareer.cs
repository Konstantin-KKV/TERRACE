using Terrace.Core;

namespace Terrace.Simulation;

public sealed record PersonalTripOffer(FixtureId FixtureId, PersonalTravel Travel, string Label, decimal Cost, int Hours, string? UnavailableReason)
{
    public int? Kilometres { get; init; }
    public decimal LocalFare { get; init; }
    public CoastTicket? Passage { get; init; }
    public AwayShift? Shift { get; init; }
}
/// <summary>Personal hours, not a fictional 24-hour timetable. A positive shift transfer
/// adds time. A negative commute or posting cost returns time to the player.</summary>
public readonly record struct PersonalDayBudget(int Allowance, int WorkCost, int WeekendDuties,
    int PostingCost, int ShiftTransfer, int HomeOrCollege, int CommuteCost,
    int Activities = 0, int FamilyVisit = 0, int Travel = 0, int Match = 0)
{
    public int AfterSchedule => Allowance - WorkCost - WeekendDuties - PostingCost + ShiftTransfer - HomeOrCollege - CommuteCost;
    public int Committed => Activities + FamilyVisit + Travel + Match;
    public int Balance => AfterSchedule - Committed;
    public int Free => Math.Max(0, Balance);
    public int Shortfall => Math.Max(0, -Balance);
}

public sealed record WorkScheduleOffer(PersonalPayWeek NextPay, int WeekdayHours, DateOnly? ConflictDay, int Shortfall);
public sealed record HouseholdForecast(DateOnly Due, decimal Cost, decimal Remaining, decimal Shortfall,
    decimal LastShortfall, bool HouseworkDone)
{
    public decimal PantryEstimate { get; init; }
    public decimal PantryLastWeek { get; init; }

    // Bill reduction only. Cash available can still depend on aid, dues and shifts.
    public decimal CookingSaving(PersonalCareer career) =>
        HouseworkDone ? 0m : Cost - PersonalCareer.HouseholdBill(true) - career.RentDelta(Due);
}

public sealed record PersonalPractice(int CompletedAwayTrips, int WorkshopWeeks)
{
    public const int AwayTripTarget = 2;
    public const int WorkshopWeekTarget = 3;

    public bool KnowsAwayRoutine => CompletedAwayTrips >= AwayTripTarget;
    public bool HasWorkshopRoutine => WorkshopWeeks >= WorkshopWeekTarget;
}

public sealed partial class CampaignSimulator
{
    private bool CanStartCareer(Character person) =>
        _world.Clubs.ContainsKey(person.ClubAffinity) && person.Age(_world.CurrentDate) >= 16;

    public IReadOnlyList<Character> CareerChoices() => _world.Characters.Values
        .Where(CanStartCareer)
        .OrderBy(character => character.Name, StringComparer.Ordinal).ToList();

    public void BeginPersonalCareer(CharacterId id, CareerOpening opening = CareerOpening.Regular)
    {
        if (_world.Career is not null || CareerChoices().All(character => character.Id != id))
            throw new InvalidOperationException("Choose an eligible supporter to begin.");
        var character = GetCharacter(id);
        var date = _world.CurrentDate;
        var balance = PersonalCareer.SavingsFor(opening);
        var history = AddPersonalHistory("PersonalCareerStarted", $"{character.Name} began a personal career with savings of {balance:0.00} units.", id.Value);
        _world.StartPersonalCareer(OpeningPlan(id, date, history.Id, opening));
        PersonalPayment(id, balance, "Starting savings");
    }

    public void SetSupporterIdentity(SupporterIdentity? identity)
    {
        var career = ActiveCareer();
        if (identity is not null && !identity.IsValid())
            throw new InvalidOperationException("The personal profile contains empty, repeated or overlong entries.");
        if (career.LastParticulars is {Closed:false} prior && !prior.Matches(identity))
            RecordParticulars(career,PrivateParticulars.Capture(identity));
        career.Sharing=career.Sharing?.Retain(identity,career.CurrentDescription);
        career.Identity = identity is null ? null : new SupporterIdentity(identity.Citizenships.ToArray(),
            identity.Ancestries.ToArray(), identity.Languages.ToArray(), identity.Appearance);
    }

    public void KeepPrivateParticulars(bool enabled)
    {
        var career=ActiveCareer();
        if (enabled==(career.LastParticulars is {Closed:false}))
            throw new InvalidOperationException("The private journal setting has not changed.");
        RecordParticulars(career,enabled ? PrivateParticulars.Capture(career.Identity) : new([],[],true));
    }

    private void RecordParticulars(PersonalCareer career,PrivateParticulars next)
    {
        if (!next.Follows(career.LastParticulars))
            throw new InvalidOperationException("First enter citizenship or ancestry in the personal profile.");
        RecordDescription(career,new(career.Descriptions?.Count??0,_world.CurrentDate,null,null){Particulars=next});
    }

    public void FilePassportKeepsake(FixtureId fixture, PassportKeepsakeKind kind, string caption,
        MatchMemorySource? source = null)
    {
        var career = ActiveCareer();
        var stamp = _world.PassportStamps.SingleOrDefault(item => item.CharacterId == career.CharacterId && item.FixtureId == fixture);
        var clean = caption.Trim();
        if (stamp is null || !Enum.IsDefined(kind) || clean.Length is 0 or > PassportKeepsake.MaximumCaptionLength || clean.Any(char.IsControl))
            throw new InvalidOperationException("Choose an attended match and enter a short caption.");
        if (career.Keepsakes?.Any(item => item.FixtureId == fixture && item.Kind == kind) == true)
            throw new InvalidOperationException("This passport already holds that type of entry for the fixture.");
        if (PersonalFreeHours(_world.CurrentDate) < 1)
            throw new InvalidOperationException("Filing a passport entry takes one free hour.");
        if (source != null && (kind != PassportKeepsakeKind.MatchMemory || source.Fixture != fixture ||
            !MatchMemorySource.Available(_world,career.CharacterId,fixture).Contains(source)))
            throw new InvalidOperationException("The selected match moment is not in this passport.");
        var history = AddPersonalHistory("PassportKeepsakeFiled", $"{Name(career.CharacterId)} filed a passport entry for {stamp.Ground}.",
            career.CharacterId.Value, fixture.Value, stamp.HistoryId.Value);
        var page = new PassportKeepsake(fixture,kind,clean,_world.CurrentDate,history.Id) { Source=source };
        (career.Keepsakes ??= []).Add(page);
        if (source != null) _world.History.Add(source.Filing(career.CharacterId,page));
    }

    public void SetPersonalMode(bool active)
    {
        if (_world.Career is not { } career) throw new InvalidOperationException("A personal career has not begun.");
        career.IsPersonalMode = active;
    }

    public IReadOnlyList<HistoricalEvent> PersonalHistory(CharacterId reader)
    {
        if (_world.Career is not { } career || career.CharacterId != reader) return [];
        var ids = PersonalRecordIds(career).ToHashSet();
        var projects = _world.History.Where(h => LifeChapter.IsRecord(h.Type) && h.RestrictedTo is { Count:0 } &&
            h.RelatedEntityIds.FirstOrDefault() == reader.Value).Select(h => h.Id).ToArray();
        ids.UnionWith(projects);
        ids.UnionWith(_world.StandBreaks.Where(b=>b.Cover?.Helper==reader).Select(b=>b.Cover!.Proof));
        ids.UnionWith(_world.Banners.Where(item => item.CreatorId == reader).Select(item => item.CreationHistoryId));
        ids.UnionWith(_world.FanzineIssues.Where(item => item.EditorId == reader).Select(item => item.HistoryId));
        var publicAppearances = _world.CommunityEvents.Where(item => item.Outcome?.Participants.Contains(reader) == true)
            .Select(item => item.Outcome!.HistoryId).ToHashSet();
        var history = _world.History.Where(record => ((ids.Contains(record.Id) || record.Type == PersonalCareer.CoverStarted) && CanReadPersonalRecord(record, reader))
                || (record.RestrictedTo is null && publicAppearances.Contains(record.Id)));
        // A pause and a return can share their date. Keep the actual order of
        // decisions, including correspondence written after a missed deadline, newest first.
        return projects.Length == 0 && !_world.SeasonNotes.Any(n=>n.Personal) && career.LettersHome==null && !career.Trips.Exists(t=>t.Welcome!=null || t.Interval!=null || t.Scarf!=null || t.Voice!=null)
            ? history.OrderByDescending(record => record.Date).ThenByDescending(record => record.Id.Value).ToList()
            : history.Reverse().OrderByDescending(record => record.Date).ToList();
    }

    public string? PersonalCommitmentText(EventId id, CharacterId reader)
    {
        if (_world.Career is not { } career || career.CharacterId != reader
            || !career.Commitments.Any(commitment => commitment.RecordId == id))
            return null;
        return _world.History.FirstOrDefault(record => record.Id == id && CanReadPersonalRecord(record, reader))?.Description;
    }

    private bool CanReadPersonalRecord(HistoricalEvent record, CharacterId reader) =>
        record.RelatedEntityIds.Contains(reader.Value)
        && (record.RestrictedTo is not { Count: > 0 } audience || audience.Any(id =>
            _world.Organizations.TryGetValue(id, out var group)
            && WorldState.IsCurrentMember(group.Members.GetValueOrDefault(reader, MembershipStatus.FormerMember))));

    private IEnumerable<EventId> PersonalRecordIds(PersonalCareer career)
    {
        yield return career.StartedId;
        foreach (var reply in career.StandBallots ?? []) yield return reply.Evidence().Id;
        foreach(var note in _world.SeasonNotes.Where(n=>n.Personal && n.Owner==career.CharacterId.Value))
            yield return note.Paper().Id;
        foreach (var run in _world.GoodsRuns)
            if (run.Reservation is { } held && held.Buyer==career.CharacterId)
            {
                yield return held.Record;
                if (held.Refund is { } reversed) yield return reversed.Record;
            }
        foreach (var portrait in career.Portraits??[]) yield return portrait.Entry(career).Id;
        if (career.GuestCard is {} card) yield return card.Record;
        foreach(var guest in career.GuestTickets??[])
        {
            yield return guest.Record;
            if(guest.Result is {} outcome) yield return outcome.Record;
        }
        if (career.National!=null) yield return career.National.Note;
        if (career.Origin != null) yield return career.Origin.Record;
        if (career.Continuity is { } position) yield return position.Record;
        if (career.Port is { } loyalty)
        {
            yield return loyalty.Memory;
            if (loyalty.Change is { } transfer) yield return transfer.Record;
        }
        foreach (var move in career.Moves ?? []) yield return move.Record;
        foreach (var item in career.Conversations ?? []) yield return item.Record;
        foreach (var item in career.OtherClubs ?? []) yield return item.Record;
        foreach (var post in career.ClubLetters ?? [])
        {
            yield return post.Record;
            if (post.Cutting is {} cutting) yield return cutting.Record;
        }
        if (_world.ClubTrust is { Subscription: { } subscription } t && subscription.Donor == career.CharacterId)
        {
            yield return subscription.Receipt;
            if (t.Ruling?.PrivateReturn is { } credit) yield return credit;
        }
        foreach (var move in career.Programmes ?? []) yield return move.Record;
        foreach (var sale in career.ShirtTransfers ?? []) yield return sale.Receipt;
        foreach (var slip in career.ShirtSlips ?? []) yield return slip.Record;
        foreach (var reply in career.KitReports ?? []) yield return reply.Record;
        foreach (var gift in career.TicketGifts ?? []) yield return gift.Receipt;
        foreach (var id in career.Charity?.Records() ?? []) yield return id;
        foreach (var sport in career.Sport ?? [])
        {
            yield return sport.Reservation;
            if (sport.Record is { } result) yield return result;
        }
        foreach (var answer in career.OfficeChoices ?? []) yield return answer.Entry(career).Id;
        if(career.WitnessPages is {Count:>0} pages)
        {
            var captions=career.Keepsakes!.ToDictionary(k=>k.HistoryId,k=>k.Caption);
            foreach(var page in pages) yield return page.Entry(career,captions[page.Page]).Id;
        }
        foreach(var parting in career.Farewells ?? []) yield return parting.Entry(career).Id;
        foreach(var talk in career.ContactRepairs ?? []) yield return talk.Entry(career).Id;
        foreach(var letter in career.LettersHome ?? [])
            foreach(var note in letter.Entries(career)) yield return note.Id;
        if(career.ParcelLoss is { } loss) yield return loss.Entry(career).Id;
        foreach (var post in career.Postings ?? []) yield return post.Entry(career).Id;
        foreach (var lease in career.Leases ?? []) yield return lease.Record;
        foreach (var aim in career.Aims ?? []) yield return aim.Record;
        foreach (var name in career.Names ?? []) yield return name.Entry(career).Id;
        foreach (var entry in career.Descriptions ?? []) yield return entry.Entry(career).Id;
        foreach (var choice in career.SymbolChoices ?? []) yield return choice.Entry(career).Id;
        foreach (var memory in career.SportingMemories ?? []) yield return memory.Entry(career).Id;
        foreach (var day in career.AwayDays ?? [])
        {
            yield return day.Decision;
            if (day.Outcome is { } result) yield return result;
        }
        foreach (var shift in career.WorkChanges ?? []) yield return shift.RecordId;
        foreach (var duty in career.Duties ?? []) yield return duty.Record;
        foreach (var exchange in career.SectionFriends ?? []) yield return exchange.Receipt;
        foreach (var meeting in career.CityExchanges ?? []) yield return meeting.Receipt;
        foreach (var pass in career.SectionPasses ?? [])
        {
            yield return pass.Receipt;
            if (pass.Result is { } report) yield return report.Record;
        }
        foreach (var response in career.Responses ?? []) yield return response.Record;
        foreach (var entry in career.Press?.Publication ?? []) yield return entry.Id;
        foreach (var report in career.Press?.Reports ?? [])
            foreach (var id in report.RecordIds()) yield return id;
        foreach (var job in career.DesignCommissions ?? [])
        {
            yield return job.Brief;
            foreach (var study in job.Studies) yield return study.Review;
            if (job.Closure != null) yield return job.Closure.Receipt;
        }
        foreach (var keepsake in career.Keepsakes ?? []) yield return keepsake.HistoryId;
        foreach (var activity in career.Activities) yield return activity.RecordId;
        foreach (var commitment in career.Commitments) yield return commitment.RecordId;
        foreach (var trip in career.Trips)
        {
            yield return trip.BookedId;
            if(trip.Morning is {} move) yield return move.Entry;
            if (trip.OutcomeId is { } outcome) yield return outcome;
            if (trip.Scarf is { } cloth)
            {
                yield return cloth.Evidence(career.CharacterId,trip,false).Id;
                if (cloth.End != null) yield return cloth.Evidence(career.CharacterId,trip,true).Id;
                if (cloth.Repair != null) yield return cloth.RepairEvidence(career.CharacterId,trip).Id;
            }
            if (trip.Interval is { } meeting)
            {
                yield return meeting.Evidence(career.CharacterId,trip,false).Id;
                if (meeting.End != null) yield return meeting.Evidence(career.CharacterId,trip,true).Id;
            }
            if (trip.Voice is {} voice)
            {
                yield return voice.Paper(career.CharacterId,trip,false).Id;
                if(voice.Rejoined!=null) yield return voice.Paper(career.CharacterId,trip,true).Id;
            }
            if (trip.Welcome is { } shift)
            {
                yield return shift.Evidence(career.CharacterId, trip, false).Id;
                if (shift.End != null) yield return shift.Evidence(career.CharacterId, trip, true).Id;
            }
        }
    }

    public PersonalPractice CareerPractice()
    {
        var career = ActiveCareer();
        var awayTrips = career.Trips.Count(trip => trip.Venue == MatchdayVenue.Away
            && trip.Result is PersonalTripResult.Attended or PersonalTripResult.AttendedWithGroup);
        awayTrips += career.AwayDays?.Count(day => day.Result == AwayDayResult.Travelled) ?? 0;
        return new PersonalPractice(awayTrips, PracticeWeeks(career).Distinct().Count());
    }

    private static IEnumerable<int> PracticeWeeks(PersonalCareer career) =>
        career.Activities.Where(item => item.Kind == PersonalActionKind.Volunteer).Select(item => item.On)
        .Concat(career.Commitments.Where(item => item.Kind == CareerCommitmentKind.HelpGroup).Select(item => item.On))
        .Concat((career.DesignCommissions ?? []).Where(c => c.Closure?.Result == ArtResult.Accepted).Select(c => c.Closure!.On))
        .Concat((career.CityVisits ?? []).Where(v => v.Activity == CityActivity.PrintTable).Select(v => v.On))
        .Select(day => day.DayNumber / 7);

    // A ballot does not occupy the entire week. A volunteer can learn the
    // print trade without a public intervention or a change to the quorum.
    public (int Weeks,bool ThisWeek,bool Trained,int Hours,int Health) PrintPractice()
    {
        var career=ActiveCareer();
        var current=_world.CurrentDate.DayNumber/7;
        var dates=PracticeWeeks(career).ToHashSet();
        return (dates.Count,dates.Contains(current),
            dates.Count>=PersonalPractice.WorkshopWeekTarget ||
                GetCharacter(career.CharacterId).Skills.Contains(CharacterSkill.CulturalWork),
            ActivityTerms(PersonalActionKind.Volunteer).Hours,Math.Min(WorkshopShiftHealth(),career.Health));
    }

    private PersonalCareer ActiveCareer() => _world.Career is { IsPersonalMode: true } career
        ? career : throw new InvalidOperationException("Enter Personal career to do this.");

    public string? PersonalEmploymentUnavailableReason(PersonalEmployment employment)
    {
        var career = ActiveCareer();
        if (!Enum.IsDefined(employment)) throw new ArgumentOutOfRangeException(nameof(employment));
        if (career.Employment == employment) return "That work schedule is already in effect.";
        if (career.AwayShifts().Any(s => s.WorkOn <= _world.CurrentDate &&
            s.Match >= _world.CurrentDate && career.ShiftCurrent(s))) return AwayShift.Locked;
        if (career.Postings?.LastOrDefault()?.Signed==_world.CurrentDate ||
            career.WorkChanges?.LastOrDefault()?.Day == _world.CurrentDate ||
            (career.WorkChanges is null && _world.History.Any(item => item.Type == "PersonalEmploymentChanged"
                && item.Date == _world.CurrentDate && item.RelatedEntityIds.Contains(career.CharacterId.Value))))
            return "You can change your work schedule once a day.";
        var today = _world.CurrentDate;
        if (career.PendingRest() is { } rest && ProposedHours(career,rest.On,employment)<0)
            return PlannedRest.JobConflict;
        foreach (var t in career.Trips)
            if (t.Stay is { } stay && stay.ReturnOn() >= today && !PersonalRefund.Closed(t))
                foreach (var (date,_) in stay.Schedule.Stages(stay.Match))
                    if (date >= today && ProposedHours(career,date,employment) < 0)
                        return AwayStay.ShiftConflict;
        return ProposedHours(career,today,employment) < 0
            ? "Today's commitments leave too little time for this shift." : null;
    }

    private int ProposedHours(PersonalCareer career, DateOnly day, PersonalEmployment employment) =>
        PersonalHoursBalance(day) + PersonalDayHours(career, day, employment) - PersonalDayHours(career, day);

    private IEnumerable<DateOnly> PendingTravelDates(PersonalCareer career)
    {
        var today = _world.CurrentDate;
        var booked = career.Trips.Where(trip => trip.Result is null).Select(trip => GetFixture(trip.FixtureId).Date);
        var other = (career.AwayDays ?? []).Where(d => d.Result == null
                || d.Result == AwayDayResult.Travelled && d.Journey != null && d.Day.DayNumber + 1 >= today.DayNumber)
            .SelectMany(d => d.ScheduleDates()).Where(date => date >= today);
        var shifts = career.AwayShifts().Where(s => s.WorkOn >= today && career.ShiftCurrent(s)).Select(s => s.WorkOn);
        var guests=(career.GuestTickets??[]).Where(g=>g.Result==null).Select(g=>GuestMatch.Find(g.Number)!.Day);
        var nights = career.Trips.Where(t => t.Stay != null && !PersonalRefund.Closed(t))
            .SelectMany(t => new[] { t.Stay!.Departure(),t.Stay.ReturnOn() }).Where(d => d>=today);
        var dates=booked.Concat(other).Concat(shifts).Concat(guests).Concat(nights);
        return (career.PendingRest() is { } rest ? dates.Append(rest.On) : dates).Distinct().Order();
    }

    public WorkScheduleOffer PreviewPersonalEmployment(PersonalEmployment employment)
    {
        var career = ActiveCareer();
        if (!Enum.IsDefined(employment)) throw new ArgumentOutOfRangeException(nameof(employment));
        var today = _world.CurrentDate;
        var monday = PersonalCareer.NextPayDay(today);
        var rate = _world.EconomyAt(GetCharacter(career.CharacterId).ClubAffinity, monday).HouseholdIncome;
        var pay = career.PayWeek(monday, rate, (today, employment));
        var age = GetCharacter(career.CharacterId).Age(monday);
        pay = pay with { HealthChange = career.WorkHealth(pay, age, (today, employment)) };
        var hours = PersonalDayHours(career, monday, employment) - career.MovedHours(monday,employment);
        foreach (var day in PendingTravelDates(career))
        {
            var balance = ProposedHours(career,day,employment);
            if (balance < 0) return new(pay, hours, day, -balance);
        }
        return new(pay, hours, null, 0);
    }

    public void ChangePersonalEmployment(PersonalEmployment employment)
    {
        var career = ActiveCareer();
        if (PersonalEmploymentUnavailableReason(employment) is { } reason) throw new InvalidOperationException(reason);
        var history = AddPersonalHistory("PersonalShiftChanged",
            $"{Name(career.CharacterId)} changed employment to {EmploymentLabel(employment)}.", career.CharacterId.Value);
        (career.WorkChanges ??= []).Add(new(_world.CurrentDate, career.Employment, employment, history.Id));
        career.Employment = employment;
    }

    public static string EmploymentLabel(PersonalEmployment employment) => employment switch
    {
        PersonalEmployment.FullTime => "Full-time shifts",
        PersonalEmployment.PartTime => "Part-time shifts",
        _ => "Between jobs"
    };

    private static PersonalDayBudget DaySchedule(PersonalCareer career, DateOnly day, PersonalEmployment? proposed)
    {
        var sunday = day.DayOfWeek == DayOfWeek.Sunday;
        var allowance = sunday ? 8 : 10;
        var work = sunday || day.DayOfWeek == DayOfWeek.Saturday ? 0
            : (proposed ?? career.EmploymentOn(day)) switch
            {
                PersonalEmployment.FullTime => allowance - AwayShift.FullTimeFree,
                PersonalEmployment.PartTime => allowance - 7,
                _ => 0
            };
        return new PersonalDayBudget(allowance, work, !sunday ? 0 : career.FamilySupport >= 50 ? 2 : 4,
            proposed is null or PersonalEmployment.PartTime ? career.CivilHours(day) : 0,
            career.MovedHours(day, proposed), career.ReservedAtHomeOrCollege(day), career.CommuteHours(day, proposed));
    }

    private static int PersonalDayHours(PersonalCareer career, DateOnly day, PersonalEmployment? proposed = null) =>
        DaySchedule(career, day, proposed).AfterSchedule;

    public int PersonalFreeHours(DateOnly day) => PreviewPersonalDayBudget(day).Free;

    /// <summary>Time left under the current work schedule, including any shortfall from existing commitments.</summary>
    public int PersonalHoursBalance(DateOnly day) => PreviewPersonalDayBudget(day).Balance;

    public PersonalDayBudget PreviewPersonalDayBudget(DateOnly day)
    {
        if (_world.Career is not { } career) return default;
        return DaySchedule(career, day, null) with
        {
            Activities = PersonalNonTripHours(career, day),
            // Today and earlier visits already appear as completed activities.
            FamilyVisit = day > _world.CurrentDate && career.SundayBooking(day) != null ? PersonalCareer.VisitHours : 0,
            Travel = JourneyHomeHours(day) + career.Trips.Sum(t => t.Welcome?.HoursOn(day) ?? 0) + StopoverHours(day),
            Match = career.Trips.Where(item => item.Pledge?.Alone != false &&
                (item.Result is null or PersonalTripResult.Attended or PersonalTripResult.AttendedWithGroup)
                && GetFixture(item.FixtureId).Date == day).Sum(item => item.Hours)
        };
    }

    private int PersonalNonTripHours(PersonalCareer career, DateOnly day) =>
        (career.PendingRest()?.On==day ? PlannedRest.Hours : 0)
        + career.GuestHours(day) + career.CourtHours(day) + (career.Port?.Hours(day) ?? 0)
        + career.Trips.Where(t => t.BookedOn == day).Sum(t => t.Passage?.BookingHours ?? 0)
        + (career.SocietyDay(day) is { Result: null or { Entry:SectionEntry.Present } } pass ? pass.Hours : 0)
        + (_world.ClubTrust?.Subscription?.PaidOn == day ? 1 : 0)
        + (career.National?.Day==day ? NationalFollowing.Hours : 0)
        + (career.ClubLetters?.Count(p=>p.Sent==day) ?? 0)*ClubLetter.Hours
        + (career.OralHistory?.Exists(p=>p.Day==day && p.Edition==OralEdition.Parallel)==true ? OralLeaf.CopyHours : 0)
        + (career.Origin?.On == day ? 1 : 0)
        + (career.Continuity is { Ticket:null } position && position.On==day ? ClubContinuity.ArchiveHours : 0)
        + (career.Moves?.Any(m=>m.On==day)==true ? HouseholdMove.Hours : 0)
        + (career.Conversations?.Where(c => c.Day == day).Sum(c => c.Hours()) ?? 0)
        + career.Trips.Count(t => t.Scarf?.Repair?.Day == day) * ScarfMend.Hours
        + (career.Programmes?.Count(m => m.On == day) ?? 0)
        + (career.ShirtTransfers?.Count(s => s.On == day) ?? 0)
        + (career.ShirtSlips?.Count(s => s.On == day) ?? 0)
        + (career.KitReports?.Count(s => s.On == day) ?? 0)
        + (career.TicketGifts?.Count(g => g.On == day) ?? 0)
        + (career.Charity?.Auctions.Exists(a => a.Listed == day) == true ? 1 : 0)
        + (career.AwayDays?.Sum(item => item.ReservedOn(day)) ?? 0)
        + (career.Duties?.Where(item => item.Day == day).Sum(item => item.Hours) ?? 0)
        + (career.Keepsakes?.Count(item => item.FiledOn == day) ?? 0)
        + (career.WitnessPages?.Any(w=>w.Day==day && w.Joint)==true?1:0)
        + (career.Farewells?.Sum(r=>r.Day==day?r.Hours:0)??0)
        + (career.ContactRepairs?.Any(c=>c.Day==day)==true?ContactRepair.Hours:0)
        + (career.LettersHome?.Sum(l=>l.HoursOn(day)) ?? 0)
        + career.StudioHours(day)
        + (career.Press?.Reports.Sum(r => r.Hours(day)) ?? 0)
        + (career.Press?.Film?.Count(p=>p.Developed==day) ?? 0)
        + (career.Responses?.Count(r=>r.Copy!=null && r.Day==day) ?? 0)
        + (career.Press?.Publication?.Where(r => r.Day == day).Sum(r => r.Hours) ?? 0)
        + career.Activities.Where(item => item.On == day).Sum(item => item.Hours)
        + career.Commitments.Where(item => item.On == day).Sum(item => item.Hours);

    private static bool RequiresLocalDay(PersonalActionKind kind) =>
        kind is PersonalActionKind.Family or PersonalActionKind.Volunteer or PersonalActionKind.Housework;

    public string? PersonalActivityUnavailableReason(PersonalActionKind kind)
    {
        var career = ActiveCareer();
        var (hours, cost) = ActivityTerms(kind);
        if (RequiresLocalDay(kind) && InTransit(career, _world.CurrentDate))
            return "In transit. This activity takes place back home.";
        var visits = PersonalCareer.FamilyVisits(kind);
        if (visits > 0)
        {
            if (career.FirstHouseholdBill is not { } first || first > _world.CurrentDate)
                return "The first household bill has not settled yet.";
            if (DateOnly.MaxValue.DayNumber - _world.CurrentDate.DayNumber < 7 * visits)
                return visits == 1 ? "There is less than a week left on the calendar." :
                    "There are fewer than four weeks left on the calendar.";
            var sunday = PersonalCareer.NextSunday(_world.CurrentDate);
            if (career.SundayBooking(sunday) != null) return "Family Sundays are already booked.";
            for (int i = 0; i < visits; i++)
            {
                var day = sunday.AddDays(7 * i);
                if (InTransit(career, day))
                    return FormattableString.Invariant($"A family visit would fall on a travel day: {day:yyyy-MM-dd}.");
                if (PersonalHoursBalance(day) < PersonalCareer.VisitHours)
                    return $"A family visit conflicts with your commitments on {day:yyyy-MM-dd}.";
            }
        }
        if (kind == PersonalActionKind.Housework)
        {
            var monday = PersonalCareer.NextPayDay(_world.CurrentDate);
            if (!HouseholdDue(career, monday)) return "No household bill this week.";
            if (career.HasHousework(monday)) return "This week's household costs are already reduced.";
        }
        if (career.Activities.Any(item => item.Kind == kind && item.On == _world.CurrentDate))
            return "You have already done this today.";
        if (PersonalFreeHours(_world.CurrentDate) < hours) return $"This takes {hours} free hours.";
        if (_world.PersonalBalance(career.CharacterId) < cost) return $"This costs {cost:0.00} units from your personal funds.";
        if (kind == PersonalActionKind.Study && career.EducationSessions >= PersonalCareer.EducationTarget)
            return "The logistics course is complete.";
        return null;
    }

    private int WorkshopShiftHealth() => CareerPractice().HasWorkshopRoutine ? 3 : 6;

    public void DoPersonalActivity(PersonalActionKind kind) => DoPersonalActivity(kind, null);

    public void StudyMatchReport(int number, CityId venue)
    {
        var career = ActiveCareer();
        var book = Matchbook.First;
        if (book.Sheet(number) is not { } sheet || _world.CurrentDate < book.Released ||
            venue != book.City(sheet.Venue).Id || career.Activities.Any(a => a.ReportNumber == number))
            throw new InvalidOperationException("Check the date, ground and previous logistics sessions.");
        DoPersonalActivity(PersonalActionKind.Study, sheet);
    }

    private void DoPersonalActivity(PersonalActionKind kind, BookMatch? sheet,EventId? press=null)
    {
        var career = ActiveCareer();
        if (PersonalActivityUnavailableReason(kind) is { } reason) throw new InvalidOperationException(reason);
        var (hours, cost) = ActivityTerms(kind);
        Guid? payment = cost == 0 ? null : PersonalPayment(career.CharacterId, -cost, ActivityLabel(kind));
        (career.Health,career.FamilySupport) = ActivityEffects(kind,career.Health,career.FamilySupport);
        if (kind == PersonalActionKind.Housework)
            career.FirstHouseholdBill ??= PersonalCareer.NextPayDay(_world.CurrentDate);
        if (kind == PersonalActionKind.Study)
        {
            career.EducationSessions++;
            if (career.EducationSessions == PersonalCareer.EducationTarget)
                GetCharacter(career.CharacterId).Skills.Add(CharacterSkill.Logistics);
        }
        var references = payment is { } id ? new[] { career.CharacterId.Value, id } : new[] { career.CharacterId.Value };
        if (press is { } source) references=[career.CharacterId.Value,source.Value];
        if (sheet != null) references = sheet.Links(career.CharacterId, payment!.Value, Matchbook.First).ToArray();
        var history = AddPersonalHistory("PersonalActivity", $"{Name(career.CharacterId)}: {ActivityLabel(kind)} ({hours} hours).", references);
        career.Activities.Add(new PersonalActivity(kind, _world.CurrentDate, hours, history.Id, payment) { ReportNumber = sheet?.Number });
        if (kind == PersonalActionKind.Volunteer) UpdateRecognition(career);
    }

    public static string ActivityLabel(PersonalActionKind kind) => kind switch
    {
        PersonalActionKind.Rest => "Rest",
        PersonalActionKind.Family => "Spend time with family",
        PersonalActionKind.FamilySundays => PersonalCareer.SundayPlan,
        PersonalActionKind.SingleSunday => PersonalCareer.SingleSundayPlan,
        PersonalActionKind.Housework => "Cook and help at home",
        PersonalActionKind.Study => "Study logistics",
        PersonalActionKind.Volunteer => "Volunteer at the terrace workshop",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    /// <summary>The time and personal funds checked and charged for one activity.</summary>
    public static (int Hours, decimal Cost) ActivityTerms(PersonalActionKind kind) => kind switch
    {
        PersonalActionKind.Rest => (PlannedRest.Hours, 0m),
        PersonalActionKind.Family => (PersonalCareer.VisitHours, PersonalCareer.VisitCost),
        PersonalActionKind.FamilySundays => (1, PersonalCareer.SundayCount * PersonalCareer.VisitCost),
        PersonalActionKind.SingleSunday => (1, PersonalCareer.VisitCost),
        PersonalActionKind.Housework => (PersonalCareer.HouseworkHours, 0m),
        PersonalActionKind.Study => (3, 12m),
        PersonalActionKind.Volunteer => (3, 0m),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    public IReadOnlyList<Fixture> UpcomingPersonalFixtures()
    {
        var career=ActiveCareer();
        var club = _world.PrimaryClub(career.CharacterId);
        return _world.Fixtures.Where(item => item.Result is null && item.Date > _world.CurrentDate
                && _world.PersonalTravelSide(career,item,club) is not null)
            .OrderBy(item => item.Date).ThenBy(item => item.Id.Value).ToList();
    }

    public IReadOnlyList<PersonalTripOffer> PersonalTripOffers(FixtureId id)
    {
        var career = ActiveCareer();
        var fixture = GetFixture(id);
        return _world.PersonalTravelSide(career,fixture,_world.PrimaryClub(career.CharacterId)) switch
        {
            MatchdayVenue.Home => new[] { QuotePersonalTrip(career, fixture, PersonalTravel.HomeTicket) },
            MatchdayVenue.Away => new[] { QuotePersonalTrip(career, fixture,
                    CityJourneyRegistry.RegularBus(_world,_world.PrimaryClub(career.CharacterId),fixture)
                        ? PersonalTravel.AwayBus : PersonalTravel.AwayRail),
                QuotePersonalTrip(career, fixture, PersonalTravel.AwayExpress) },
            _ => []
        };
    }

    public void BookPersonalTrip(FixtureId id, PersonalTravel travel) => BookPersonalTrip(id,travel,false);

    public PersonalTripOffer? WharfShuttle(FixtureId id)
    {
        var career=ActiveCareer();
        var game=GetFixture(id);
        if (!WharfCrossing.Applies(_world,game) || game.Result!=null || game.Date<=_world.CurrentDate ||
            career.Trips.Any(t=>t.FixtureId==id) || _world.PrimaryClub(career.CharacterId)!=game.HomeClubId) return null;
        return QuotePersonalTrip(career,game,PersonalTravel.HomeTicket,shuttle:true);
    }

    public void TakeWharfShuttle(PersonalTripOffer offer)
    {
        if (offer==null || WharfShuttle(offer.FixtureId)!=offer)
            throw new InvalidOperationException("Recheck the new ground and fare.");
        BookPersonalTrip(offer.FixtureId,PersonalTravel.HomeTicket,false,shuttle:true);
    }

    private void BookPersonalTrip(FixtureId id,PersonalTravel travel,bool moveShift,ClubFollowing? other=null,bool shuttle=false,AwayStay? stay=null)
    {
        var career = ActiveCareer();
        var fixture = GetFixture(id);
        var offer = QuotePersonalTrip(career, fixture, travel,other,shuttle,stay);
        if (moveShift && offer.Shift == null) throw new InvalidOperationException("The shift exchange is unavailable.");
        if (!moveShift && offer.UnavailableReason is { } reason) throw new InvalidOperationException(reason);
        var character = GetCharacter(career.CharacterId);
        var sector = travel == PersonalTravel.HomeTicket ? null : GuestWindow(fixture);
        var key = new PersonalTripId(_world.NextDeterministicGuid());
        var card=travel==PersonalTravel.HomeTicket ? career.CurrentCard(_world,fixture) : null;
        bool included=card?.Pass is { } purchase && HomeBook.Covers(purchase,_world,fixture);
        var payment = included ? card!.Pass!.Payment : PersonalPayment(character.Id, -offer.Cost, offer.Label);
        var refs = new List<Guid> { key.Value,character.Id.Value,fixture.Id.Value,payment };
        var text = $"{character.Name} booked {offer.Label} for {FixtureLabel(fixture)} ({offer.Cost:0.00} units).";
        if (offer.Shift is { } swap)
        {
            refs.Add(swap.Contract.Value);
            text += $" Moved {swap.Hours} h of work to {swap.WorkOn:yyyy-MM-dd} within the same pay week.";
        }
        if (stay != null) refs.Add(stay.Schedule.Destination.Value);
        if (other != null) refs.Add(other.Record.Value);
        EventId? issue=card?.Evidence(included).Id;
        if(issue is { } page) refs.Add(page.Value);
        var history = AddPersonalHistory("PersonalTripBooked",text,refs.ToArray());
        WharfCrossing? crossing=null;
        if(travel==PersonalTravel.HomeTicket && WharfCrossing.Applies(_world,fixture))
            crossing=new(_world.OldEnd!.Notice,shuttle ? PersonalPayment(character.Id,-WharfCrossing.Fare,WharfCrossing.Service) : null);
        career.Trips.Add(new PersonalTrip(key, id, travel, _world.CurrentDate, offer.Cost, offer.Hours,
            _world.PersonalTravelSide(career,fixture,other?.Other ?? _world.PrimaryClub(character.Id))!.Value, payment, history.Id)
            { Shift = offer.Shift, OtherSide = other?.Record, ClubCard = issue, Crossing=crossing, Passage=offer.Passage, Stay=stay });
        if (stay != null) _world.History.Add(stay.Entry(character.Id,career.Trips[^1]));
        if (offer.Passage is { } passage) _world.History.Add(passage.Evidence(character.Id,career.Trips[^1]));
        if (crossing!=null) _world.History.Add(crossing.Evidence(character.Id,career.Trips[^1]));
        IssueGuestTicket(sector, payment, character.Id.Value, null, 1);
    }

    private PersonalTripOffer QuotePersonalTrip(PersonalCareer career, Fixture fixture, PersonalTravel travel,ClubFollowing? other=null,bool shuttle=false,AwayStay? stay=null)
    {
        bool byRoad=CityJourneyRegistry.RegularBus(_world,other?.Other ?? _world.PrimaryClub(career.CharacterId),fixture);
        if(byRoad && travel==PersonalTravel.AwayRail || !byRoad && travel==PersonalTravel.AwayBus)
            throw new InvalidOperationException("The selected service does not operate here.");
        var (label, amount, hours, side) = travel switch
        {
            PersonalTravel.HomeTicket => ("Home ticket", HomeBook.Single, 3, MatchdayVenue.Home),
            PersonalTravel.AwayBus => ("Away bus ticket", 18m, 4, MatchdayVenue.Away),
            PersonalTravel.AwayRail => ("Away rail ticket", CoastTicket.RailFare, 7, MatchdayVenue.Away),
            PersonalTravel.AwayExpress => ("Away express ticket", CoastTicket.ExpressFare, 4, MatchdayVenue.Away),
            _ => throw new ArgumentOutOfRangeException(nameof(travel))
        };
        var character = GetCharacter(career.CharacterId);
        var journey = side == MatchdayVenue.Away && CityJourneyRegistry.Covers(_world)
            ? MunicipalJourneyFor(character.ClubAffinity, fixture) : null;
        if (journey is { Kilometres: var km })
        {
            // Each ticket pays for both legs. Personal travel has separate time and price assumptions from a group charter.
            amount = AwayShift.TicketPrice(travel,km);
            hours = AwayShift.TicketHours(travel,km,false);
        }
        // The reserved time includes advance planning. An experienced traveler spends less of it arranging a regular rail trip.
        if (travel is PersonalTravel.AwayRail or PersonalTravel.AwayBus && CareerPractice().KnowsAwayRoutine) hours--;
        if(travel==PersonalTravel.HomeTicket && career.CurrentCard(_world,fixture) is { } registered)
            amount=registered.Pass is { } pass && HomeBook.Covers(pass,_world,fixture) ? 0m : HomeBook.MemberPrice;
        bool home=travel==PersonalTravel.HomeTicket;
        if(home && WharfCrossing.Applies(_world,fixture)) hours=shuttle ? WharfCrossing.Bus : WharfCrossing.Walk;
        if(home && amount>0) amount-=_world.HomeReduction(fixture.Id,_world.CurrentDate,career.CurrentCard(_world,fixture)!=null);
        var billTo=home && (career.CurrentCard(_world,fixture)!=null || _world.HomeReduction(fixture.Id,_world.CurrentDate)>0)
            ? fixture.HomeClubId : character.ClubAffinity;
        var passage=CoastTicket.Quote(_world,fixture,travel,_world.CurrentDate);
        var cost = passage?.Total(_world,fixture,travel,_world.CurrentDate)
            ?? _world.EconomyAt(billTo, _world.CurrentDate).Quote(amount, side == MatchdayVenue.Away);
        if (stay != null)
        {
            if (cost != stay.Fare || hours != stay.Schedule.TotalHours())
                throw new InvalidOperationException("The underlying fare or schedule has changed.");
            cost = stay.Total();
            hours = stay.Schedule.Matchday;
        }
        if (career.Trips.FirstOrDefault(t => t.FixtureId == fixture.Id && t.Travel == travel) is { } paid)
        {
            cost = paid.Cost;
            hours = paid.Hours;
            passage = paid.Passage;
        }
        string? reason = null;
        AwayShift? shift = null;
        if (fixture.Date <= _world.CurrentDate || fixture.Result is not null || _world.PersonalTravelSide(career,fixture,other?.Other ?? _world.PrimaryClub(character.Id)) != side)
            reason = "This ticket does not serve the upcoming fixture.";
        else if (JourneyHomeHours(fixture.Date)>0 || SideTicketDay(career,fixture.Date) || other != null && career.Trips.Any(t =>
            !PersonalRefund.Closed(t) && GetFixture(t.FixtureId).Date == fixture.Date))
            reason = "The day is already committed.";
        else if (career.OtherSportDay(fixture.Date) || career.AwayDays?.Any(d => d.Day == fixture.Date) == true || ItineraryAt(career, fixture.Date) != null)
            reason = "The day is already committed.";
        else if (career.Trips.Any(item => item.FixtureId == fixture.Id))
            reason = "You have already booked this match.";
        else if (_world.CoastTravelBlock(character.ClubAffinity,fixture,_world.CurrentDate) is { } border) reason = border;
        else if (passage!=null && _world.CurrentDate>passage.Deadline) reason=passage.Permit ? CoastAgreement.TooLate : CoastTicket.Late;
        else if (passage!=null && PersonalFreeHours(_world.CurrentDate)<passage.BookingHours) reason=CoastTicket.Busy;
        else if (PersonalAccessBlock(career, fixture) is { } admission) reason = admission;
        else if (side == MatchdayVenue.Away && GuestWindow(fixture)?.Availability(_world.CurrentDate).Remaining == 0)
            reason = SoldOut;
        else if (PersonalFreeHours(fixture.Date) < hours)
        {
            reason = $"Your current schedule cannot spare {hours} hours on matchday.";
            if (journey != null && _world.PersonalBalance(character.Id) >= cost)
                shift = PreviewAwayShift(career,fixture,hours,MinimumTripHealth(travel));
        }
        else if (career.Health < MinimumTripHealth(travel)) reason = "You need to rest before taking this trip.";
        else if (_world.PersonalBalance(character.Id) < cost+(shuttle ? WharfCrossing.Fare : 0))
            reason = $"Your personal funds do not cover the {cost+(shuttle ? WharfCrossing.Fare : 0):0.00} unit ticket.";
        return new PersonalTripOffer(fixture.Id, travel, label, cost, hours, reason) { Kilometres = journey?.Kilometres, Shift = shift, Passage=passage, LocalFare=shuttle ? WharfCrossing.Fare : 0 };
    }

    public const string CredentialRequired = "You need a personal Fan ID for this fixture.";
    public const string ForeignCredential = "The host stadium requires a different Fan ID. Registration at your club will not cover this match.";
    public const string ClubSuspended = "Your club is suspended from international club friendlies on the match date.";
    public const string PledgedBoycott = "You pledged to observe your group's boycott of this fixture.";

    private bool PersonalAccess(PersonalCareer career, Fixture fixture) => PersonalAccessBlock(career, fixture) is null;

    // A card cannot override a personal commitment or reinstate a club. Do not
    // suggest paying for it first if either of these prevents this admission.
    private string? PersonalAccessBlock(PersonalCareer career, Fixture fixture)
    {
        var id = career.CharacterId;
        if (career.Continuity?.SitsOut(fixture.Id) == true) return ClubContinuity.Absent;
        if (fixture.Kind == FootballFixtureKind.InternationalClubFriendly &&
            _world.ClubCompetitionSuspended(_world.PrimaryClub(id), fixture.Date)) return ClubSuspended;
        if (!career.Trips.Exists(t => t.FixtureId == fixture.Id && t.Pledge?.Alone == true) &&
            _world.Organizations.Values.Any(group => group.Members.TryGetValue(id, out var status)
                && WorldState.IsCurrentMember(status) && BoycottsFixture(group, fixture, id))) return PledgedBoycott;
        if (!_world.RequiresIdentification(fixture, id)) return null;
        return _world.CountryOf(_world.PrimaryClub(id))?.Id == _world.StadiumIdentificationOn(fixture)?.CountryId
            ? CredentialRequired : ForeignCredential;
    }

    public static int MinimumTripHealth(PersonalTravel travel) => travel is PersonalTravel.AwayRail or PersonalTravel.AwayBus || PersonalItinerary.IsLinked(travel) ? 40 : 25;

    // A group banner cannot override a personal ticket holder's health or diary.
    // Evaluate both entries at the gate using the same spent hours, never a forecast.
    private PersonalTripResult GateResult(PersonalCareer career,Fixture fixture,PersonalTrip trip)
    {
        if(trip.Pledge?.Alone==false) return PersonalTripResult.StayedAway;
        if(!PersonalAccess(career,fixture)) return PersonalTripResult.AccessDenied;
        var otherHours=PersonalNonTripHours(career,fixture.Date)
            + career.Trips.Where(item=>item.Result is PersonalTripResult.Attended or PersonalTripResult.AttendedWithGroup
                && GetFixture(item.FixtureId).Date==fixture.Date).Sum(item=>item.Hours);
        if (trip.Stay is { } stay && PersonalHoursBalance(stay.Departure()) < 0)
            return PersonalTripResult.TimeConflict;
        if(PersonalDayHours(career,fixture.Date)-otherHours<trip.Hours) return PersonalTripResult.TimeConflict;
        return career.Health<MinimumTripHealth(trip.Travel) ? PersonalTripResult.HealthConflict : PersonalTripResult.Attended;
    }

    private void ResolvePersonalTrip(Fixture fixture)
    {
        if (_world.Career is not { } career) return;
        var index = career.Trips.FindIndex(item => item.FixtureId == fixture.Id && item.Result is null);
        if (index < 0) return;
        var id = career.CharacterId;
        var trip = career.Trips[index];
        var result = HasAttended(id, fixture.Id) ? PersonalTripResult.AttendedWithGroup
            : GateResult(career,fixture,trip);
        var summary = result switch
        {
            PersonalTripResult.Attended => "attended on a personal ticket",
            PersonalTripResult.AttendedWithGroup => "attended with the organization on the same matchday",
            PersonalTripResult.AccessDenied => "could not enter under the current access rules",
            PersonalTripResult.StayedAway => "chose to leave a paid home ticket unused",
            PersonalTripResult.TimeConflict => "missed the match because of a time conflict",
            _ => "missed the match to protect their health"
        };
        var history = AddPersonalHistory("PersonalTripResolved",
            $"{Name(id)} {summary}: {FixtureLabel(fixture)}. The personal ticket was already paid.",
            trip.Id.Value, fixture.Id.Value, id.Value);
        career.Trips[index] = trip with { Result = result, OutcomeId = history.Id };
        if (trip.Travel == PersonalTravel.AwayFirst && result is PersonalTripResult.TimeConflict or PersonalTripResult.HealthConflict)
            SettleReturn(new PersonalRefund(career.Trips[index + 1], _world.CurrentDate, false, true), fixture.Date);
        if (result is PersonalTripResult.Attended or PersonalTripResult.AttendedWithGroup)
        {
            career.Health = Math.Max(0, career.Health - (trip.Venue == MatchdayVenue.Away ? 12 : 5));
            AddMemories(new[] { id }, history, $"Attended {FixtureLabel(fixture)} during a personal career.", 3, true);
            if (result == PersonalTripResult.Attended) _world.StampPersonalTrip(trip.Id);
            UpdateRecognition(career);
        }
    }

    private void AdvancePersonalCareer(DateOnly date)
    {
        if (_world.Career is not { } career) return;
        if (career.StandingVersion == null || date.DayOfYear == 1) UpdateRecognition(career);
        CheckAccountDeadline(career,date);
        AdvanceDesignDesk(career,date);
        ReadPressShares(career,date);
        AdvancePublication(career,date);
        OfferTeachingReferral(career,date);
        OfferArchiveReturn(career,date);
        if (career.SundayBooking(date) is { } booking)
        {
            var record = PersonalCareer.SundayRecord(booking.RecordId, date);
            _world.History.Add(new HistoricalEvent(record, date, "PersonalActivity",
                $"{Name(career.CharacterId)}: {ActivityLabel(PersonalActionKind.Family)} ({PersonalCareer.VisitHours} hours).",
                [career.CharacterId.Value, booking.RecordId.Value])
                { Provenance = DataProvenance.Simulated, RestrictedTo = [] });
            career.Activities.Add(new(PersonalActionKind.Family, date, PersonalCareer.VisitHours, record, null));
            career.FamilySupport = Math.Min(100, career.FamilySupport + PersonalCareer.VisitSupport);
        }
        if (career.Sport?.LastOrDefault() is { Result: null } session && session.Day == date)
            SettleCourt(career, session);
        AdvanceTicketCharity(career, date);
        ReviewPersonalApplications(career, date);
        if (date.DayOfWeek != DayOfWeek.Monday) return;
        var character = GetCharacter(career.CharacterId);
        var week = career.PayWeek(date, _world.EconomyAt(character.ClubAffinity, date).HouseholdIncome);
        if (week.Amount > 0) PersonalPayment(character.Id, week.Amount, "Weekly pay");
        career.Health = Math.Clamp(career.Health + career.WorkHealth(week, character.Age(date)), 0, 100);
        var housework = career.HasHousework(date);
        var stayedHome = career.AwayDays?.Any(d => d.Result == AwayDayResult.FamilyTime && date.DayNumber - d.Day.DayNumber is >= 1 and <= 7) == true;
        if (!housework && !stayedHome && !career.Activities.Any(item => item.Kind == PersonalActionKind.Family && date.DayNumber - item.On.DayNumber <= 7))
            career.FamilySupport = Math.Max(0, career.FamilySupport - 8);
        if (!HouseholdDue(career, date)) return;
        career.FirstHouseholdBill ??= date;
        if (career.ShiftWeekEligible(date)) career.ShiftWeeksFrom ??= date;
        var cost = career.WeeklyCost(date, housework);
        var cover = career.NeedsCover(date);
        var paid = Math.Clamp(_world.PersonalBalance(career.CharacterId), 0m, cost);
        if (paid > 0) PersonalPayment(career.CharacterId, -paid, PersonalCareer.HouseholdCategory);
        // Apply in-kind relief only after actual cash has been spent. It cannot cover a home help invoice.
        if (_world.Pantry is {Delivery:not null} pantry)
            paid += pantry.InKind(_world,career,date,cost-paid);
        if (cover)
        {
            // Keep the original essentials receipt intact. This is a separate
            // service supplied on the first Monday, paid from remaining funds.
            if (!_world.History.Any(h => h.Type == PersonalCareer.CoverStarted))
                _world.History.Add(new HistoricalEvent(new EventId(career.HomeHelpId(date, true)), date,
                    PersonalCareer.CoverStarted, PersonalCareer.CoverStarted, [career.CharacterId.Value])
                    { Provenance = DataProvenance.Simulated, RestrictedTo = [] });
            var extra = Math.Clamp(_world.PersonalBalance(career.CharacterId), 0m, PersonalCareer.CoverCost);
            if (extra > 0) _world.Transactions.Add(new FinancialTransaction(career.HomeHelpId(date), date, -extra,
                career.CharacterId.Value.ToString(), PersonalCareer.CoverCategory, "Personal: " + PersonalCareer.CoverCategory));
            paid += extra;
            cost += PersonalCareer.CoverCost;
            career.Health = Math.Max(0, career.Health - PersonalCareer.CoverFatigue);
        }
        if (paid < cost)
        {
            career.Health = Math.Max(0, career.Health - PersonalCareer.ShortfallHealthCost);
            career.FamilySupport = Math.Max(0, career.FamilySupport - PersonalCareer.ShortfallSupportCost);
        }
    }

    // A live career enters the budget after four weeks. Existing careers start at
    // their next bill, and an activated budget follows the save through mode changes.
    private bool HouseholdDue(PersonalCareer career, DateOnly monday) =>
        career.FirstHouseholdBill is { } first ? monday >= first
            : _recurringPilotSeasons && monday >= career.EarliestHouseholdBill();

    public HouseholdForecast? PreviewHousehold()
    {
        var career = ActiveCareer();
        var monday = PersonalCareer.NextPayDay(_world.CurrentDate);
        if (!HouseholdDue(career, monday)) return null;
        var done = career.HasHousework(monday);
        var cost = career.WeeklyCost(monday, done, forecast: true) + (career.NeedsCover(monday) ? PersonalCareer.CoverCost : 0m);
        var income = _world.EconomyAt(GetCharacter(career.CharacterId).ClubAffinity, monday).HouseholdIncome;
        var net = _world.PersonalBalance(career.CharacterId) + career.PayWeek(monday, income).Amount - cost;
        if (PreviewMemberDues() is { } dues && dues.Day <= monday) net -= dues.Paid;
        var previous = monday.AddDays(-7);
        var gap = -net - (career.NeedsCover(monday) ? PersonalCareer.CoverCost : 0m);
        var estimate = _world.Pantry?.InKind(_world,career,monday,gap) ?? 0m;
        decimal missed = 0, supplied = 0;
        if (career.FirstHouseholdBill <= previous)
        {
            var account = career.CharacterId.Value.ToString();
            var paid = _world.Transactions.LastOrDefault(t => t.Date == previous && t.Source == account
                && t.Category == "Personal: " + PersonalCareer.HouseholdCategory);
            missed = career.WeeklyCost(previous, career.HasHousework(previous)) + (paid?.Amount ?? 0m);
            if (_world.Pantry is {Delivery:not null} pantry)
            {
                supplied = pantry.InKind(_world,career,previous,missed);
                missed -= supplied;
            }
            if (career.NeedsCover(previous) && _world.History.Any(h => h.Type == PersonalCareer.CoverStarted && h.Date <= previous))
            {
                var help = _world.Transactions.LastOrDefault(t => t.Date == previous && t.Source == account
                    && t.Category == "Personal: " + PersonalCareer.CoverCategory);
                missed += PersonalCareer.CoverCost + (help?.Amount ?? 0m);
            }
        }
        return new(monday, cost, Math.Max(0, net), Math.Max(0, -net-estimate), missed, done)
            { PantryEstimate=estimate, PantryLastWeek=supplied };
    }

    private HistoricalEvent AddPersonalHistory(string type, string summary, params Guid[] references) =>
        AddRestrictedHistory(type, summary, Array.Empty<OrganizationId>(), references);

    private Guid PersonalPayment(CharacterId id, decimal amount, string category)
    {
        var transaction = _world.NextDeterministicGuid();
        var account = id.Value.ToString();
        _world.Transactions.Add(new FinancialTransaction(transaction, _world.CurrentDate, amount,
            amount < 0 ? account : "Personal income", amount < 0 ? category : account, $"Personal: {category}"));
        return transaction;
    }
}
