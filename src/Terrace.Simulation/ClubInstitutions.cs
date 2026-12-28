using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public string? ClubTransitionUnavailableReason(OrganizationId id)
    {
        var organization = GetOrganization(id);
        if (!IsPlayerControlled(id)) return OnlySelected;
        if (_world.CountryOf(organization.ClubId) is { } recorded
            ? recorded.Id != PilotWorldGeography.DomesticCountry : !PilotWorldGeography.IsDomesticPilotClub(organization.ClubId))
            return "The fictional pilot ownership case is available to domestic clubs with a recorded home ground.";
        if (_world.ClubTransitions.Any(item => item.CountryId == PilotWorldGeography.DomesticCountry))
            return "A club ownership case is already recorded in this country.";
        if (_world.CurrentDate.DayNumber > DateOnly.MaxValue.DayNumber - 4)
            return "The timetable has no room for an ownership transfer.";
        return null;
    }

    public ClubTransition FollowClubTransition(OrganizationId id, AccessClimate climate = AccessClimate.Standard)
    {
        if (!Enum.IsDefined(climate)) throw new ArgumentOutOfRangeException(nameof(climate));
        if (ClubTransitionUnavailableReason(id) is { } reason) throw new InvalidOperationException(reason);
        var organization = GetOrganization(id);
        var start = _world.CurrentDate;
        var date = start.AddDays(3);
        PilotWorldGeography.Populate(_world);
        var key = new ClubTransitionId(_world.NextDeterministicGuid());
        var club=_world.Clubs[organization.ClubId];
        var ground=_world.HomeGroundOn(club,start);
        var moved=ground!=club.HomeVenueId ? ground : null;
        Guid[] references=moved is {} site ? [key.Value,club.Id.Value,site.Value] : [key.Value,club.Id.Value];
        var history = AddHistory(start, "ClubTransferAnnounced",
            $"{ClubName(organization.ClubId)}'s outgoing members' trust announced a transfer to Standbridge Cooperative on {date:yyyy-MM-dd}. "
            + "The stadium will trial Fan ID. The federation will also open a separate licensing review for international club fixtures.",
            references);
        var transition = new ClubTransition(key, organization.ClubId, _world.CountryOf(organization.ClubId)!.Id, id,
            "Club members' trust", "Standbridge Cooperative", start, date, history.Id) {TrialSite=moved};
        if (AccessInquiry.CanOpen(start))
            transition = transition with { AccessReviews = [OpenAccessInquiry(transition, start, climate)] };
        _world.ClubTransitions.Add(transition);
        return transition;
    }

    public ClubTransition? DomesticInstitutionOf(OrganizationId id) =>
        _world.CountryOf(GetOrganization(id).ClubId) is { } country
            ? _world.ClubTransitions.SingleOrDefault(item => item.CountryId == country.Id) : null;

    public IReadOnlyList<CharacterId> PendingCredentials(OrganizationId id)
    {
        var organization = GetOrganization(id);
        return DomesticInstitutionOf(id) is { } policy
            ? MatchdayRoster(organization).Where(member => policy.Credentials.All(item => item.CharacterId != member)).ToList()
            : [];
    }

    public string? RequestCredentialsUnavailableReason(OrganizationId id)
    {
        if (!IsPlayerControlled(id)) return OnlySelected;
        if (DomesticInstitutionOf(id) is not { TransferId: not null } policy) return "Registration opens when the new owner takes control.";
        if (!_world.RegistrationRelevant(policy)) return "Registration is closed while identification is inactive.";
        var pending = PendingCredentials(id).Count;
        if (pending == 0) return "All current attendees already have a Fan ID.";
        if (GetOrganization(id).Cash < pending * ClubTransition.CredentialPrice) return "The organization cannot afford to sponsor the remaining registrations.";
        return null;
    }

    public int RequestSupporterCredentials(OrganizationId id)
    {
        if (RequestCredentialsUnavailableReason(id) is { } reason) throw new InvalidOperationException(reason);
        return SponsorCredentials(GetOrganization(id), DomesticInstitutionOf(id)!, PendingCredentials(id));
    }

    private int SponsorCredentials(Organization organization, ClubTransition policy, IReadOnlyList<CharacterId> members, FixtureId? trial=null)
    {
        var id = organization.Id;
        var cost = members.Count * ClubTransition.CredentialPrice;
        var paymentId = PayInstitution(organization, cost, "Fan ID registration");
        var history = AddHistory(_world.CurrentDate, "CredentialsIssued",
            $"The stadium office approved {members.Count} Fan ID registrations sponsored by {organization.Name} for {cost:0.00} units.",
            policy.Id.Value, id.Value, paymentId);
        policy.Credentials.AddRange(members.Select(member => new SupporterCredential(member, id, _world.CurrentDate, history.Id) { TrialMatch=trial }));
        return members.Count;
    }

    public decimal LicenceContribution(ClubTransition policy)
    {
        if (policy.Federation is { } filed) return filed.Gate?.Amount() ?? 0m;
        return GateContribution.Eligible(_world,policy,_world.CurrentDate).Length*GateContribution.PerAdmission;
    }

    public string? FederationReviewUnavailableReason(OrganizationId id)
    {
        if (!IsPlayerControlled(id)) return OnlySelected;
        if (DomesticInstitutionOf(id) is not { TransferId: not null } policy) return "Licensing opens after the transfer.";
        if (_world.ClubTrust is { Deposit: not null, Ruling: null } t && t.Transfer == policy.Id)
            return "Community review pending.";
        if (_world.TrustCleared(policy,_world.CurrentDate) || policy.Federation is { ClearanceId: not null }) return "International club eligibility has been restored.";
        if (policy.Federation is not null) return $"The licensing decision is due {policy.Federation.DecisionOn:yyyy-MM-dd}.";
        if (GetOrganization(id).ClubId != policy.ClubId) return "Only supporters of the club under new ownership can sponsor this review.";
        if (_world.CurrentDate.DayNumber > DateOnly.MaxValue.DayNumber - ClubTransition.ReviewDays) return "The timetable has no room for a licensing decision.";
        if (GetOrganization(id).Cash < ClubTransition.ClearanceFee-LicenceContribution(policy)) return "The organization cannot afford the licensing review.";
        return null;
    }

    public void RequestFederationReview(OrganizationId id)
    {
        if (FederationReviewUnavailableReason(id) is { } reason) throw new InvalidOperationException(reason);
        var organization = GetOrganization(id);
        var policy = DomesticInstitutionOf(id)!;
        var date = _world.CurrentDate.AddDays(ClubTransition.ReviewDays);
        var admissions=GateContribution.Eligible(_world,policy,_world.CurrentDate);
        GateContribution? gate=null;
        if (admissions.Length>0)
        {
            gate=new(_world.ClubTrust!.Ruling!.Record,admissions,_world.NextDeterministicGuid());
            _world.Transactions.Add(new(gate.Payment,_world.CurrentDate,-gate.Amount(),"Home ticket","Federation",GateContribution.Category));
        }
        var transaction = PayInstitution(organization, gate?.Due() ?? ClubTransition.ClearanceFee, "Federation licensing review");
        var history = AddHistory(_world.CurrentDate, "FederationReviewSubmitted",
            $"{organization.Name} backed an independent licensing review. A decision is due {date:yyyy-MM-dd}.",
            [policy.Id.Value, id.Value, transaction, ..gate==null ? Array.Empty<Guid>() : new[]{gate.Payment,gate.Ruling.Value}]);
        ReplaceTransition(policy with { Federation = new FederationReview(_world.CurrentDate, date, transaction, history.Id){Gate=gate} });
    }

    public Fixture? NextBoycottFixture(OrganizationId id)
    {
        var organization = GetOrganization(id);
        return DomesticInstitutionOf(id) is { TransferId: not null } policy && policy.ClubId == organization.ClubId
            && !policy.Boycotts.Any(item => item.OrganizationId == id && item.Approved && item.Result is null)
            ? UpcomingMatchdays(id).FirstOrDefault(fixture => fixture.HomeClubId == policy.ClubId
                && _world.StadiumIdentificationOn(fixture) == policy
                && fixture.Kind == FootballFixtureKind.Club)
            : null;
    }

    public string? BoycottUnavailableReason(OrganizationId id)
    {
        if (!IsPlayerControlled(id)) return OnlySelected;
        if (DomesticInstitutionOf(id)?.Boycotts.Any(item => item.OrganizationId == id && item.Approved && item.Result is null) == true)
            return "This group has already committed to an upcoming boycott.";
        if (NextBoycottFixture(id) is not { } fixture) return "There is no upcoming home league fixture with Fan ID to challenge.";
        var (support, required, pledged) = BoycottSupport(GetOrganization(id));
        if (pledged.Count == 0) return "No members currently support a boycott.";
        if (DomesticInstitutionOf(id)!.Boycotts.Any(item => item.OrganizationId == id && item.FixtureId == fixture.Id
                && item.Consent == support && item.Required == required && item.Pledged.SequenceEqual(pledged)))
            return "The members have already voted on this fixture with this support.";
        return null;
    }

    public SupporterBoycott ProposeBoycott(OrganizationId id)
    {
        if (BoycottUnavailableReason(id) is { } reason) throw new InvalidOperationException(reason);
        var organization = GetOrganization(id);
        var fixture = NextBoycottFixture(id)!;
        var policy = DomesticInstitutionOf(id)!;
        var (consent, required, pledged) = BoycottSupport(organization);
        var outcome = consent >= required ? "authorized a peaceful attendance boycott" : "declined a peaceful attendance boycott";
        var history = RecordOrganizationEvent(organization, "BoycottVote",
            $"{organization.Name} {outcome} for {fixture.Date:yyyy-MM-dd} ({consent}/{required} votes or weight needed).",
            new[] { policy.Id.Value, id.Value, fixture.Id.Value });
        var boycott = new SupporterBoycott(id, fixture.Id, _world.CurrentDate, consent, required, pledged, history.Id);
        policy.Boycotts.Add(boycott);
        return boycott;
    }

    private (int Consent, int Required, IReadOnlyList<CharacterId> Pledged) BoycottSupport(Organization organization)
    {
        var (deciders, required) = ConsentRule(Politics(organization));
        var pledged = MatchdayRoster(organization).Where(SupportsBoycott).ToList();
        return (deciders.Where(entry => pledged.Contains(entry.Id)).Sum(entry => entry.Weight), required, pledged);
    }

    private bool SupportsBoycott(CharacterId id) =>
        BeliefOf(id, BeliefDimension.SupporterIndependence) is { Value: >= 25 };

    private bool BoycottsFixture(Organization organization, Fixture fixture, CharacterId member) =>
        _world.StadiumIdentificationOn(fixture)?.Boycotts.Any(item =>
            item.FixtureId == fixture.Id && item.OrganizationId == organization.Id && item.Approved && item.Pledged.Contains(member) && SupportsBoycott(member)) == true;

    private IReadOnlyList<CharacterId> FixtureRoster(Organization organization, Fixture fixture) =>
        WillingParty(organization,fixture).Where(member => CanAttendFixture(organization, fixture, member)
            && AvailableForGroupAway(organization, fixture, member)).ToList();

    private bool CanAttendFixture(Organization organization, Fixture fixture, CharacterId member) =>
        AvailableBeforeGate(organization,fixture,member) &&
        !_world.RequiresIdentification(fixture, member) && !BoycottsFixture(organization, fixture, member);

    private bool AvailableBeforeGate(Organization organization,Fixture fixture,CharacterId member) =>
        !_world.SitsOut(organization.Id,fixture,member) &&
        _world.TakesGroupPlace(organization.Id,member) && !WaitingForReturn(organization,fixture,member) &&
        (fixture.Kind != FootballFixtureKind.InternationalClubFriendly || !_world.ClubCompetitionSuspended(organization.ClubId, fixture.Date))
        && !(_world.Career is { } actor && actor.CharacterId==member && actor.SocietyDay(fixture.Date)!=null)
        && !(_world.Career is { } fan && fan.CharacterId == member && SideTicketDay(fan,fixture.Date));

    private Guid PayInstitution(Organization organization, decimal cost, string category)
    {
        var transaction = _world.NextDeterministicGuid();
        _world.Organizations[organization.Id] = organization with { Cash = organization.Cash - cost };
        _world.Transactions.Add(new FinancialTransaction(transaction, _world.CurrentDate, -cost,
            organization.Id.Value.ToString(), "Stadium and competition offices", category));
        return transaction;
    }

    private void ReplaceTransition(ClubTransition policy)
    {
        var index = _world.ClubTransitions.FindIndex(item => item.Id == policy.Id);
        _world.ClubTransitions[index] = policy;
    }

    private void AdvanceClubInstitutions(DateOnly date)
    {
        AdvanceCivicLife(date);
        RegionalOwnershipReview(date);
        foreach (var item in _world.ClubTransitions.ToList())
        {
            if (item.TransferId is null && date == item.TransferOn)
            {
                var history = AddHistory(date, "ClubOwnershipChanged",
                    $"{item.IncomingOwner} took control of {ClubName(item.ClubId)}. The stadium began its Fan ID trial. International club licensing is provisionally suspended; national friendlies continue.",
                    item.Id.Value, item.ClubId.Value);
                ReplaceTransition(item with { TransferId = history.Id });
            }
            if (item.Federation is { ClearanceId: null } review && date == review.DecisionOn)
            {
                var history = AddHistory(date, "FederationClearanceGranted",
                    "The federation cleared international club fixtures after reviewing the new administration's licensing documents. Stadium Fan ID policy remains under separate review.",
                    item.Id.Value, item.CountryId.Value);
                ReplaceTransition(item with { Federation = review with { ClearanceId = history.Id } });
            }
            AdvanceAccess(_world.ClubTransitions.Single(entry => entry.Id == item.Id), date);
        }
    }

    private void ResolveBoycotts(Fixture fixture)
    {
        foreach (var policy in _world.ClubTransitions)
        {
            for (var index = 0; index < policy.Boycotts.Count; index++)
            {
                var vote = policy.Boycotts[index];
                if (vote.FixtureId != fixture.Id || !vote.Approved || vote.Result is not null) continue;
                var organization = GetOrganization(vote.OrganizationId);
                if (_world.StadiumIdentificationOn(fixture) == null)
                {
                    var closed = AddHistory(fixture.Date, "BoycottResolved",
                        $"{organization.Name} called off the boycott after the identification requirement ended.",
                        policy.Id.Value, organization.Id.Value, fixture.Id.Value);
                    policy.Boycotts[index] = vote with { Result = new BoycottResult([], 0, false, 0, closed.Id) };
                    continue;
                }
                var roster = MatchdayRoster(organization);
                bool Joined(CharacterId id)
                {
                    if(!vote.Pledged.Contains(id) || HasAttended(id,fixture.Id)) return false;
                    if(_world.Career is { } actor && actor.CharacterId==id &&
                       actor.Trips.Find(t=>t.FixtureId==fixture.Id)?.Pledge is { } choice)
                        return !choice.Alone && choice.Vote==vote.RecordId;
                    return SupportsBoycott(id);
                }
                var participation=roster.Where(Joined).ToArray();
                var influence = participation.Length * 20 + organization.LeadershipConfidence / 5;
                // A club concession cannot set aside a binding association ruling.
                var binding = WorldState.AdoptedAccessOn(policy, fixture.Date) != null;
                var success = !binding && participation.Length >= 2 && participation.Length * 2 >= roster.Count && influence >= 50;
                var standing = success ? 8 : -8;
                var response = success ? "The club suspended Fan ID at its grounds for subsequent dates." : binding ? "The association reviews stadium conditions separately." : "The club kept its Fan ID policy.";
                var history = AddHistory(fixture.Date, "BoycottResolved",
                    $"{participation.Length} supporters of {organization.Name} stayed away in protest (influence {influence}). {response} Administration standing: {standing:+0;-0}.",
                    policy.Id.Value, organization.Id.Value, fixture.Id.Value);
                AddMemories(participation,history,$"I stayed away from the home game on {fixture.Date:yyyy-MM-dd} over Fan ID.",3,true);
                policy.Boycotts[index] = vote with { Result = new BoycottResult(participation, influence, success, standing, history.Id) };
            }
        }
    }
}
