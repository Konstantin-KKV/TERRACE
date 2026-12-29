using Terrace.Core;

namespace Terrace.Simulation;

public sealed record CareerChoice(string Label, string? UnavailableReason, CareerCommitmentKind Kind,
    CharacterId? Counterpart = null, PolicyPosition? Position = null)
{
    public MatchDebrief? Debrief { get; init; }
    public GuestInvitation? GuestInvitation { get; init; }
    public CareerOutreach? Outreach { get; init; }
    public VeteranStory? Story { get; init; }
}

public sealed partial class CampaignSimulator
{
    public const int EarliestCareerReview = 2;
    public const int CareerReviewDeadline = 7;

    public IReadOnlyList<Organization> CareerOrganizations()
    {
        return OrganizationsOf(ActiveCareer()).ToList();
    }

    private IEnumerable<Organization> OrganizationsOf(PersonalCareer career)
    {
        var club = _world.PrimaryClub(career.CharacterId);
        return _world.Organizations.Values.Where(item => item.ClubId == club)
            .OrderBy(item => item.Name, StringComparer.Ordinal).ThenBy(item => item.Id.Value);
    }

    public IReadOnlyList<CareerChoice> PersonalProgressionChoices(OrganizationId id)
    {
        var career = ActiveCareer();
        var organization = GetOrganization(id);
        if (!SameCareerClub(career, organization)) return [];
        var status = organization.Members.GetValueOrDefault(career.CharacterId, MembershipStatus.FormerMember);
        var steppedBack = HasSteppedBack(career);
        var choices = new List<CareerChoice>();
        void Add(CareerCommitmentKind kind, string label, CharacterId? other = null, PolicyPosition? position = null) =>
            choices.Add(new CareerChoice(label, CareerChoiceBlockedReason(career, kind, organization, other, position),
                kind, other, position));

        if (career.IsRetired && GetCharacter(career.CharacterId).SteppedBackOn is null)
            Add(CareerCommitmentKind.ReturnToActivity, "Return to active supporter life");
        if (!steppedBack && !WorldState.IsCurrentMember(status))
            Add(CareerCommitmentKind.Apply, $"Apply to {organization.Name}");
        if (status == MembershipStatus.Candidate)
            foreach (var sponsor in EligibleRecommenders(organization))
                Add(CareerCommitmentKind.SeekSponsor, $"Ask {Name(sponsor)} to vouch", sponsor);
        if (WorldState.IsCurrentMember(status))
            Add(CareerCommitmentKind.Resign, $"Leave {organization.Name}");
        if (VotingMembers(organization).Contains(career.CharacterId) && !steppedBack)
        {
            Add(CareerCommitmentKind.HelpGroup, "Take a workshop shift with the group");
            if (status is MembershipStatus.RegularMember or MembershipStatus.ActiveMember)
                Add(CareerCommitmentKind.Promote, status == MembershipStatus.RegularMember ? "Take an active member role" : "Take an organizer role");
            if (status == MembershipStatus.Organizer && !career.DeclinedOffice(id))
                Add(CareerCommitmentKind.StandForOffice, "Stand for leadership");
            if (status is MembershipStatus.ActiveMember or MembershipStatus.Organizer or MembershipStatus.Veteran)
                Add(CareerCommitmentKind.Retire, "Step back into a veteran role");
            if (OpenDispute(id) is { } debate && DeclaredStanceOf(debate, career.CharacterId) is null)
            {
                Add(CareerCommitmentKind.SpeakAtAssembly, $"Support: {debate.ForLabel}", position: PolicyPosition.For);
                Add(CareerCommitmentKind.SpeakAtAssembly, $"Support: {debate.AgainstLabel}", position: PolicyPosition.Against);
            }
        }

        var invitations = GuestInvitations(career, organization);
        foreach (var member in VotingMembers(organization).Where(item => item != career.CharacterId))
        {
            var meet = CareerCommitmentKind.MeetSupporter;
            if (invitations.TryGetValue(member, out var invite))
                choices.Add(new CareerChoice($"Talk with {Name(member)} after the match",
                    CareerChoiceBlockedReason(career, meet, organization, member, null) ?? invite.Block, meet, member)
                    { GuestInvitation = invite });
            else Add(meet, $"Spend time with {Name(member)}", member);
        }
        if (status == MembershipStatus.Veteran)
            foreach (var newcomer in organization.Members.Where(item => item.Value is MembershipStatus.NewMember or MembershipStatus.RegularMember)
                         .Select(item => item.Key).OrderBy(item => item.Value))
                Add(CareerCommitmentKind.Mentor, $"Mentor {Name(newcomer)}", newcomer);
        if (PersonalOutreach(career, organization) is { } outreach)
        {
            var label = outreach.Kind == CareerCommitmentKind.Mentor
                ? $"Teach travel planning to {Name(outreach.Guest)}"
                : $"Meet {Name(outreach.Guest)} after the gathering";
            choices.Add(new CareerChoice(label, CareerChoiceBlockedReason(career, outreach.Kind, organization,
                outreach.Guest, null, outreach), outreach.Kind, outreach.Guest) { Outreach = outreach });
        }
        foreach (var learner in RecentTrainees(career, organization))
            Add(CareerCommitmentKind.VouchForTrainee, $"Vouch for {Name(learner)}", learner);
        foreach (var review in DebriefOpportunities(career, organization))
            choices.Add(new CareerChoice($"Review the match with {Name(review.Learner)}",
                CareerChoiceBlockedReason(career, CareerCommitmentKind.MatchDebrief, organization,
                    review.Learner, null, knownDebrief: review), CareerCommitmentKind.MatchDebrief, review.Learner)
                { Debrief = review });
        foreach (var offer in VeteranStories(career, organization))
        {
            var story = offer.Story;
            choices.Add(new CareerChoice($"Share the {story.Day:yyyy-MM-dd} visit to {story.Ground} with {Name(story.Learner)}",
                CareerChoiceBlockedReason(career, CareerCommitmentKind.ShareHistory, organization, story.Learner, null, knownStory: story),
                CareerCommitmentKind.ShareHistory, story.Learner) { Story = story });
        }
        return choices;
    }

