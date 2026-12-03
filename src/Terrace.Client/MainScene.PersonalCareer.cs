using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private Control _organizationMode = null!;
    private Label _organizationHeader = null!;
    private Button _careerModeButton = null!;
    private Control _careerPanel = null!;
    private VBoxContainer _careerMode = null!;
    private FixtureId? _personalFixture;
    private OrganizationId? _careerGroup;
    private bool _choosingCareer;

    private void ToggleCareerMode()
    {
        if (_world.Career is { } career) _simulator.SetPersonalMode(!career.IsPersonalMode);
        else _choosingCareer = !_choosingCareer;
        RefreshAll();
    }

    private void RefreshPersonalCareer()
    {
        var career = _world.Career;
        var active = career?.IsPersonalMode ?? _choosingCareer;
        _organizationMode.Visible = !active;
        _workspaceNavigation.Visible = !active;
        _organizationHeader.Visible = !active;
        _organizationSelector.Visible = !active;
        _careerPanel.Visible = active;
        _careerModeButton.Text = active ? "Organization mode" : "Personal career";
        if (!active) return;

        ClearChildren(_careerMode);
        if (career is null)
        {
            var choices = _simulator.CareerChoices();
            var supporters = new OptionButton();
            _careerMode.AddChild(supporters);
            foreach (var choice in choices)
                supporters.AddItem($"{choice.Name} | {_world.Clubs[choice.ClubAffinity].Name}");
            var start = AddButton(_careerMode, "Begin personal career", () => RunCultureAction(() =>
            {
                _simulator.BeginPersonalCareer(choices[supporters.Selected].Id);
                _choosingCareer = false;
                return "Personal career started in the current campaign.";
            }));
            SetAvailability(start, choices.Count == 0 ? "This campaign has no eligible supporter." : null);
            return;
        }

        var character = _world.Characters[career.CharacterId];
        CultureLabel(_careerMode).Text = $"{character.Name} | {_world.Clubs[character.ClubAffinity].Name}\n"
            + $"Personal funds: {_world.PersonalBalance(character.Id):0.00} units | Free hours today: {_simulator.PersonalFreeHours(_world.CurrentDate)}\n"
            + $"Health: {career.Health}/100 | Family support: {career.FamilySupport}/100 | Reputation: {career.Reputation}/100\n"
            + $"Employment: {CampaignSimulator.EmploymentLabel(career.Employment)} | Logistics course: {career.EducationSessions}/{PersonalCareer.EducationTarget}";
        BuildPersonalSchedule(_careerMode, career);
        BuildPersonalFixtures(_careerMode, career);
        BuildCareerProgression(_careerMode, career);
        BuildPersonalRecords(_careerMode, career);
    }

    private void BuildPersonalSchedule(VBoxContainer container, PersonalCareer career)
    {
        var work = new HFlowContainer();
        container.AddChild(work);
        foreach (var employment in Enum.GetValues<PersonalEmployment>())
        {
            var label = CampaignSimulator.EmploymentLabel(employment);
            SetAvailability(AddButton(work, label, () => RunCultureAction(() =>
            {
                _simulator.ChangePersonalEmployment(employment);
                return $"Work schedule changed to {label}.";
            })), employment == career.Employment ? "This is your current work schedule." : null);
        }

        var activities = new HFlowContainer();
        container.AddChild(activities);
        foreach (var kind in Enum.GetValues<PersonalActionKind>())
        {
            var label = CampaignSimulator.ActivityLabel(kind);
            SetAvailability(AddButton(activities, label, () => RunCultureAction(() =>
            {
                _simulator.DoPersonalActivity(kind);
                return $"{label} recorded on the personal schedule.";
            })), _simulator.PersonalActivityUnavailableReason(kind));
        }
    }

    private void BuildPersonalFixtures(VBoxContainer container, PersonalCareer career)
    {
        var matches = _simulator.UpcomingPersonalFixtures();
        if (matches.Count == 0)
        {
            CultureLabel(container).Text = "No upcoming matches for this supporter.";
            return;
        }

        var list = new OptionButton();
        container.AddChild(list);
        foreach (var fixture in matches)
            list.AddItem($"{FormatDate(fixture.Date)} {FixtureLabel(fixture)}");
        var selected = matches.ToList().FindIndex(fixture => fixture.Id == _personalFixture);
        list.Select(Math.Max(0, selected));
        list.ItemSelected += index =>
        {
            _personalFixture = matches[(int)index].Id;
            RefreshPersonalCareer();
        };
        var match = matches[list.Selected];
        if (career.Trips.SingleOrDefault(item => item.FixtureId == match.Id) is { } booked)
        {
            CultureLabel(container).Text = $"Already paid {booked.Cost:0.00} units and reserved {booked.Hours} hours for this match.";
            return;
        }
        foreach (var offer in _simulator.PersonalTripOffers(match.Id))
        {
            var label = $"Book {offer.Label} ({offer.Cost:0.00} units, {offer.Hours} hours)";
            SetAvailability(AddButton(container, label, () => RunCultureAction(() =>
            {
                _personalFixture = match.Id;
                _simulator.BookPersonalTrip(match.Id, offer.Travel);
                return $"Booked {offer.Label} on the shared football calendar.";
            })), offer.UnavailableReason);
        }
    }

    private void BuildCareerProgression(VBoxContainer container, PersonalCareer career)
    {
        if (_world.ClubTransitions.Count > 0)
            SetAvailability(AddButton(container, $"Register personal Fan ID ({ClubTransition.CredentialPrice:0.00} units)", () =>
                RunCultureAction(_simulator.RegisterPersonalCredential)), _simulator.PersonalRegistrationBlockedReason());

        var groups = _simulator.CareerOrganizations();
        if (groups.Count == 0) return;
        var list = new OptionButton();
        container.AddChild(list);
        foreach (var group in groups)
            list.AddItem($"Supporter group | {group.Name}");
        var lastSelected = groups.ToList().FindIndex(item => item.Id == _careerGroup);
        list.Select(Math.Max(0, lastSelected));
        list.ItemSelected += index =>
        {
            _careerGroup = groups[(int)index].Id;
            RefreshPersonalCareer();
        };
        var organization = groups[list.Selected];
        var id = career.CharacterId;
        if (organization.Members.TryGetValue(id, out var status))
        {
            var authority = _simulator.AuthorityOf(organization.Id).FirstOrDefault(item => item.CharacterId == id);
            CultureLabel(container).Text = $"{organization.Name} | {status}"
                + (authority is null ? string.Empty : $" | Authority: {authority.Total}")
                + (organization.LeaderId == id ? " | Holds office" : string.Empty);
        }
        else CultureLabel(container).Text = $"Independent of {organization.Name}";
        if (_simulator.OpenCandidacy(organization.Id, id) is { } bid)
            CultureLabel(container).Text = $"Application since {FormatDate(bid.NominatedOn)}"
                + (bid.Recommendation is { } recommendation ? $" | Sponsor: {CharacterName(recommendation.RecommenderId)}" : " | Awaiting support");

        foreach (var choice in _simulator.PersonalProgressionChoices(organization.Id))
            SetAvailability(AddButton(container, choice.Label, () => RunCultureAction(() =>
                _simulator.DoCareerChoice(choice.Kind, organization.Id, choice.Counterpart, choice.Position))), choice.UnavailableReason);

        var submitted = career.Commitments.LastOrDefault(item => item.Kind == CareerCommitmentKind.StandForOffice
            && item.OrganizationId == organization.Id);
        if (submitted is not null && _world.LeadershipDecisions.FirstOrDefault(item => item.Id.Value == submitted.Subject) is { } decision)
            CultureLabel(container).Text = decision.Outcome is { } outcome
                ? $"{FormatDate(outcome.ConcludedOn)} leadership decision | {CharacterName(outcome.LeaderId)} holds office"
                : "Leadership decision pending";

        foreach (var contact in _world.Relationships.Where(item => item.From == id && item.IsKnown
                     && organization.Members.ContainsKey(item.To)).OrderByDescending(item => item.Trust).Take(4))
            CultureLabel(container).Text = $"{CharacterName(contact.To)} | Your trust: {contact.Trust:+0;-0;0} | Affinity: {contact.Affinity:+0;-0;0}";
    }

    private void BuildPersonalRecords(VBoxContainer container, PersonalCareer career)
    {
        var passport = _simulator.IndividualPassport(career.CharacterId);
        CultureLabel(container).Text = $"Personal passport | {passport.HomeMatches} home, {passport.AwayMatches} away";
        foreach (var entry in passport.Entries.TakeLast(6))
            CultureLabel(container).Text = $"{FormatDate(entry.Date)} | {entry.Match} | {entry.Ground}, {entry.City} | {entry.With}";

        var account = career.CharacterId.Value.ToString();
        foreach (var payment in _world.Transactions.Where(item => item.Source == account || item.Destination == account).TakeLast(6).Reverse())
            CultureLabel(container).Text = $"{FormatDate(payment.Date)} | {payment.Category} | {payment.Amount:+0.00;-0.00;0.00}";

        foreach (var trip in career.Trips.TakeLast(6))
        {
            var match = _world.Fixtures.Single(fixture => fixture.Id == trip.FixtureId);
            var outcome = trip.Result switch
            {
                PersonalTripResult.Attended => "Attended independently",
                PersonalTripResult.AttendedWithGroup => "Attended with the organization",
                PersonalTripResult.AccessDenied => "Denied entry",
                PersonalTripResult.TimeConflict => "Schedule conflict",
                PersonalTripResult.HealthConflict => "Missed for health reasons",
                _ => "Booked"
            };
            CultureLabel(container).Text = $"{FormatDate(match.Date)} | {FixtureLabel(match)} | {outcome} | paid {trip.Cost:0.00} units";
        }
    }
}
