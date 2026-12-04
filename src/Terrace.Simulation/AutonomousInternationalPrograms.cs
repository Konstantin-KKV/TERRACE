using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    // At a regional season's close, one association may offer reciprocal hospitality. Both sides
    // retain next month's dues, and each covers its own attendance. Existing obligations take precedence.
    private void PlanNpcRegionalExchanges(DateOnly date)
    {
        if (!_autonomousCommunityEvents) return;
        foreach (var season in _world.Seasons.Where(item => item.CompletedOn == date && !FourClubLeague.IsBuiltIn(item.CompetitionId))
                     .OrderBy(item => item.CompetitionId.Value))
        {
            if (RegionalLeagueCatalog.Find(season.CompetitionId)?.IsEnrolled(_world) != true) continue;
            var hosts = _world.Organizations.Values.Where(group => season.Participants.Contains(group.ClubId)
                    && CanAcceptRegionalExchange(group))
                .OrderBy(group => _world.InternationalPrograms.Count(item => item.OrganizerId == group.Id))
                .ThenByDescending(group => group.Cash).ThenBy(group => group.Id.Value);
            foreach (var host in hosts)
                if (TryHostRegionalExchange(host, season)) break;
        }
    }

    // A group with logistics and community volunteers can budget for one cross-border visit each season.
    // The reserve is an intention, not a transfer; other binding payments still take priority.
    private decimal RegionalHospitalityReserve(Organization group, Fixture fixture)
    {
        if (!_autonomousCommunityEvents || fixture.Kind != FootballFixtureKind.Club
            || _world.CountryOf(group.ClubId)?.SimulatedEconomy is null) return 0m;
        if (!RegionalLeagueCatalog.Installed.Any(item => item.Clubs.Contains(group.ClubId) && item.IsEnrolled(_world))
            || _world.InternationalPrograms.Any(item => (item.OrganizerId == group.Id || item.PartnerId == group.Id)
                && item.AgreedOn.Year == fixture.Date.Year)) return 0m;
        var skills = MatchdayRoster(group).SelectMany(id => _world.Characters[id].Skills).ToHashSet();
        return skills.Contains(CharacterSkill.Logistics) && skills.Contains(CharacterSkill.CommunityWork)
            ? LowestExchangeAttendanceQuote(group.Id, InternationalProgramKind.VisitAbroad) : 0m;
    }

    private bool CanAcceptRegionalExchange(Organization group) => CanSimulateMembershipFor(group)
        && MatchdayRoster(group).Count > 0
        && !_world.InternationalPrograms.Any(item => item.Outcome is null && (item.OrganizerId == group.Id || item.PartnerId == group.Id));

    private decimal ExchangeReserveThrough(Organization group, DateOnly through)
    {
        var reserve = _world.MonthlyDues(group, _world.CurrentDate);
        reserve += _world.RelationshipFacts.Where(fact => fact.Kind == RelationshipFactKind.Obligation && fact.IsOpen
                && fact.From == group.Id && fact.To is not null && fact.DueOn <= through)
            .Sum(fact => fact.Amount);
        if (_world.HeadquartersTenancyOn(group.Id, _world.CurrentDate) is { } tenancy)
            reserve += UnsettledRentWeeks(tenancy, through, inclusive: true).Count * tenancy.WeeklyRent;
        return reserve;
    }

    private bool TryHostRegionalExchange(Organization host, LeagueSeason season)
    {
        var partners = InternationalExchangePartners(host.Id)
            .Where(item => _world.Organizations.ContainsKey(item.Id))
            .Select(item => GetOrganization(item.Id)).Where(CanAcceptRegionalExchange)
            .OrderByDescending(group => OrganizationRelationshipBetween(group.Id, host.Id)?.Trust ?? 0)
            .ThenBy(group => group.Id.Value);
        foreach (var visitor in partners)
        {
            if (OrganizationRelationshipBetween(visitor.Id, host.Id)?.Trust < 0) continue;
            var offer = PreviewInternationalProgram(host.Id, InternationalProgramKind.HostExchange, visitor.Id, autonomous: true);
            if (offer.UnavailableReason is not null) continue;
            var hostReserve = ExchangeReserveThrough(host, offer.Date);
            var visitorReserve = ExchangeReserveThrough(visitor, offer.Date);
            if (offer.Cost + LowestExchangeAttendanceQuote(host.Id, InternationalProgramKind.HostExchange) > host.Cash - hostReserve
                || LowestExchangeAttendanceQuote(visitor.Id, InternationalProgramKind.VisitAbroad) > visitor.Cash - visitorReserve)
                continue;

            var program = RecordInternationalProgram(host.Id, InternationalProgramKind.HostExchange, visitor.Id, offer);
            var fixture = GetFixture(program.FixtureId);
            ConsiderNpcMatchday(GetOrganization(host.Id), fixture);
            ConsiderNpcMatchday(visitor, fixture);
            AddRestrictedHistory("RegionalExchangeInvitationAccepted",
                $"{visitor.Name} accepted {host.Name}’s invitation after the {season.DisplayName}. Each association agreed its own matchday budget.",
                new[] { host.Id, visitor.Id }, season.Id.Value, host.Id.Value, visitor.Id.Value, program.Id.Value, program.AgreementHistoryId.Value);
            return true;
        }
        return false;
    }
}
