namespace Terrace.Core;

public readonly record struct EconomicCrisisId(Guid Value);

public enum EconomicStage { Stable, Announced, Disrupted, Recovering }
public enum CrisisResponseKind { MutualAid, PublicHearing }

public readonly record struct EconomyRates(decimal Transport, decimal Materials, decimal HouseholdIncome, decimal DuesRate)
{
    public static EconomyRates Normal { get; } = new(1m, 1m, 1m, 1m);
    public static EconomyRates Disrupted { get; } = new(1.50m, 1.25m, 0.75m, 0.60m);
    public static EconomyRates Recovering { get; } = new(1.15m, 1.10m, 0.90m, 0.80m);

    public bool IsValidBaseline() => WithinRange(Transport) && WithinRange(Materials)
        && WithinRange(HouseholdIncome) && WithinRange(DuesRate);

    private static bool WithinRange(decimal rate) => rate is >= 0.10m and <= 5m;

    public EconomyRates Multiply(EconomyRates adjustments) => new(Transport * adjustments.Transport,
        Materials * adjustments.Materials, HouseholdIncome * adjustments.HouseholdIncome, DuesRate * adjustments.DuesRate);

    public decimal Quote(decimal basePrice, bool transport) => decimal.Round(basePrice * (transport ? Transport : Materials), 2);
}

public sealed record EconomicCrisis(EconomicCrisisId Id, CountryId CountryId, CityId DepotCityId, OrganizationId OrganizerId,
    DateOnly AnnouncedOn, DateOnly StartsOn, DateOnly HearingOn, DateOnly NormalRecoveryOn, DateOnly StabilizesOn, EventId AnnouncementId)
{
    public const decimal MutualAidCost = 120m;
    public const int EarlyRecoveryDays = 7;

    public EventId? DisruptionId { get; init; }
    public CrisisResponse? Response { get; init; }
    public CrisisHearing? Hearing { get; init; }
    public EventId? RecoveryId { get; init; }
    public EventId? StabilizationId { get; init; }
    public DateOnly RecoversOn => Hearing?.Accepted == true ? HearingOn.AddDays(EarlyRecoveryDays) : NormalRecoveryOn;
    public DateOnly EndsOn => Hearing?.Accepted == true ? StabilizesOn.AddDays(-EarlyRecoveryDays) : StabilizesOn;

    public EconomicStage StageOn(DateOnly date) => date < AnnouncedOn || date >= EndsOn ? EconomicStage.Stable
        : date < StartsOn ? EconomicStage.Announced
        : date < RecoversOn ? EconomicStage.Disrupted : EconomicStage.Recovering;
}

public sealed record CrisisResponse(CrisisResponseKind Kind, DateOnly On, EventId RecordId,
    OrganizationId? PartnerId = null, Guid? TransactionId = null);

public sealed record CrisisHearing(bool Accepted, int Endorsements, EventId RecordId);

public sealed partial class WorldState
{
    public List<EconomicCrisis> EconomicCrises { get; } = new();

    public EconomicCrisis? CrisisIn(CountryId countryId) => EconomicCrises.SingleOrDefault(item => item.CountryId == countryId);

    public EconomicCrisis? CrisisFor(ClubId clubId) => CountryOf(clubId) is { } country ? CrisisIn(country.Id) : null;

    public EconomyRates EconomyAt(ClubId clubId, DateOnly date, OrganizationId? group = null)
    {
        var country = CountryOf(clubId);
        var baseline = country?.SimulatedEconomy ?? EconomyRates.Normal;
        if (country is null || CrisisIn(country.Id) is not { } crisis) return baseline;
        var rates = crisis.StageOn(date) switch
        {
            EconomicStage.Disrupted => EconomyRates.Disrupted,
            EconomicStage.Recovering => EconomyRates.Recovering,
            _ => EconomyRates.Normal
        };
        if (crisis.Response is { Kind: CrisisResponseKind.MutualAid } response && response.On <= date
            && (group == crisis.OrganizerId || group == response.PartnerId))
            rates = rates with { Transport = EconomyRates.Normal.Transport };
        return baseline.Multiply(rates);
    }

    public decimal MonthlyDues(Organization organization, DateOnly date) => MonthlyDues(organization, date, int.MaxValue);

    public decimal MonthlyDues(Organization organization, DateOnly date, int memberCap)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(memberCap);
        return DuesForHeadcount(organization, date, Math.Min(organization.Members.Count(m => OwesDues(m.Value)), memberCap));
    }

    public static bool OwesDues(MembershipStatus status) => status is MembershipStatus.ActiveMember
        or MembershipStatus.Organizer or MembershipStatus.RegularMember;

    public decimal DuesForHeadcount(Organization organization, DateOnly date, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        var dues = count * 10m;
        return decimal.Round(dues * EconomyAt(organization.ClubId, date, organization.Id).DuesRate, 2);
    }
}
