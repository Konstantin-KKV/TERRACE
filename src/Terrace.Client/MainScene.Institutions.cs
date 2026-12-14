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
        InnerMast(_institutions, "club-notice", "world_ground_gate",
            BiographyText("Club notice", "Объявление клуба") + "   /   " + MatchDate(_world.CurrentDate),
            _world.Clubs[organization.ClubId].Name);
        var notice = DocumentSurface(_institutions, "document", Sheet);
        var desk = Columns(notice);
        ClubPrint(desk, _world.Clubs[organization.ClubId], 52);
        var statusPage = ColumnBody(desk);
        EditorialLabel(statusPage, BiographyText("Ownership, access and licensing", "Владелец, пропуск и лицензия"), 25, Ink);
        if (policy is null)
        {
            OverviewLabel(statusPage, BiographyText("Follow the transfer to see the date, admission conditions and federation decision.",
                "Откройте дело о смене владельца. Здесь появятся сроки, условия прохода и решение федерации."), 19, MutedInk);
            var follow = AddButton(notice, BiographyText("Follow the club ownership transfer", "Следить за сменой владельца клуба"), () => RunCultureAction(() =>
            {
                var transfer = _simulator.FollowClubTransition(id);
                return BiographyText($"Ownership transfer announced for {FormatDate(transfer.TransferOn)}.", $"Смена владельца назначена на {MatchDate(transfer.TransferOn)}.");
            }));
            follow.Name = "ownership-follow";
            SetAvailability(follow, _simulator.ClubTransitionUnavailableReason(id));
            return;
        }

        var club = _world.Clubs[policy.ClubId];
        var owner = policy.TransferId is null ? policy.PreviousOwner : policy.IncomingOwner;
        OverviewLabel(statusPage, BiographyText("Owner · ", "Владелец · ") + owner, 19, Ink);
        if (policy.TransferId is null)
            OverviewLabel(statusPage, MatchDate(policy.TransferOn) + "   /   " + policy.IncomingOwner, 18, Burgundy);
        var access = policy.TransferId is null ? BiographyText("Trial announced", "Анонсирован пробный режим")
            : policy.Boycotts.Any(item => item.Result?.AccessSimplified == true)
                ? BiographyText("Trial suspended for future matches", "Пробный режим приостановлен")
                : BiographyText("Fan ID required at the club's stadium", "Для входа нужен паспорт болельщика");
        var international = policy.TransferId is null ? BiographyText("Review announced", "Назначена проверка")
            : policy.Federation?.ClearanceId is not null ? BiographyText("International club licence restored", "Лицензия восстановлена")
            : BiographyText("International club licence suspended. National friendlies continue.", "Лицензия приостановлена. Товарищеские матчи сборных продолжаются.");
        Rule(notice, Ink, 2);
        OverviewLabel(notice, BiographyText("Stadium access", "Проход на стадион") + "   /   " + access, 19, Ink);
        OverviewLabel(notice, BiographyText("Federation", "Федерация") + "   /   " + international, 19, Ink);
        PrintLine(notice, BiographyText("Standing with the club", "Отношения с администрацией"),
            _world.AdministrationStanding(id, policy.ClubId).ToString("+0;-0;0"));
        var pending = _simulator.PendingCredentials(id).Count;
        SetAvailability(AddButton(_institutions, BiographyText($"Sponsor Fan ID registration ({pending * ClubTransition.CredentialPrice:0.00} units)", $"Оплатить паспорта болельщиков · {pending} шт. · {Money(pending * ClubTransition.CredentialPrice)}"), () =>
            RunCultureAction(() => $"{_simulator.RequestSupporterCredentials(id)} Fan ID registrations approved.")),
            _simulator.RequestCredentialsUnavailableReason(id));
        SetAvailability(AddButton(_institutions, BiographyText($"Request federation licensing review ({ClubTransition.ClearanceFee:0.00} units)", $"Подать документы в федерацию · {Money(ClubTransition.ClearanceFee)}"), () =>
            RunCultureAction(() =>
            {
                _simulator.RequestFederationReview(id);
                return "The federation accepted the licensing documents for review.";
            })), _simulator.FederationReviewUnavailableReason(id));
        var fixture = _simulator.NextBoycottFixture(id);
        SetAvailability(AddButton(_institutions,
            BiographyText("Put a peaceful boycott to a vote", "Голосовать за мирный бойкот") + (fixture is null ? "" : " · " + MatchDate(fixture.Date)), () =>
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
