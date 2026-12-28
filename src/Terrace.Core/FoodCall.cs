using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum DriveDecision { Cancelled, Short, Unavailable, Local, Open, Reduced }

public sealed record FoodDecision(DriveDecision Decision, DateOnly On, CharacterId[] Confirmed,
    EventId Record, CommunityEventId? Booking = null, Guid? Donation = null)
{
    [JsonIgnore] public CommunityEventScale? Scale => Decision switch
    {
        DriveDecision.Local or DriveDecision.Reduced => CommunityEventScale.Local,
        DriveDecision.Open => CommunityEventScale.Open,
        _ => null
    };
}

// A signed promise creates no money. Only the names required for a real
// booking are charged, in signature order, after the next day's roll call.
public sealed record FoodCall(OrganizationId Owner, DateOnly Asked, DateOnly Drive, CommunityEventScale Scale,
    bool AllowSmaller, decimal Prior, CharacterId[] Signers, EventId Record, FoodDecision? Answer = null)
{
    public const string Opened = "FoodDriveSignatures", Closed = "FoodDriveDecision";
    public const decimal Gift = 15m;
    public const int Wait = 7;
    [JsonIgnore] public DateOnly Due => Asked.AddDays(1);
    public static decimal Cost(CommunityEventScale scale) => (scale == CommunityEventScale.Open ? 3 : 2) * DepotPantry.Cost;
    [JsonIgnore] public decimal Pledged => Signers.Length * Gift;
    [JsonIgnore] public decimal Received => Answer?.Scale is { } actual ? Cost(actual) - Prior : 0m;
    [JsonIgnore] public int Needed => (int)((Cost(Scale)-Prior)/Gift);
    public DriveDecision Decide(int confirmed) =>
        Prior + confirmed * Gift >= Cost(Scale) ? Scale == CommunityEventScale.Open ? DriveDecision.Open : DriveDecision.Local
        : AllowSmaller && Prior < Cost(CommunityEventScale.Local) && Prior + confirmed * Gift >= Cost(CommunityEventScale.Local)
            ? DriveDecision.Reduced : DriveDecision.Short;
    public CharacterId[] Donors() => Answer?.Confirmed.Take((int)(Received/Gift)).ToArray() ?? [];
    public string Request() => FormattableString.Invariant(
        $"Food drive · {Drive:yyyy-MM-dd} · {Scale} · reduce {AllowSmaller} · held {Prior:0.00} · pledged {Pledged:0.00}");
    public Guid[] Sources() => [Owner.Value,..Signers.Select(id=>id.Value)];
    public string Verdict() => FormattableString.Invariant(
        $"Food drive · {Drive:yyyy-MM-dd} · {Answer!.Decision} · received {Received:0.00}");
    public Guid[] Evidence() => [Owner.Value,Record.Value,Answer!.Booking?.Value ?? Guid.Empty,
        Answer.Donation ?? Guid.Empty,..Answer.Confirmed.Select(id=>id.Value)];
}

public sealed partial class WorldState
{
    public List<FoodCall> FoodCalls { get; } = [];
}
