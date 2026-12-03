using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private VBoxContainer _institutions = null!;

    private void BuildInstitutions(VBoxContainer container)
    {
        _institutions = new VBoxContainer();
        container.AddChild(_institutions);
    }

    private void RefreshInstitutions()
    {
        ClearChildren(_institutions);
        var organization = GetSelectedOrganization();
        var id = organization.Id;
        var policy = _simulator.DomesticInstitutionOf(id);
        if (policy is null)
        {
            SetAvailability(AddButton(_institutions, "Follow the club ownership transfer", () => RunCultureAction(() =>
            {
                var transfer = _simulator.FollowClubTransition(id);
                return $"Ownership transfer announced for {FormatDate(transfer.TransferOn)}.";
            })), _simulator.ClubTransitionUnavailableReason(id));
            return;
        }

        var club = _world.Clubs[policy.ClubId];
        var owner = policy.TransferId is null ? policy.PreviousOwner : policy.IncomingOwner;
        CultureLabel(_institutions).Text = $"{club.Name} | Owner: {owner}"
            + (policy.TransferId is null ? $" | {policy.IncomingOwner} due to take control on {FormatDate(policy.TransferOn)}" : string.Empty);
        var access = policy.TransferId is null ? "Trial announced"
            : policy.Boycotts.Any(item => item.Result?.AccessSimplified == true) ? "Trial suspended for future matches"
            : "Fan ID required at the club's stadium";
        var international = policy.TransferId is null ? "Review announced"
            : policy.Federation?.ClearanceId is not null ? "International club licence restored"
            : "International club licence suspended. National friendlies continue.";
        CultureLabel(_institutions).Text = $"Stadium access: {access}\nFederation: {international}\n"
            + $"Your standing with this club administration: {_world.AdministrationStanding(id, policy.ClubId):+0;-0;0}";
        var pending = _simulator.PendingCredentials(id).Count;
        SetAvailability(AddButton(_institutions, $"Sponsor Fan ID registration ({pending * ClubTransition.CredentialPrice:0.00} units)", () =>
            RunCultureAction(() => $"{_simulator.RequestSupporterCredentials(id)} Fan ID registrations approved.")),
            _simulator.RequestCredentialsUnavailableReason(id));
        SetAvailability(AddButton(_institutions, $"Request federation licensing review ({ClubTransition.ClearanceFee:0.00} units)", () =>
            RunCultureAction(() =>
            {
                _simulator.RequestFederationReview(id);
                return "The federation accepted the licensing documents for review.";
            })), _simulator.FederationReviewUnavailableReason(id));
        var fixture = _simulator.NextBoycottFixture(id);
        SetAvailability(AddButton(_institutions,
            fixture is null ? "Put a peaceful boycott to a vote" : $"Put a peaceful boycott to a vote for {FormatDate(fixture.Date)}", () =>
            RunCultureAction(() =>
            {
                var vote = _simulator.ProposeBoycott(id);
                return vote.Approved ? $"Boycott approved. {vote.Pledged.Count} supporters pledged to stay away."
                    : $"Boycott declined. Consent {vote.Consent}, required {vote.Required}.";
            })), _simulator.BoycottUnavailableReason(id));
        foreach (var vote in policy.Boycotts.Where(item => item.OrganizationId == id))
        {
            var match = _world.Fixtures.Single(item => item.Id == vote.FixtureId);
            var status = vote.Result is { } result
                ? $"{result.Participation.Count} took part | {result.Influence} influence | "
                    + (result.AccessSimplified ? "Club suspended the trial" : "Club retained Fan ID")
                : vote.Approved ? $"{vote.Pledged.Count} pledged" : $"Declined ({vote.Consent} of {vote.Required} needed)";
            CultureLabel(_institutions).Text = $"Boycott | {FormatDate(match.Date)} | {status}";
        }
    }
}
