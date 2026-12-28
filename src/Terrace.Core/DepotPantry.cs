namespace Terrace.Core;

/// <summary>One restricted batch from the depot food drive. The group receives an aggregate delivery slip.
/// Individual shortfalls are visible only in the household view and never credit a bank account.</summary>
public sealed record DepotPantry(EconomicCrisisId Crisis, OrganizationId Organizer, RestrictedFundId Fund,
    DateOnly Ordered, DateOnly Monday, Guid Payment, EventId Order, EventId? Delivery=null)
{
    // A donor can restrict a new gift to the food drive. This never narrows
    // older general community gifts or changes a branch appropriation.
    public const string Appeal = "food-drive-only", AppealName = "food drives only";
    public const string AppealSource = "Members' donations for "+AppealName;
    public const string Purpose = "community-events", Account = "Depot food delivery", Pantry = "Kalinovka community pantry";
    public const string Booked = "DepotFoodOrder", Delivered = "DepotFoodDelivered";
    public const decimal Cost = 30m;
    public const int Baskets = 3;
    public const decimal PerHousehold = Cost / Baskets;

    public static bool Window(EconomicCrisis crisis, DateOnly on) =>
        crisis.DepotCityId == DepotPlacement.Origin && crisis.DisruptionId.HasValue &&
        on >= crisis.StartsOn && on < crisis.EndsOn && DateOnly.MaxValue.DayNumber-on.DayNumber>=7 &&
        PersonalCareer.NextPayDay(on) < crisis.EndsOn;

    public string OrderText() => FormattableString.Invariant($"Food drive · 3 grocery baskets · 30 from community gifts · {Monday:yyyy-MM-dd}");
    public string SlipText() => "Kalinovka community pantry received three grocery baskets. Unclaimed supplies stay with the pantry.";
    public Guid[] Sources(EconomicCrisis crisis) => [Organizer.Value,Crisis.Value,crisis.DisruptionId!.Value.Value,
        DepotPlacement.Origin.Value,Fund.Value,Payment];

    // The bill runs at the start of Monday, before any moves made by the player that day.
    public decimal InKind(WorldState world, PersonalCareer career, DateOnly due, decimal foodGap)
    {
        if (due!=Monday || foodGap<=0m || !HouseholdMove.Corridor(world,career) ||
            career.Moves?.LastOrDefault(m=>m.On<due)?.To==DepotPlacement.Destination ||
            career.CharacterId==DepotPlacement.Worker &&
                world.History.Any(h=>h.Type==DepotPlacement.Outward && h.Date<=due && h.RelatedEntityIds.Contains(Crisis.Value)))
            return 0m;
        return Math.Min(PerHousehold,foodGap);
    }
}

public sealed partial class WorldState
{
    public DepotPantry? Pantry { get; set; }
}
