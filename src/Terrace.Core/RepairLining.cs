using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>A group may use one member's cutting work instead of paying the
/// labour component of the next repair. Nothing is paid out to the member.</summary>
public sealed record RepairLining(OrganizationId Group, BannerId Item, EventId Exhibition, EventId Wear)
{
    public const string Evidence = "ExhibitionLiningCut";
    public Guid[] References() => [Group.Value, Item.Value, Exhibition.Value, Wear.Value];

    public static decimal Price(decimal original, int condition)
    {
        var patch = decimal.Ceiling(original * (100 - condition) / 100m);
        return Math.Min(2m + patch,Math.Max(1m,decimal.Floor(original * .85m)));
    }

    public static decimal WithLining(decimal price) => Math.Max(1m,price-2m);

    public static RepairLining? Read(HistoricalEvent note)
    {
        if (note.Type != Evidence || note.RelatedEntityIds.ToArray() is not [var group,var cloth,var show,var use])
            return null;
        return new(new(group),new(cloth),new(show),new(use));
    }

    public string Summary(string cloth, int condition) => FormattableString.Invariant(
        $"A volunteer cut a lining at the exhibition for {cloth} at {condition}/100. It fits until the next display or repair.");
}

public sealed partial record BannerRestoration
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public EventId? Lining { get; init; }
}