    public string DoCareerChoice(CareerCommitmentKind kind, OrganizationId id, CharacterId? counterpart = null, PolicyPosition? position = null)
    {
        var career = ActiveCareer();
        var organization = GetOrganization(id);
        var lesson = kind == CareerCommitmentKind.ShareHistory
            ? VeteranStories(career, organization).FirstOrDefault(o => o.Story.Learner == counterpart) : null;
        if (CareerChoiceBlockedReason(career, kind, organization, counterpart, position, knownStory: lesson?.Story) is { } reason)
            throw new InvalidOperationException(reason);

        if (kind == CareerCommitmentKind.MeetSupporter &&
            GuestInvitations(career, organization).TryGetValue(counterpart!.Value, out var invitation))
            return AcceptGuestInvitation(career, invitation);
        var supporter = career.CharacterId;
        Guid? subject = null;
        var summary = kind switch
        {
            CareerCommitmentKind.MeetSupporter => MeetCareerSupporter(supporter, counterpart!.Value),
            CareerCommitmentKind.MatchDebrief => ReviewMatchWithTrainee(career, organization, counterpart!.Value, out subject),
            CareerCommitmentKind.ShareHistory => ShareVeteranStory(career, organization, lesson!, out subject),
            CareerCommitmentKind.VouchForTrainee => ProposeTrainee(career, organization, counterpart!.Value, out subject),
            CareerCommitmentKind.Apply => ApplyForPersonalMembership(organization, supporter, out subject),
            CareerCommitmentKind.SeekSponsor => SeekRecommendation(id, supporter, counterpart!.Value, allowed: true)
                ? $"{Name(counterpart.Value)} vouched for you." : $"{Name(counterpart.Value)} declined to vouch.",
            CareerCommitmentKind.HelpGroup => HelpCareerOrganization(career, organization, WorkshopCost()),
            CareerCommitmentKind.Promote => PromoteCareerSupporter(organization, supporter),
            CareerCommitmentKind.Resign => ResignCareerSupporter(organization, supporter),
            CareerCommitmentKind.StandForOffice => StandForCareerOffice(organization, supporter, out subject),
            CareerCommitmentKind.SpeakAtAssembly => SpeakAsCareerSupporter(organization, supporter, position!.Value, out subject),
            CareerCommitmentKind.Retire => RetireCareerSupporter(organization, supporter),
            CareerCommitmentKind.ReturnToActivity => "You returned to active supporter life. Previous offices remain vacant or with their current holders.",
            CareerCommitmentKind.Mentor when !organization.Members.ContainsKey(counterpart!.Value) =>
                TeachNewcomer(organization, supporter, counterpart.Value),
            CareerCommitmentKind.Mentor => MentorCareerSupporter(organization, supporter, counterpart!.Value),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        RecordCareerCommitment(career, kind, summary, id, counterpart, subject);
        if (kind is CareerCommitmentKind.HelpGroup or CareerCommitmentKind.ShareHistory
            or CareerCommitmentKind.MatchDebrief or CareerCommitmentKind.Mentor) UpdateRecognition(career);
        return summary;
    }

    public string? PersonalRegistrationBlockedReason()
    {
        var career = ActiveCareer();
        var club = _world.PrimaryClub(career.CharacterId);
        if (_world.CountryOf(club) is not { } country || _world.ClubTransitions.SingleOrDefault(item =>
                item.CountryId == country.Id && item.TransferId is not null) is not { } policy || !_world.RegistrationRelevant(policy))
            return "The fictional stadium office is not open for registrations.";
        if (policy.Credentials.Any(item => item.CharacterId == career.CharacterId)) return "You already have Fan ID.";
        if (PersonalFreeHours(_world.CurrentDate) < 1) return "Registration takes one free hour.";
        if (_world.PersonalBalance(career.CharacterId) < ClubTransition.CredentialPrice)
            return "You cannot afford the registration from personal funds.";
        return null;
    }

    public string RegisterPersonalCredential()
    {
        var career = ActiveCareer();
        if (PersonalRegistrationBlockedReason() is { } reason) throw new InvalidOperationException(reason);
        var country = _world.CountryOf(_world.PrimaryClub(career.CharacterId))!.Id;
        var policy = _world.ClubTransitions.Single(item => item.CountryId == country);
        var payment = PersonalPayment(career.CharacterId, -ClubTransition.CredentialPrice, "Fan ID registration");
        var summary = "The stadium office approved your personal Fan ID registration.";
        var record = AddHistory(_world.CurrentDate, "PersonalCredentialIssued", $"{Name(career.CharacterId)} registered for Fan ID.",
            career.CharacterId.Value, policy.Id.Value, payment);
        policy.Credentials.Add(new SupporterCredential(career.CharacterId, null, _world.CurrentDate, record.Id));
        RecordCareerCommitment(career, CareerCommitmentKind.Register, summary, subject: record.Id.Value);
        return summary;
    }

    private static int CareerCommitmentHours(CareerCommitmentKind kind) => kind switch
    {
        CareerCommitmentKind.MeetSupporter or CareerCommitmentKind.StandForOffice or CareerCommitmentKind.Mentor or CareerCommitmentKind.MatchDebrief => 2,
        CareerCommitmentKind.HelpGroup => 3,
        CareerCommitmentKind.ShareHistory or CareerCommitmentKind.Contribute => PersonalCareer.StoryHours,
        _ => 1
    };

    private bool SameCareerClub(PersonalCareer career, Organization organization) =>
        _world.PrimaryClub(career.CharacterId) == organization.ClubId;

    private string? CareerChoiceBlockedReason(PersonalCareer career, CareerCommitmentKind kind, Organization organization,
        CharacterId? other, PolicyPosition? position, CareerOutreach? knownOutreach = null, MatchDebrief? knownDebrief = null,
        VeteranStory? knownStory = null, SectionPass? hallVisit = null, CityActivity? cityVisit = null)
    {
        if (_world.IsDissolved(organization.Id)) return "This association has dissolved.";
        if (!SameCareerClub(career, organization) &&
            !(kind==CareerCommitmentKind.MeetSupporter && cityVisit is {} activity &&
                HouseholdMove.PrintGuest(career,organization.Id,activity,_world.CurrentDate)) &&
            !(kind==CareerCommitmentKind.MeetSupporter && hallVisit is {Result.Entry:SectionEntry.Present} &&
                SectionExchange.SharesHall(_world,_world.PrimaryClub(career.CharacterId),organization.ClubId,hallVisit)))
            return "This group backs a different club.";
        if ((other is not null) != (kind is CareerCommitmentKind.MeetSupporter or CareerCommitmentKind.SeekSponsor or CareerCommitmentKind.Mentor or CareerCommitmentKind.VouchForTrainee
                or CareerCommitmentKind.MatchDebrief or CareerCommitmentKind.ShareHistory)
            || (position is not null) != (kind == CareerCommitmentKind.SpeakAtAssembly))
            return "This action needs its corresponding participant or position.";
        var hours = CareerCommitmentHours(kind);
        if (PersonalFreeHours(_world.CurrentDate) < hours) return $"This takes {hours} free hours.";
        if (career.Commitments.Any(item => item.Kind == kind && item.On == _world.CurrentDate
                && item.OrganizationId == organization.Id && item.Counterpart == other))
            return "This is already on today's record.";

        var id = career.CharacterId;
        var member = VotingMembers(organization).Contains(id);
        var status = organization.Members.GetValueOrDefault(id, MembershipStatus.FormerMember);
        if(other is {} traveller && _world.ReadingJourney(traveller,_world.CurrentDate))
            return "The reading room delegation is away.";
        if(other is {} busy && career.Commitments.Any(m=>m.On==_world.CurrentDate && m.OpeningPair?.Peer==busy))
            return "This is already on today's record.";
        if(kind==CareerCommitmentKind.MeetSupporter && other is { } peer &&
            career.Commitments.Any(m=>m.On==_world.CurrentDate &&
                (m.Partner?.Pupil==peer || m.Lead!=null && m.Counterpart==peer)))
            return "This is already on today's record.";
        if(kind==CareerCommitmentKind.MeetSupporter && other is { } colleague &&
            career.Farewells?.Any(a=>a.Peer==colleague && a.Day==_world.CurrentDate)==true)
            return "This is already on today's record.";
        // A private discussion still needs the other person's time and consent
        // when it is initiated from a skill example or a match report.
        bool conversation = kind is CareerCommitmentKind.MeetSupporter or CareerCommitmentKind.Mentor
            or CareerCommitmentKind.MatchDebrief or CareerCommitmentKind.ShareHistory;
        if (conversation && InTransit(career, _world.CurrentDate))
            return "In transit. This activity takes place back home.";
        if (conversation && other is { } readerToday && career.Commitments.Any(c =>
            c.On == _world.CurrentDate && (c.Copy != null || c.Reunion != null) && c.Counterpart == readerToday))
            return "This is already on today's record.";
        if (conversation && other is { } worker && WorkingExtra(worker,_world.CurrentDate))
            return "They're working an extra shift today.";
        if (conversation && other is { } neighbour && AtCityOuting(neighbour,_world.CurrentDate))
            return "They're at a neighbourhood gathering today.";
        var otherIsMember = other is { } target && target != id && VotingMembers(organization).Contains(target);
        if(career.IsPersonalMode && conversation && other is { } reader &&
            ContactAfterBreach(reader) is { } state && state.Stance!=ContactStance.Reconnected)
            return state.Stance==ContactStance.Rebuilding ? "They want to share a match before meeting again."
                : "They need time after a missed promise. Check your private correspondence.";
        if (!otherIsMember && kind is (CareerCommitmentKind.MeetSupporter or CareerCommitmentKind.Mentor)
            && (knownOutreach ?? PersonalOutreach(career, organization)) is { } outreach
            && outreach.Guest == other && outreach.Kind == kind)
            return outreach.Blocked;
        return kind switch
        {
            CareerCommitmentKind.MeetSupporter => otherIsMember ? null : "Choose another current supporter.",
            CareerCommitmentKind.ShareHistory => knownStory?.Learner == other ? null : "No matching visit and learner for this lesson.",
            CareerCommitmentKind.MatchDebrief => (knownDebrief?.Learner == other ||
                DebriefOpportunities(career, organization).Any(d => d.Learner == other)) ? null : "No shared match left to review.",
            CareerCommitmentKind.VouchForTrainee => TraineeSponsorBlock(career, organization, other!.Value),
            CareerCommitmentKind.Apply => PersonalApplicationBlockedReason(career, organization),
            CareerCommitmentKind.SeekSponsor => otherIsMember
                ? RecommendationUnavailableReason(organization.Id, id, other!.Value, allowed: true) : "Choose an eligible sponsor.",
            CareerCommitmentKind.HelpGroup => member && !HasSteppedBack(career) ? null : "Group shifts require active membership.",
            CareerCommitmentKind.Promote => CareerPromotionBlockedReason(career, organization, status),
            CareerCommitmentKind.Resign => WorldState.IsCurrentMember(status) ? null : "You do not belong to this group.",
            CareerCommitmentKind.StandForOffice => CareerLeadershipBlockedReason(career, organization, status),
            CareerCommitmentKind.SpeakAtAssembly => member && position is PolicyPosition.For or PolicyPosition.Against
                && OpenDispute(organization.Id) is { } dispute && DeclaredStanceOf(dispute, id) is null ? null : "No new statement is available.",
            CareerCommitmentKind.Retire => !HasSteppedBack(career) && status is MembershipStatus.ActiveMember or MembershipStatus.Organizer or MembershipStatus.Veteran
                ? null : "A veteran transition requires an active or organizing role.",
            CareerCommitmentKind.ReturnToActivity => CareerReturnBlockedReason(career),
            CareerCommitmentKind.Mentor => status == MembershipStatus.Veteran && otherIsMember
                && organization.Members[other!.Value] is MembershipStatus.NewMember or MembershipStatus.RegularMember
                ? FollowUpBlock(career, organization, other.Value) : "Choose a newcomer to mentor as a veteran.",
            _ => "That personal action is unavailable here."
        };
    }

    private string? PersonalApplicationBlockedReason(PersonalCareer career, Organization organization)
    {
        if (HasSteppedBack(career)) return "A retired supporter can mentor their current group.";
        if (_world.CurrentDate.DayNumber > DateOnly.MaxValue.DayNumber - CareerReviewDeadline) return "The calendar cannot hold a full review.";
        return NominationUnavailableReason(organization.Id, career.CharacterId);
    }

    private string? CareerPromotionBlockedReason(PersonalCareer career, Organization organization, MembershipStatus status)
    {
        if (HasSteppedBack(career) || status is not (MembershipStatus.RegularMember or MembershipStatus.ActiveMember))
            return "A regular or active member can seek a role.";
        var duties = career.Commitments.Where(item => item.Kind == CareerCommitmentKind.HelpGroup && item.OrganizationId == organization.Id)
            .Select(item => item.On).Concat((career.Duties ?? []).Where(item => item.Group == organization.Id &&
                item.Kind is CareerDutyKind.ArrangeTravel or CareerDutyKind.EditIssue or CareerDutyKind.TableQuestion).Select(item => item.Day)).Distinct().Count();
        var otherFixtures = career.Trips.Where(t => t.OtherSide != null).Select(t => t.FixtureId).ToHashSet();
        var attendance = _world.PassportStamps.Count(stamp => stamp.CharacterId == career.CharacterId &&
            stamp.Date >= career.StartedOn && !otherFixtures.Contains(stamp.FixtureId) &&
            (career.Port?.Change is not { } entry || stamp.Date>=entry.Day &&
                _world.Fixtures.Any(f=>f.Id==stamp.FixtureId && (f.HomeClubId==entry.Next || f.AwayClubId==entry.Next))));
        return status == MembershipStatus.RegularMember
            ? duties >= 1 && attendance >= 1 ? null : "Take one group shift and attend a match during this career first."
            : duties >= 2 && attendance >= 2 && career.Reputation >= 15 && career.EducationSessions >= PersonalCareer.EducationTarget
                ? null : "Organizer requirements: two group shifts, two matches, 15 reputation and the completed logistics course.";
    }

    private string? CareerLeadershipBlockedReason(PersonalCareer career, Organization organization, MembershipStatus status)
    {
        if (HasSteppedBack(career) || status != MembershipStatus.Organizer || organization.LeaderId == career.CharacterId
            || !IsEligibleLeader(organization, career.CharacterId))
            return "An organizer who does not hold office can ask for a decision.";
        return LeadershipReviewBlockedReason(organization) ?? PersonalRematchBlock(career, organization);
    }

    public DateOnly? PersonalReturnAvailableOn()
    {
        if (_world.Career is not { } career || career.CurrentRetirement() is not { } retirement
            || GetCharacter(career.CharacterId).SteppedBackOn is not null
            || retirement.On.DayNumber > DateOnly.MaxValue.DayNumber - PersonalCareer.RetirementBreakDays)
            return null;
        return retirement.On.AddDays(PersonalCareer.RetirementBreakDays);
    }

    private string? CareerReturnBlockedReason(PersonalCareer career)
    {
        if (!career.IsRetired || GetCharacter(career.CharacterId).SteppedBackOn is not null)
            return "A voluntary retirement is required.";
        return PersonalReturnAvailableOn() is { } available && _world.CurrentDate >= available
            ? null : $"Returning requires {PersonalCareer.RetirementBreakDays} days away from active duties.";
    }

    private bool HasSteppedBack(PersonalCareer career) =>
        career.IsRetired || GetCharacter(career.CharacterId).SteppedBackOn is not null;

    private string MeetCareerSupporter(CharacterId supporter, CharacterId other)
    {
        IntroduceBackgroundTies(supporter);
        ShiftPersonalTie(supporter, other, 10, 8, knownIfNew: true);
        ShiftPersonalTie(other, supporter, 12, 6, knownIfNew: true);
        return $"You spent time with {Name(other)} and became better acquainted.";
    }

    private string ApplyForPersonalMembership(Organization organization, CharacterId supporter, out Guid? subject)
    {
        NominateCandidate(organization.Id, supporter);
        subject = OpenCandidacy(organization.Id, supporter)!.Id.Value;
        return $"Submitted an application to {organization.Name}. Review begins in {EarliestCareerReview} days and closes after {CareerReviewDeadline} days.";
    }

    private string HelpCareerOrganization(PersonalCareer career, Organization organization, int cost)
    {
        career.Health = Math.Max(0, career.Health - cost);
        return $"You completed a workshop shift for {organization.Name}.";
    }

    private string PromoteCareerSupporter(Organization organization, CharacterId supporter)
    {
        var next = organization.Members[supporter] == MembershipStatus.RegularMember ? MembershipStatus.ActiveMember : MembershipStatus.Organizer;
        ChangeMembershipStatus(organization.Id, supporter, next);
        return next == MembershipStatus.Organizer ? $"You became an organizer of {organization.Name}."
            : $"You took an active member role in {organization.Name}.";
    }

    private string ResignCareerSupporter(Organization organization, CharacterId supporter)
    {
        ChangeMembershipStatus(organization.Id, supporter, MembershipStatus.FormerMember);
        return $"You left {organization.Name}. Your club loyalty and personal history stay with you.";
    }

    private string StandForCareerOffice(Organization organization, CharacterId supporter, out Guid? subject)
    {
        var decision = OpenLeadership(organization, LeadershipDecisionCause.CalledByOrganization, supporter,
            $"{Name(supporter)} stood for leadership of {organization.Name} and requested a decision.");
        RecordPersonalBacking(organization, supporter, decision);
        subject = decision.Id.Value;
        return $"{organization.Name} will decide who holds office under its current governance.";
    }

    private string SpeakAsCareerSupporter(Organization organization, CharacterId supporter, PolicyPosition position, out Guid? subject)
    {
        var dispute = OpenDispute(organization.Id)!;
        Declare(dispute, new[] { (supporter, position) });
        subject = dispute.Id.Value;
        return $"You spoke at the assembly in support of {dispute.Label(position)}.";
    }

    private string RetireCareerSupporter(Organization organization, CharacterId supporter)
    {
        if (organization.Members[supporter] != MembershipStatus.Veteran)
            ChangeMembershipStatus(organization.Id, supporter, MembershipStatus.Veteran);
        if (organization.LeaderId == supporter) VacateLeadership(organization);
        return $"You stepped back from active duties and can mentor newer members of {organization.Name}.";
    }

    private string? FollowUpBlock(PersonalCareer career, Organization group, CharacterId learner)
    {
        var previous = career.Commitments.LastOrDefault(c => c.Kind == CareerCommitmentKind.Mentor
            && c.Counterpart == learner && c.OrganizationId == group.Id);
        if (previous is null) return null;
        if (_world.Relationships.Any(tie => tie.From == learner && tie.To == career.CharacterId
            && tie.IsKnown && tie.Trust == 100))
            return "The newcomer is ready to work independently.";
        bool shared = _world.MatchdayPlans.Any(plan => plan.OrganizationId == group.Id
            && plan.Outcome is { } visit && visit.ResolvedOn > previous.On
            && visit.Attendees.Contains(learner) && _world.SharedMatch(plan, career.CharacterId))
            || _world.CommunityEvents.Any(meeting => meeting.OrganizationId == group.Id
                && meeting.Outcome is { Result: CommunityEventResult.Completed } held && held.Date > previous.On
                && held.Participants.Contains(learner) && held.Participants.Contains(career.CharacterId));
        return shared || ReturnPractice(career,group.Id,learner,previous)!=null ? null :
            "Meet at another match or community event before the next session.";
    }

    // A verified return shift is one new opportunity for this particular learner.
    // The next lesson replaces 'previous', so the same shift cannot qualify twice.
    private CareerCommitment? ReturnPractice(PersonalCareer career,OrganizationId group,CharacterId learner,CareerCommitment previous)
    {
        if(previous.Subject==null) return null;
        var day=_world.CurrentDate;
        var work=career.Commitments.LastOrDefault(a=>a.OrganizationId==group && a.Kind==CareerCommitmentKind.HelpGroup &&
            a.Partner is { } pair && pair.Pupil==learner && pair.Lesson==previous.RecordId);
        if(work==null || day.DayNumber-work.On.DayNumber is <1 or >28 ||
            GetCharacter(learner).SteppedBackOn!=null || LocalityOf(GetCharacter(learner))!=LocalityOf(GetOrganization(group)) ||
            _world.PassportStamps.Any(s=>s.CharacterId==learner && s.Date==day) ||
            _world.CommunityEvents.Any(e=>e.EventDate==day && e.Outcome?.Participants.Contains(learner)==true) ||
            ResidentBusy(learner,day) || _world.SectionDuty(learner,day) ||
            _world.CourtDuty(learner,day) || ItineraryAt(career,day)!=null || ContactAfterBreach(learner) is {Stance:not ContactStance.Reconnected} ||
            TieOf(learner,career.CharacterId) is not {Known:true,Trust:>0} || TieOf(career.CharacterId,learner) is {Trust:<0} ||
            career.Commitments.Any(a=>a.On==day && a.Counterpart==learner)) return null;
        return work;
    }

    public bool CanReviewShift(CareerCommitment work)
    {
        if (_world.Career is not {IsPersonalMode:true} career || work.Partner is not { } pair ||
            work.OrganizationId is not { } group || !career.Commitments.Contains(work)) return false;
        var previous=career.Commitments.LastOrDefault(c=>c.Kind==CareerCommitmentKind.Mentor &&
            c.Counterpart==pair.Pupil && c.OrganizationId==group);
        return previous!=null && ReturnPractice(career,group,pair.Pupil,previous)==work &&
            CareerChoiceBlockedReason(career,CareerCommitmentKind.Mentor,GetOrganization(group),pair.Pupil,null)==null;
    }

    private string MentorCareerSupporter(Organization organization, CharacterId supporter, CharacterId newcomer)
    {
        GetCharacter(supporter).Skills.Add(CharacterSkill.Mentorship);
        ShiftPersonalTie(newcomer, supporter, 10, 5, knownIfNew: true);
        return $"You mentored {Name(newcomer)} at {organization.Name}.";
    }

    private void RecordCareerCommitment(PersonalCareer career, CareerCommitmentKind kind, string summary,
        OrganizationId? organization = null, CharacterId? other = null, Guid? subject = null, bool privateMeeting = false)
    {
        var references = new[] { career.CharacterId.Value, organization?.Value, other?.Value, subject }
            .Where(item => item.HasValue).Select(item => item!.Value).Distinct().ToArray();
        var text = $"{Name(career.CharacterId)}: {summary}";
        var record = privateMeeting || kind is CareerCommitmentKind.ShareHistory or CareerCommitmentKind.Contribute
            ? AddPersonalHistory("CareerCommitment", text, references)
            : AddHistory(_world.CurrentDate, "CareerCommitment", text, references);
        career.Commitments.Add(new CareerCommitment(kind, _world.CurrentDate, CareerCommitmentHours(kind), record.Id, organization, other, subject));
    }

    private void ReviewPersonalApplications(PersonalCareer career, DateOnly date, bool afterMatches = false)
    {
        // The sponsor supplies a recommendation, never the verdict. Recheck the
        // live rules even when the sponsor has resigned since making the pledge.
        for (int i = career.Commitments.Count - 1; i >= 0; --i)
        {
            var application = career.Commitments[i];
            var elapsed = date.DayNumber - application.On.DayNumber;
            if (elapsed > CareerReviewDeadline) break;
            if (elapsed < EarliestCareerReview || application.Kind is not
                (CareerCommitmentKind.Apply or CareerCommitmentKind.VouchForTrainee)) continue;
            var id = application.OrganizationId!.Value;
            var applicant = application.Counterpart ?? career.CharacterId;
            var bid = OpenCandidacy(id, applicant);
            if (bid is null || bid.Id.Value != application.Subject) continue;
            // A signed open-door bid can qualify at the last home game on the seventh day.
            // Keep the morning review for all other bids, including legacy applications.
            var waitForGate = bid.Article?.Rule == PolicyPosition.For && bid.Recommendation == null;
            if (waitForGate != afterMatches) continue;
            if (AdmissionUnavailableReason(id, applicant, allowed: true) is null)
                AdmitCandidate(id, applicant, allowed: true);
            else if (elapsed >= CareerReviewDeadline)
                DeclineCandidate(id, applicant, allowed: true);
        }
    }
}
