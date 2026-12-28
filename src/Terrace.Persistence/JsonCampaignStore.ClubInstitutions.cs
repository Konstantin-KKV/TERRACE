using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void LoadClubInstitutions(CampaignSnapshot snapshot, WorldState world)
    {
        if(snapshot.FormatVersion==TrialSiteVersion && snapshot.ClubTransitions?.Any(t=>t?.TrialSite!=null)!=true)
            throw new InvalidDataException("The new trial site is missing.");
        if (snapshot.FormatVersion < 13 && snapshot.ClubTransitions is { Count: > 0 })
            throw new InvalidDataException($"Format version {snapshot.FormatVersion} cannot contain club transitions.");
        foreach (var item in snapshot.ClubTransitions ?? [])
        {
            if (item is null || item.Id.Value == Guid.Empty || world.ClubTransitions.Any(saved =>
                    saved.Id == item.Id || saved.ClubId == item.ClubId || saved.CountryId == item.CountryId)
                || world.CountryOf(item.ClubId)?.Id != item.CountryId
                || !world.Organizations.TryGetValue(item.ObserverId, out var observer) || observer.ClubId != item.ClubId
                || string.IsNullOrWhiteSpace(item.PreviousOwner) || string.IsNullOrWhiteSpace(item.IncomingOwner)
                || item.PreviousOwner == item.IncomingOwner || item.AnnouncedOn >= item.TransferOn || item.AnnouncedOn > world.CurrentDate
                || !InstitutionRecord(world, item.AnnouncementId, "ClubTransferAnnounced", item.AnnouncedOn, item.Id.Value, item.ClubId.Value)
                || (item.TransferId is not null) != (world.CurrentDate >= item.TransferOn)
                || (item.TransferId is { } transfer && !InstitutionRecord(world, transfer, "ClubOwnershipChanged", item.TransferOn, item.Id.Value))
                || item.Credentials is null || item.Boycotts is null)
                throw new InvalidDataException("A club transition is incomplete or has inconsistent dates, geography, or history.");

            var announcement=IndexFor(world).History[item.AnnouncementId].Single();
            if(item.TrialSite is {} site
                ? snapshot.FormatVersion<TrialSiteVersion || item.Regional!=null ||
                  site!=GroundTransfer.Wharf.Id || world.OldEnd?.Settlement is not {} move || move.On>item.AnnouncedOn ||
                  world.HomeGroundOn(world.Clubs[item.ClubId],item.AnnouncedOn)!=site ||
                  !announcement.RelatedEntityIds.SequenceEqual([item.Id.Value,item.ClubId.Value,site.Value])
                : announcement.RelatedEntityIds.Contains(GroundTransfer.Wharf.Id.Value))
                throw new InvalidDataException("A club notice has lost its dated venue.");
            ValidateInstitutionCredentials(world, item, snapshot.FormatVersion);
            ValidateFederationReview(world, item);
            ValidateBoycotts(world, item);
            world.ClubTransitions.Add(item);
        }
    }

    private static void ValidateInstitutionCredentials(WorldState world, ClubTransition policy, int version)
    {
        if (policy.Credentials.Any(item => item is null || !world.Characters.ContainsKey(item.CharacterId)
                || (item.SponsorId is { } sponsorId && (!world.Organizations.TryGetValue(sponsorId, out var sponsor)
                    || world.CountryOf(sponsor.ClubId)?.Id != policy.CountryId))
                || (item.SponsorId is null && (version < 16 || world.Career?.CharacterId != item.CharacterId))
                || item.IssuedOn < policy.TransferOn || item.IssuedOn > world.CurrentDate)
            || policy.Credentials.Select(item => item.CharacterId).Distinct().Count() != policy.Credentials.Count)
            throw new InvalidDataException($"Club transition {policy.Id.Value} has invalid or duplicate Fan ID credentials.");

        foreach (var batch in policy.Credentials.GroupBy(item => item.RecordId))
        {
            var first = batch.First();
            if (first.SponsorId is not { } sponsor)
            {
                if (batch.Count() != 1 || world.Career?.Commitments.Any(item => item.Kind == CareerCommitmentKind.Register
                        && item.On == first.IssuedOn && item.Subject == batch.Key.Value) != true
                    || !world.Transactions.Any(item => item.Category == "Personal: Fan ID registration"
                        && PersonalDebit(world, first.CharacterId, first.IssuedOn, item.Id, ClubTransition.CredentialPrice)
                        && InstitutionRecord(world, batch.Key, "PersonalCredentialIssued", first.IssuedOn,
                            policy.Id.Value, first.CharacterId.Value, item.Id)))
                    throw new InvalidDataException($"Personal Fan ID registration {batch.Key.Value} lacks its payment or history.");
                continue;
            }

            if (batch.Any(item => item.SponsorId != first.SponsorId || item.IssuedOn != first.IssuedOn)
                || !world.Transactions.Any(transaction => transaction.Source == sponsor.Value.ToString()
                    && transaction.Date == first.IssuedOn && transaction.Amount == -ClubTransition.CredentialPrice * batch.Count()
                    && transaction.Category == "Fan ID registration"
                    && InstitutionRecord(world, batch.Key, "CredentialsIssued", first.IssuedOn,
                        policy.Id.Value, sponsor.Value, transaction.Id)))
                throw new InvalidDataException($"Fan ID registration {batch.Key.Value} lacks its sponsor payment.");
        }
    }

    private static void ValidateFederationReview(WorldState world, ClubTransition policy)
    {
        if (policy.Federation is not { } review) return;
        var payment = world.Transactions.SingleOrDefault(item => item.Id == review.TransactionId);
        if (review.SubmittedOn < policy.TransferOn || review.SubmittedOn > world.CurrentDate
            || review.DecisionOn.DayNumber - review.SubmittedOn.DayNumber != ClubTransition.ReviewDays
            || payment is null || (review.Gate!=null && review.Gate.Admissions is not {Length:>0 and <=GateContribution.Limit})
            || payment.Amount != -(review.Gate?.Due() ?? ClubTransition.ClearanceFee)
            || payment.Date != review.SubmittedOn || payment.Category != "Federation licensing review"
            || !Guid.TryParse(payment.Source, out var source)
            || !world.Organizations.TryGetValue(new OrganizationId(source), out var sponsor) || sponsor.ClubId != policy.ClubId
            || !InstitutionRecord(world, review.SubmissionId, "FederationReviewSubmitted", review.SubmittedOn, policy.Id.Value, payment.Id)
            || (review.ClearanceId is not null) != (world.CurrentDate >= review.DecisionOn)
            || (review.ClearanceId is { } cleared && !InstitutionRecord(world, cleared, "FederationClearanceGranted", review.DecisionOn, policy.Id.Value)))
            throw new InvalidDataException($"Federation review for {policy.Id.Value} lacks its required payment, dates, or history.");
    }

    private static void ValidateBoycotts(WorldState world, ClubTransition policy)
    {
        var votes = new HashSet<EventId>();
        var approved = new HashSet<(OrganizationId, FixtureId)>();
        foreach (var item in policy.Boycotts)
        {
            if (item is null) throw new InvalidDataException("A boycott vote is missing.");
            var fixture = world.Fixtures.SingleOrDefault(match => match.Id == item.FixtureId);
            if (fixture is null || fixture.Kind != FootballFixtureKind.Club || fixture.HomeClubId != policy.ClubId
                || !world.Organizations.TryGetValue(item.OrganizationId, out var organizer) || organizer.ClubId != policy.ClubId
                || item.On < policy.TransferOn || item.On >= fixture.Date || item.On > world.CurrentDate
                || item.Consent < 0 || item.Required <= 0 || item.Pledged is null || item.Pledged.Count == 0
                || item.Pledged.Distinct().Count() != item.Pledged.Count || item.Pledged.Any(member => !world.Characters.ContainsKey(member))
                || !votes.Add(item.RecordId) || !InstitutionRecord(world, item.RecordId, "BoycottVote", item.On, policy.Id.Value, fixture.Id.Value)
                || (item.Approved && !approved.Add((item.OrganizationId, item.FixtureId)))
                || (item.Result is not null) != (item.Approved && fixture.Result is not null))
                throw new InvalidDataException($"Boycott vote {item.RecordId.Value} has invalid terms or references.");

            if (item.Result is { } result && (result.Participation is null || result.Participation.Any(member => !item.Pledged.Contains(member))
                || result.Participation.Distinct().Count() != result.Participation.Count || result.Influence < 0
                || (result.ClubStandingChange == 0
                    ? policy.AccessReviews == null || result.AccessSimplified || result.Participation.Count != 0 || result.Influence != 0
                    : result.ClubStandingChange != (result.AccessSimplified ? 8 : -8))
                || !InstitutionRecord(world, result.RecordId, "BoycottResolved", fixture.Date, policy.Id.Value, fixture.Id.Value)))
                throw new InvalidDataException($"Boycott vote {item.RecordId.Value} has an invalid outcome.");
        }
    }

    private static bool InstitutionRecord(WorldState world, EventId id, string type, DateOnly on, params Guid[] references) =>
        IndexFor(world).History[id].Any(item => item.Type == type && item.Date == on && references.All(item.RelatedEntityIds.Contains));
}
