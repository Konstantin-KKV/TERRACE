using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateParcelNotice(WorldState world,int version)
    {
        var records=world.History.Where(r=>r.Type==ParcelNotice.Evidence).ToArray();
        if(world.Career is not {ParcelLoss:{ } notice} person)
        {
            if(version==ParcelNoticeVersion || records.Length!=0)
                throw new InvalidDataException("A parcel posting lost its reassignment.");
            return;
        }
        var crisis=world.EconomicCrises.Find(c=>c.AnnouncementId==notice.Announcement);
        var post=person.Postings?.Find(p=>p.Entry(person).Id==notice.Appointment);
        var note=notice.Entry(person);
        if(version<ParcelNoticeVersion || crisis==null || crisis.DepotCityId!=DepotPlacement.Origin ||
           crisis.AnnouncedOn!=notice.Issued || crisis.StartsOn!=notice.Closed ||
           world.CrisisFor(world.Characters[person.CharacterId].ClubAffinity)?.Id!=crisis.Id ||
           post==null || !ParcelNotice.Affected(post,crisis) || post.Signed>notice.Issued ||
           records is not [var row] ||
           row.Id!=note.Id || row.Date!=note.Date || row.Description!=note.Description ||
           row.RestrictedTo is not {Count:0} || row.Provenance!=note.Provenance ||
           !row.RelatedEntityIds.SequenceEqual(note.RelatedEntityIds))
            throw new InvalidDataException("The private shift notice differs from the appointment or depot calendar.");
        var at=world.History.FindIndex(h=>h.Id==row.Id);
        var signed=world.History.FindIndex(h=>h.Id==notice.Appointment);
        var announced=world.History.FindIndex(h=>h.Id==notice.Announcement);
        if(signed<0 || announced<=signed || at<=announced ||
            world.History.Skip(signed+1).Take(at-signed-1).Any(h=>h.Type=="PersonalShiftChanged" &&
                h.RelatedEntityIds.Contains(person.CharacterId.Value)))
            throw new InvalidDataException("This shift was not active at the time of the announcement.");
    }

    private static void ValidateEarnedPostings(WorldState world,int version)
    {
        if(world.Career is not { Postings:{ } jobs } c || !jobs.Any(j=>j.Work!=null))
        {
            if(version==EarnedPostingVersion) throw new InvalidDataException("A temporary job lost its work samples.");
            return;
        }
        if(version<EarnedPostingVersion) throw new InvalidDataException("Unsupported posting evidence.");
        var sources=c.InterestExamples().ToArray();
        foreach(var post in jobs.Where(j=>j.Work!=null))
            if(CivilPosting.Qualify(post.Job,post.Signed,sources,jobs)!=post.Work)
                throw new InvalidDataException("A temporary job needs two distinct completed examples.");
    }

    private static void ValidateCivilPostings(CampaignSnapshot snapshot,WorldState world)
    {
        var proof=world.History.Where(r=>r.Type==CivilPosting.Evidence).ToArray();
        if(world.Career?.Postings is not {Count:>0} posts)
        {
            if(proof.Length!=0 || world.Career?.Postings!=null || snapshot.FormatVersion==CivilPostingVersion)
                throw new InvalidDataException("A civilian job is missing its employment record.");
            return;
        }
        var c=world.Career;
        if(snapshot.FormatVersion<CivilPostingVersion || posts.Count!=proof.Length)
            throw new InvalidDataException("Incomplete employment evidence.");
        CivilPosting? last=null;
        for(int i=0;i<posts.Count;i++)
        {
            var p=posts[i];
            if(p==null || !Enum.IsDefined(p.Job) || p.Signed<c.StartedOn || p.Signed>world.CurrentDate ||
                (CivilPosting.EvidenceFor(p.Job)!=null)!=(p.Work!=null) ||
                p.Work is {First:null} or {Latest:null} ||
                p.Signed.DayNumber>DateOnly.MaxValue.DayNumber-CivilPosting.Days-7 ||
                last!=null && (p.Signed<=last.Signed || p.Contract==last.Contract && p.Signed<c.PostingEnd(last)) ||
                c.EmploymentOn(p.Signed)!=PersonalEmployment.PartTime || c.ContractOn(p.Signed)!=p.Contract ||
                c.OnPlacement(p.First)) throw new InvalidDataException("Invalid posting period or employer.");
            var note=p.Entry(c);
            var row=proof[i];
            if(note.Id!=row.Id || note.Date!=row.Date || note.Description!=row.Description ||
                note.Provenance!=row.Provenance || row.RestrictedTo is not {Count:0} ||
                !note.RelatedEntityIds.SequenceEqual(row.RelatedEntityIds))
                throw new InvalidDataException("Invalid private assignment receipt.");
            last=p;
        }
    }

    private static void ValidatePersonalPayroll(CampaignSnapshot snapshot, WorldState world)
    {
        if (world.Career?.Postings==null && (snapshot.FormatVersion==CivilPostingVersion ||
            world.History.Any(h=>h.Type==CivilPosting.Evidence)))
            throw new InvalidDataException("Missing employment record.");
        var records = world.History.Where(item => item.Type == "PersonalShiftChanged").ToArray();
        if (world.Career?.WorkChanges is null && (records.Length > 0 || snapshot.FormatVersion == WorkScheduleFormatVersion))
            throw new InvalidDataException("A personal employment change has no work schedule.");
        if (world.Career is not { } career) return;
        if (career.WorkChanges is null && career.FirstHouseholdBill is null && career.Opening is null && career.Postings is null) return;
        var changes = career.WorkChanges ?? [];
        if (snapshot.FormatVersion < WorkScheduleFormatVersion || career.WorkChanges is { Count: 0 } || changes.Count != records.Length)
            throw new InvalidDataException("Invalid work schedule version or number of changes.");
        var id = career.CharacterId;
        var legacy = world.History.Where(item => item.Type == "PersonalEmploymentChanged"
            && item.RelatedEntityIds.Contains(id.Value)).ToArray();
        var seen = new HashSet<EventId>();
        for (int i = 0; i < changes.Count; i++)
        {
            var change = changes[i];
            var record = records[i];
            if (change is null || !Enum.IsDefined(change.Before) || !Enum.IsDefined(change.After)
                || change.Before == change.After || change.Day < career.StartedOn || change.Day > world.CurrentDate
                || (i > 0 && (change.Day <= changes[i - 1].Day || change.Before != changes[i - 1].After))
                || change.RecordId.Value == Guid.Empty || !seen.Add(change.RecordId)
                || record.Id != change.RecordId || record.Date != change.Day || record.RestrictedTo is not { Count: 0 }
                || record.RelatedEntityIds.Count != 1 || !record.RelatedEntityIds.Contains(id.Value))
                throw new InvalidDataException("Invalid personal shift order, history, or contract.");
        }
        if (changes.Count > 0 && (changes[^1].After != career.Employment || legacy.Any(record => record.Date >= changes[0].Day)
            || (legacy.Length == 0 && changes[0].Before != PersonalCareer.OpeningJob(career.Opening ?? CareerOpening.Regular))))
            throw new InvalidDataException("Personal schedule disagrees with the active or opening contract.");

        ValidateCivilPostings(snapshot,world);
        // A pre-v32 career can have years of settled receipts under the old terms.
        // The household ledger also proves a modern pay week, even when the
        // first structured change comes later or the contract never changes.
        // Leave earlier deposits alone. Never infer employment from prose.
        var first = career.Opening != null ? PersonalCareer.NextPayDay(career.StartedOn) : changes.Count > 0 ? PersonalCareer.NextPayDay(changes[0].Day) : career.FirstHouseholdBill ?? career.Postings![0].First;
        if (career.FirstHouseholdBill is { } bill && bill < first) first = bill;
        if (career.Postings is {Count:>0} posts && posts[0].First<first) first=posts[0].First;
        if (first.DayOfWeek != DayOfWeek.Monday || first <= career.StartedOn)
            throw new InvalidDataException("Invalid first personal payday.");
        var club = world.Characters[id].ClubAffinity;
        var account = id.Value.ToString();
        var receipts = new Dictionary<DateOnly, decimal>();
        foreach (var payment in world.Transactions.Where(item => item.Category == "Personal: Weekly pay" && item.Date >= first))
        {
            if (payment.Date.DayOfWeek != DayOfWeek.Monday || payment.Date > world.CurrentDate
                || payment.Amount <= 0m || payment.Source != "Personal income" || payment.Destination != account
                || !receipts.TryAdd(payment.Date, payment.Amount))
                throw new InvalidDataException("Invalid personal payday, recipient or duplicate payment.");
        }
        for (int day = first.DayNumber; day <= world.CurrentDate.DayNumber; day += 7)
        {
            var date = DateOnly.FromDayNumber(day);
            var week = career.PayWeek(date, world.EconomyAt(club, date).HouseholdIncome);
            if (receipts.GetValueOrDefault(date) != week.Amount)
                throw new InvalidDataException("Personal pay disagrees with the work schedule.");
        }
    }

    private static void LoadPersonalCareer(CampaignSnapshot snapshot, WorldState world)
    {
        var single=snapshot.PersonalCareer?.Activities?.Any(a=>a?.Kind==PersonalActionKind.SingleSunday)==true;
        if (single ? snapshot.FormatVersion<SingleSundayVersion :
            snapshot.FormatVersion==SingleSundayVersion ||
            world.Transactions.Any(t=>t.Category=="Personal: "+PersonalCareer.SingleSundayPlan))
            throw new InvalidDataException("A single family Sunday requires a matching activity and version.");
        if (snapshot.FormatVersion < 15 && (snapshot.PersonalCareer is not null || snapshot.PassportStamps?.Any(item => item.PersonalTripId is not null) == true))
            throw new InvalidDataException($"Format version {snapshot.FormatVersion} cannot contain a personal career.");
        if (snapshot.FormatVersion == OpeningFormatVersion && snapshot.PersonalCareer?.Opening == null
            || snapshot.FormatVersion < OpeningFormatVersion && snapshot.PersonalCareer?.Opening != null)
            throw new InvalidDataException("A career opening requires matching versioned terms.");
        if (snapshot.PersonalCareer is not { } career) return;
        var opening = career.Opening ?? CareerOpening.Regular;
        if (!Enum.IsDefined(opening) || career.Opening == CareerOpening.Regular
            || career.Opening != null && career.WorkChanges is null && career.Employment != PersonalCareer.OpeningJob(opening))
            throw new InvalidDataException("Invalid opening employment.");
        if (career.Identity is { } identity && (snapshot.FormatVersion < SupporterIdentityFormatVersion || !identity.IsValid()))
            throw new InvalidDataException("A personal identity has incompatible or invalid fields.");
        if (career.Keepsakes is { } keepsakes && (snapshot.FormatVersion < SupporterIdentityFormatVersion || keepsakes.Any(item =>
            item is null || !Enum.IsDefined(item.Kind) || string.IsNullOrWhiteSpace(item.Caption)
            || item.Caption.Length > PassportKeepsake.MaximumCaptionLength || item.Caption.Any(char.IsControl)
            || item.FiledOn < career.StartedOn || item.FiledOn > world.CurrentDate)
            || keepsakes.Select(item => (item.FixtureId, item.Kind)).Distinct().Count() != keepsakes.Count
            || keepsakes.Select(item => item.HistoryId).Distinct().Count() != keepsakes.Count))
            throw new InvalidDataException("A personal passport contains an invalid entry.");
        var id = career.CharacterId;
        if (!world.Characters.TryGetValue(id, out var character) || !Enum.IsDefined(career.Employment)
            || career.StartedOn > world.CurrentDate || character.Age(career.StartedOn) < 16
            || career.Health is < 0 or > 100 || career.FamilySupport is < 0 or > 100 || career.Reputation is < 0 or > 100
            || career.EducationSessions is < 0 or > PersonalCareer.EducationTarget || career.Trips is null || career.Activities is null || career.Commitments is null
            || career.Activities.Any(item => item is null) || career.Trips.Any(item => item is null)
            || !InstitutionRecord(world, career.StartedId, "PersonalCareerStarted", career.StartedOn, id.Value)
            || world.Transactions.Count(item => item.Category == "Personal: Starting savings") != 1
            || !world.Transactions.Any(item => item.Category == "Personal: Starting savings" && item.Date == career.StartedOn
                && item.Amount == PersonalCareer.SavingsFor(opening) && item.Source == "Personal income"
                && item.Destination == id.Value.ToString())
            || world.PersonalBalance(id) < 0)
            throw new InvalidDataException("A personal career has an invalid supporter, opening account or current circumstances.");

        var sundays = ValidateFamilySundays(world, career);
        var activities = new HashSet<(PersonalActionKind, DateOnly)>();
        foreach (var action in career.Activities)
        {
            if (!Enum.IsDefined(action.Kind) || !activities.Add((action.Kind, action.On)) || action.On < career.StartedOn
                || action.On > world.CurrentDate || action.Hours <= 0
                || !InstitutionRecord(world, action.RecordId, "PersonalActivity", action.On, id.Value))
                throw new InvalidDataException("A personal activity has an invalid date, cost, or history record.");
            if (action.Kind == PersonalActionKind.Family && sundays.Remove(action.On, out var booking))
            {
                if (action.TransactionId != null || action.Hours != PersonalCareer.VisitHours
                    || action.RecordId != PersonalCareer.SundayRecord(booking, action.On)
                    || !PrivateActivity(world, action, id, booking.Value))
                    throw new InvalidDataException("Invalid prepaid family visit.");
            }
            else if (PersonalCareer.FamilyVisits(action.Kind) == 0 &&
                ((action.TransactionId is not null) != (action.Kind is PersonalActionKind.Family or PersonalActionKind.Study)
                || (action.TransactionId is { } payment && !PersonalDebit(world, id, action.On, payment,
                    action.Kind == PersonalActionKind.Family ? PersonalCareer.VisitCost : 12m))))
                throw new InvalidDataException("A personal activity has an invalid payment.");
        }
        if (sundays.Keys.Any(day => day <= world.CurrentDate))
            throw new InvalidDataException("Missing prepaid family visit.");
        if (career.EducationSessions != career.Activities.Count(item => item.Kind == PersonalActionKind.Study)
            || (career.EducationSessions == PersonalCareer.EducationTarget && !character.Skills.Contains(CharacterSkill.Logistics)))
            throw new InvalidDataException("A supporter has inconsistent education progress.");

        var trips = new HashSet<PersonalTripId>();
        var fixtures = new HashSet<FixtureId>();
        foreach (var trip in career.Trips)
        {
            var fixture = IndexFor(world).Fixtures[trip.FixtureId].SingleOrDefault();
            if (fixture is null || trip.Id.Value == Guid.Empty || !trips.Add(trip.Id) || !fixtures.Add(trip.FixtureId)
                || trip.BookedOn < career.StartedOn || trip.BookedOn > world.CurrentDate || trip.BookedOn >= fixture.Date
                || !Enum.IsDefined(trip.Travel) || (trip.OtherSide == null
                    ? world.PersonalTravelSide(career,fixture,world.ClubAtEntry(career,trip.BookedOn,trip.BookedId)) != trip.Venue
                    : trip.Travel != PersonalTravel.AwayExpress || trip.Venue != MatchdayVenue.Away)
                || (trip.Venue == MatchdayVenue.Home) != (trip.Travel == PersonalTravel.HomeTicket)
                || trip.Hours <= 0 || trip.Cost < 0 ||
                    (trip.Cost==0 ? trip.ClubCard==null || trip.Travel!=PersonalTravel.HomeTicket :
                       !PersonalDebit(world, id, trip.BookedOn, trip.TransactionId, trip.Cost))
                || !InstitutionRecord(world, trip.BookedId, "PersonalTripBooked", trip.BookedOn, trip.Id.Value, id.Value, fixture.Id.Value, trip.TransactionId)
                || !PersonalRefund.Closed(trip) && (trip.Result is not null) != (fixture.Result is not null) || (trip.OutcomeId is not null) != (trip.Result is not null)
                || (!PersonalRefund.Closed(trip) && trip.Result is { } result && (!Enum.IsDefined(result) || !InstitutionRecord(world, trip.OutcomeId!.Value,
                    "PersonalTripResolved", fixture.Date, trip.Id.Value, id.Value, fixture.Id.Value))))
                throw new InvalidDataException("A personal trip has an invalid fixture, payment or attendance record.");
        }
        world.StartPersonalCareer(career);
    }

    private static void ValidateCareerProgression(CampaignSnapshot snapshot, WorldState world)
    {
        if (world.Career is not { } career)
        {
            ValidateContributions(world);
            return;
        }
        if (career.Commitments is null || (snapshot.FormatVersion < 16 && career.Commitments.Count > 0))
            throw new InvalidDataException("A personal career has commitments in an incompatible or incomplete save.");
        bool sponsored = career.Commitments.Any(c => c?.Kind == CareerCommitmentKind.VouchForTrainee);
        if (sponsored ? snapshot.FormatVersion < SponsorshipFormatVersion : snapshot.FormatVersion == SponsorshipFormatVersion)
            throw new InvalidDataException("A trainee sponsorship needs a matching save format.");
        ValidateDebriefs(snapshot, world, career);
        var ids = new HashSet<EventId>();
        DateOnly? retirement = null;
        DateOnly? lastDate = null;
        foreach (var item in career.Commitments)
        {
            if (item is null || !Enum.IsDefined(item.Kind) || !ids.Add(item.RecordId) || item.On < career.StartedOn
                || item.On > world.CurrentDate || item.On < lastDate || item.Hours is < 1 or > 3
                || (item.OrganizationId is { } group && (!world.Organizations.TryGetValue(group, out var organization)
                    || (organization.ClubId != world.ClubAtEntry(career,item.On,item.RecordId) &&
                        // ValidateSectionContacts verifies the private action, society and paid ticket after circuit binding.
                        !(item.Kind==CareerCommitmentKind.MeetSupporter && item.Subject==null &&
                            (career.CityVisits?.Any(v=>v!=null && v.Meeting==item.RecordId && v.Group==group &&
                                v.Host==item.Counterpart && v.On==item.On && group==PrintResidency.Assembly &&
                                v.Activity==CityActivity.PrintTable)==true ||
                             career.SectionFriends?.Any(e=>e!=null && e.Introduction==null && e.Action==item.RecordId &&
                                e.Day==item.On && e.Circle==group && e.Contact==item.Counterpart)==true ||
                             career.CityExchanges?.Any(e=>e!=null && e.Action==item.RecordId &&
                                e.On==item.On && e.Circle==group && e.Friend==item.Counterpart)==true)))))
                || (item.OrganizationId is null) != (item.Kind == CareerCommitmentKind.Register)
                || (item.Counterpart is { } other && (other == career.CharacterId || !world.Characters.ContainsKey(other)))
                || (item.Counterpart is not null) != (item.Kind is CareerCommitmentKind.MeetSupporter or CareerCommitmentKind.SeekSponsor or CareerCommitmentKind.Mentor or CareerCommitmentKind.VouchForTrainee
                    or CareerCommitmentKind.MatchDebrief or CareerCommitmentKind.ShareHistory or CareerCommitmentKind.Contribute or CareerCommitmentKind.Introduction)
                || !CareerSubjectMatches(world, career, item))
                throw new InvalidDataException("A career commitment has an invalid date, participant or decision reference.");

            var references = new[] { career.CharacterId.Value, item.OrganizationId?.Value, item.Counterpart?.Value, item.Subject }
                .Where(reference => reference.HasValue).Select(reference => reference!.Value).ToArray();
            var type = item.Kind == CareerCommitmentKind.MeetSupporter && item.Subject != null
                ? GuestConversation.Evidence : "CareerCommitment";
            if (!InstitutionRecord(world, item.RecordId, type, item.On, references))
                throw new InvalidDataException($"Career commitment {item.RecordId.Value} has no matching historical record.");
            lastDate = item.On;
            if (item.Kind == CareerCommitmentKind.Retire)
            {
                if (retirement is not null)
                    throw new InvalidDataException("A career cannot retire again before returning to activity.");
                retirement = item.On;
            }
            else if (item.Kind == CareerCommitmentKind.ReturnToActivity)
            {
                if (snapshot.FormatVersion < CareerContinuationFormatVersion || retirement is not { } since
                    || item.On.DayNumber - since.DayNumber < PersonalCareer.RetirementBreakDays || item.Hours != 1
                    || world.Characters[career.CharacterId].SteppedBackOn is { } steppedBack && steppedBack <= item.On)
                    throw new InvalidDataException("A career return has no compatible retirement or sufficient break.");
                retirement = null;
            }
        }
        ValidateContributions(world);
        if (retirement is not null && world.Organizations.Values.Any(organization => organization.LeaderId == career.CharacterId))
            throw new InvalidDataException("A retired supporter cannot still hold office.");
    }

    private static void ValidateDebriefs(CampaignSnapshot snapshot, WorldState world, PersonalCareer career)
    {
        var reviews = career.Commitments.Where(c => c?.Kind == CareerCommitmentKind.MatchDebrief).ToArray();
        var receipts = world.History.Where(r => r.Type == "MatchdayDebrief").ToArray();
        bool incompatible = reviews.Length > 0
            ? snapshot.FormatVersion < MatchDebriefFormatVersion : snapshot.FormatVersion == MatchDebriefFormatVersion;
        if (incompatible || receipts.Length != reviews.Length)
            throw new InvalidDataException("A match review is missing from this career.");
        var used = new HashSet<Guid>();
        foreach (var review in reviews)
        {
            if (review.Hours != 2 || review.Subject is not { } id || !used.Add(id) || review.Counterpart is not { } guest
                || review.OrganizationId is not { } group
                || world.MatchdayPlans.FirstOrDefault(p => p.Id.Value == id && p.OrganizationId == group && p.Cost > 0) is not { } plan
                || plan.Outcome is not { } played || !played.Attendees.Contains(guest) || !world.SharedMatch(plan, career.CharacterId)
                || review.On <= played.ResolvedOn || review.On.DayNumber - played.ResolvedOn.DayNumber > PersonalCareer.DebriefDays
                || !world.Fixtures.Any(f => f.Id == plan.FixtureId && f.Kind == FootballFixtureKind.Club)
                || !career.Commitments.Any(c => c?.Kind == CareerCommitmentKind.VouchForTrainee && c.OrganizationId == group
                    && c.Counterpart == guest && world.MembershipCandidacies.Any(b => b.Id.Value == c.Subject
                        && b.Status == CandidacyStatus.Admitted && b.ResolvedOn < played.ResolvedOn))
                || !receipts.Any(r => r.Date == review.On && r.RestrictedTo is { Count: 1 } && r.RestrictedTo.Contains(group)
                    && r.RelatedEntityIds.SequenceEqual(new[] { guest.Value, career.CharacterId.Value, group.Value, id, played.HistoryId.Value })))
                throw new InvalidDataException("A match review needs one paid visit shared with the sponsored member.");
        }
    }

    private static bool ValidSponsorship(WorldState world, PersonalCareer career, CareerCommitment item)
    {
        if (item.Hours != 1 || item.Counterpart is not { } guest || item.OrganizationId is not { } group
            || !world.Characters[guest].Skills.Contains(CharacterSkill.Logistics)
            || !world.MembershipCandidacies.Any(bid => bid.Id.Value == item.Subject && bid.CharacterId == guest
                && bid.OrganizationId == group && bid.NominatedOn == item.On && !bid.NominatedByNpc
                && bid.Recommendation is { } recommendation && recommendation.RecommenderId == career.CharacterId
                && recommendation.RecordedOn == item.On)) return false;
        var lesson = career.Commitments.FirstOrDefault(c => c?.Kind == CareerCommitmentKind.Mentor
            && c.Counterpart == guest && c.OrganizationId == group && c.On < item.On);
        return lesson is not null && item.On.DayNumber - lesson.On.DayNumber <= PersonalCareer.SponsorWindowDays
            && career.Commitments.Count(c => c?.Kind == CareerCommitmentKind.VouchForTrainee && c.Subject == item.Subject) == 1
            && career.Commitments.Where(c => c?.Kind == CareerCommitmentKind.MeetSupporter && c.Counterpart == guest
                && c.OrganizationId == group && c.On < lesson.On).Select(c => c.On).Distinct().Count() >= 2
            && world.History.Any(record => record.Type == "NewcomerLearnedLogistics" && record.Date == lesson.On
                && record.RelatedEntityIds.Contains(career.CharacterId.Value) && record.RelatedEntityIds.Contains(group.Value)
                && record.RelatedEntityIds.Contains(guest.Value));
    }

    private static bool CareerSubjectMatches(WorldState world, PersonalCareer career, CareerCommitment item) => item.Kind switch
    {
        CareerCommitmentKind.MeetSupporter or CareerCommitmentKind.MatchDebrief or CareerCommitmentKind.ShareHistory or CareerCommitmentKind.Contribute => true, // Validated with their own receipts.
        CareerCommitmentKind.FoundBranch => item.Subject.HasValue && item.Petition!=null,
        CareerCommitmentKind.Introduction => item.Subject.HasValue && item.Lead!=null,
        CareerCommitmentKind.Mentor => true, // A subject is a private lesson checked against the original work.
        CareerCommitmentKind.VouchForTrainee => ValidSponsorship(world, career, item),
        CareerCommitmentKind.Apply => world.MembershipCandidacies.Any(bid => bid.Id.Value == item.Subject
            && bid.CharacterId == career.CharacterId && bid.OrganizationId == item.OrganizationId && bid.NominatedOn == item.On),
        CareerCommitmentKind.StandForOffice => world.LeadershipDecisions.Any(decision => decision.Id.Value == item.Subject
            && decision.ChallengerId == career.CharacterId && decision.OrganizationId == item.OrganizationId && decision.OpenedOn == item.On),
        CareerCommitmentKind.SpeakAtAssembly => world.PolicyDisputes.Any(dispute => dispute.Id.Value == item.Subject
            && dispute.OrganizationId == item.OrganizationId && dispute.DeclaredStances.Any(position => position.CharacterId == career.CharacterId
                && position.DeclaredOn == item.On)),
        CareerCommitmentKind.Register => world.ClubTransitions.SelectMany(policy => policy.Credentials).Any(credential =>
            credential.RecordId.Value == item.Subject && credential.CharacterId == career.CharacterId && credential.IssuedOn == item.On
            && credential.SponsorId is null),
        _ => item.Subject is null
    };

    private static bool PrivateActivity(WorldState world, PersonalActivity action, CharacterId id, Guid evidence) =>
        IndexFor(world).History[action.RecordId].ToArray() is [var record]
        && record.Type == "PersonalActivity" && record.Date == action.On && record.RestrictedTo is { Count: 0 }
        && record.RelatedEntityIds.SequenceEqual([id.Value, evidence]);

    private static Dictionary<DateOnly, EventId> ValidateFamilySundays(WorldState world, PersonalCareer career)
    {
        var days = new Dictionary<DateOnly, EventId>();
        var debits = new HashSet<Guid>();
        foreach (var action in career.Activities.Where(a => PersonalCareer.FamilyVisits(a.Kind) > 0))
        {
            var count = PersonalCareer.FamilyVisits(action.Kind);
            var name = count == 1 ? PersonalCareer.SingleSundayPlan : PersonalCareer.SundayPlan;
            if (career.FirstHouseholdBill is not { } first || action.On < first || action.Hours != 1
                || DateOnly.MaxValue.DayNumber - action.On.DayNumber < 7 * count
                || action.TransactionId is not { } id || !debits.Add(id)
                || !PrivateActivity(world, action, career.CharacterId, id)
                || IndexFor(world).Transactions[id].ToArray() is not [var charge]
                || charge.Date != action.On || charge.Amount != -PersonalCareer.VisitCost * count
                || charge.Source != career.CharacterId.Value.ToString()
                || charge.Category != "Personal: " + name || charge.Destination != name)
                throw new InvalidDataException("Invalid family booking or private payment.");
            var sunday = PersonalCareer.NextSunday(action.On);
            for (int i = 0; i < count; i++)
                if (!days.TryAdd(sunday.AddDays(7 * i), action.RecordId))
                    throw new InvalidDataException("Overlapping family bookings.");
        }
        if (career.Activities.Any(a => PersonalCareer.FamilyVisits(a.Kind)==0 &&
            a.TransactionId is {} reused && debits.Contains(reused)))
            throw new InvalidDataException("A prepaid receipt cannot cover a separate activity.");
        if (world.Transactions.Count(t => t.Category=="Personal: "+PersonalCareer.SundayPlan ||
            t.Category=="Personal: "+PersonalCareer.SingleSundayPlan) != debits.Count)
            throw new InvalidDataException("Unmatched family payment.");
        return days;
    }

    private static bool PersonalDebit(WorldState world, CharacterId id, DateOnly on, Guid transactionId, decimal cost) =>
        IndexFor(world).Transactions[transactionId].Any(item => item.Date == on && item.Amount == -cost
            && item.Source == id.Value.ToString() && item.Category.StartsWith("Personal: ", StringComparison.Ordinal));

    private static void ValidatePersonalAttendance(WorldState world)
    {
        if (world.Career is not { } career) return;
        foreach (var keepsake in career.Keepsakes ?? [])
        {
            var stamp = world.PassportStamps.SingleOrDefault(item => item.CharacterId == career.CharacterId && item.FixtureId == keepsake.FixtureId);
            if (stamp is null || keepsake.FiledOn < stamp.Date || !InstitutionRecord(world, keepsake.HistoryId, "PassportKeepsakeFiled",
                keepsake.FiledOn, career.CharacterId.Value, keepsake.FixtureId.Value, stamp.HistoryId.Value))
                throw new InvalidDataException("A passport entry has no corresponding attendance and filing record.");
        }
        foreach (var trip in career.Trips)
        {
            var stamp = world.PassportStamps.SingleOrDefault(item => item.CharacterId == career.CharacterId && item.FixtureId == trip.FixtureId);
            if ((trip.Result == PersonalTripResult.Attended && stamp?.PersonalTripId != trip.Id)
                || (trip.Result == PersonalTripResult.AttendedWithGroup && stamp?.PlanId is null))
                throw new InvalidDataException($"Personal trip {trip.Id.Value} lacks the corresponding passport stamp.");
        }
    }
}
